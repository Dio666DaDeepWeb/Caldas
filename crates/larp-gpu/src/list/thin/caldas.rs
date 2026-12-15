//! Replay contiguous root state writes under the same lock. All payloads
//! come from Front::put / put_with. A draw, barrier, upload, cut or close
//! always returns to the ordinary translator before it can touch the list.
use super::*;
use std::mem::size_of_val;

const G_VIEW: u64 = Plain::GRAPHICS_VIEW as u64;
const C_VIEW: u64 = Plain::COMPUTE_VIEW as u64;
const G_WORD: u64 = Plain::GRAPHICS_CONSTANT as u64;
const C_WORD: u64 = Plain::COMPUTE_CONSTANT as u64;
const PSO: u64 = Plain::SET_PIPELINE as u64;
const QUAD: u64 = Plain::QUAD_MASK as u64;

pub(super) fn enabled() -> bool {
    static FLAG: OnceLock<bool> = OnceLock::new();
    !cfg!(feature = "diagnostics") && *FLAG.get_or_init(|| {
        std::env::var("CALDAS_BATCH_STATE").as_deref() != Ok("0")
    })
}

#[inline]
pub(super) fn accepts(op: u64) -> bool {
    matches!(op, G_VIEW | C_VIEW | G_WORD | C_WORD | PSO | QUAD | TABLE | ROOT_VIEW
        | GRAPHICS_CONSTANTS | COMPUTE_CONSTANTS | INDEX_BUFFER | VERTEX_BUFFERS)
}

#[inline]
fn apply(s: &mut crate::draw::State, op: u64, w: &[u64]) {
    match op {
        G_VIEW | C_VIEW => s.set_view(op == C_VIEW, w[0] as u32, w[1], 0),
        G_WORD | C_WORD => s.set_constants(op == C_WORD, w[0] as u32, &[w[1] as u32], w[2] as u32),
        TABLE => s.set_table_noted(w[0] & 1 != 0, (w[0] >> 32) as u32, w[1], (w[0] & 2 != 0).then_some(w[2])),
        ROOT_VIEW => s.set_view(w[0] & 1 != 0, (w[0] >> 32) as u32, w[1], w[2]),
        PSO => {
            let pipeline = w[0] as This;
            crate::pipeline::bound(pipeline);
            s.set_pipeline(pipeline);
        }
        QUAD => s.set_quad_mask(w[0]),
        COMPUTE_CONSTANTS | GRAPHICS_CONSTANTS => {
            let count = w[1] as usize;
            assert!(count <= (w.len() - 2) * 2);
            // SAFETY: tightly packed u32 constants in aligned u64 words, length checked.
            let words = unsafe { std::slice::from_raw_parts(w[2..].as_ptr().cast::<u32>(), count) };
            s.set_constants(op == COMPUTE_CONSTANTS, w[0] as u32, words, (w[0] >> 32) as u32);
        }
        INDEX_BUFFER => {
            let view = if w[0] == 0 { None } else {
                assert!(size_of_val(&w[1..]) >= size_of::<IndexView>());
                // SAFETY: Front records an aligned repr(C) IndexView of plain integers.
                Some(unsafe { &*w[1..].as_ptr().cast::<IndexView>() })
            };
            s.set_index_buffer(view);
        }
        VERTEX_BUFFERS => {
            let (start, count) = (w[0] as u32, (w[0] >> 32) as u32);
            if w[1] == 0 {
                s.clear_vertex_buffers(start, count);
            } else {
                assert!(count as usize <= size_of_val(&w[2..]) / size_of::<VertexView>());
                // SAFETY: Front records aligned repr(C) VertexViews of plain integers.
                let views = unsafe { std::slice::from_raw_parts(w[2..].as_ptr().cast::<VertexView>(), count as usize) };
                s.set_vertex_buffers(start, views);
            }
        }
        _ => unreachable!("not a deferred state update"),
    }
}

const _: () = {
    assert!(std::mem::align_of::<IndexView>() <= std::mem::align_of::<u64>());
    assert!(std::mem::align_of::<VertexView>() <= std::mem::align_of::<u64>());
};

/// The outer translator owns the first call and samples abandonment at
/// multiples of 64. Never consume a call across that sampling point.
#[inline]
pub(super) fn run<'a>(
    state: &mut crate::draw::State,
    first: (u64, &[u64]),
    calls: &mut u64,
    rest: &mut std::iter::Peekable<impl Iterator<Item = (u64, &'a [u64])>>,
) {
    apply(state, first.0, first.1);
    while *calls % 64 != 63 {
        let Some((op, w)) = rest.next_if(|(op, _)| accepts(*op)) else { break };
        apply(state, op, w);
        *calls += 1;
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    use std::hint::black_box;

    fn sample() -> Vec<u64> {
        let mut words = Vec::new();
        for n in 0..24 {
            append_payload(&mut words, G_VIEW, &[1, n * 256], &[]);
            append_payload(&mut words, C_WORD, &[2, n, 3], &[]);
            append_payload(&mut words, ROOT_VIEW, &[(4 << 32) | 1, n, 32], &[]);
            append_payload(&mut words, TABLE, &[(5 << 32) | 2, n, 55], &[]);
            append_payload(&mut words, GRAPHICS_CONSTANTS, &[(1 << 32) | 7, 3], &[&[1; 12]]);
            append_payload(&mut words, G_WORD, &[7, n, 2], &[]);
            append_payload(&mut words, VERTEX_BUFFERS, &[(1 << 32) | 4, 1, 0x1000, 0x0000001000000040], &[]);
            append_payload(&mut words, INDEX_BUFFER, &[1, n, 0x0000002a00000040], &[]);
            append_payload(&mut words, QUAD, &[n], &[]);
            append_payload(&mut words, PSO, &[0], &[]);
        }
        words
    }

    fn replay(words: &[u64], state: &Mutex<crate::draw::State>, batch: bool) -> (u64, usize) {
        let (mut calls, mut locks) = (0, 0);
        let mut iter = commands(words).peekable();
        while let Some((op, w)) = iter.next() {
            calls += 1;
            let mut s = state.lock().unwrap();
            locks += 1;
            if batch { run(&mut s, (op, w), &mut calls, &mut iter); }
            else { apply(&mut s, op, w); }
        }
        (calls, locks)
    }

    #[test]
    fn caldas_packets_preserve_order_and_abandonment_checks() {
        let words = sample();
        let a = Mutex::new(crate::draw::State::default());
        let b = Mutex::new(crate::draw::State::default());
        assert_eq!(replay(&words, &a, false), (240, 240));
        assert_eq!(replay(&words, &b, true), (240, 4));
        assert_eq!(a.lock().unwrap().caldas_snapshot(), b.lock().unwrap().caldas_snapshot());
        b.lock().unwrap().caldas_verify_sample();
        for op in [BARRIER, UPLOAD, Plain::DRAW as u64, Plain::DISPATCH as u64, RESET, CLOSE, COPY_TEXTURE] {
            let mut boundary = vec![];
            append_payload(&mut boundary, G_VIEW, &[0, 1], &[]);
            append_payload(&mut boundary, op, &[], &[]);
            append_payload(&mut boundary, G_VIEW, &[0, 2], &[]);
            let mut iter = commands(&boundary).peekable();
            let mut calls = 1;
            run(&mut b.lock().unwrap(), iter.next().unwrap(), &mut calls, &mut iter);
            assert_eq!(calls, 1);
            assert_eq!(iter.next().unwrap().0, op);
        }
    }

    #[test]
    fn caldas_payload_padding_matches_original_layout() {
        for n in 0..257 {
            let data = vec![n as u8; n];
            let mut words = vec![u64::MAX; 100];
            words.truncate(0);
            append_payload(&mut words, TABLE, &[42, 43], &[&data, &[], &[31; 7]]);
            let mut expected = vec![42, 43];
            for chunk in data.chunks(8) {
                let mut bytes = [0; 8];
                bytes[..chunk.len()].copy_from_slice(chunk);
                expected.push(u64::from_ne_bytes(bytes));
            }
            expected.push(0x001f1f1f1f1f1f1f);
            assert_eq!(commands(&words).next().unwrap(), (TABLE, expected.as_slice()));
        }
    }

    #[test]
    #[ignore = "local timing, no GPU or title required"]
    fn caldas_packet_benchmark() {
        let words = sample();
        let state = Mutex::new(crate::draw::State::default());
        let mut samples = [Vec::new(), Vec::new()];
        for i in 0..12 {
            for j in [i % 2, 1 - i % 2] {
                let t = std::time::Instant::now();
                for _ in 0..2000 {
                    black_box(replay(black_box(&words), &state, j == 1));
                }
                samples[j].push(t.elapsed().as_micros());
            }
        }
        for v in &mut samples { v.sort_unstable(); }
        println!("480000 synthetic updates per round, median us: single={} grouped={}",
            (samples[0][5]+samples[0][6])/2, (samples[1][5]+samples[1][6])/2);
    }
}
