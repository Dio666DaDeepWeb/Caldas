//! Caldas HUD. Both displays consume existing counters; no sampling on the render thread.
use super::{Band, Panel, Row, Span, Tone};
use std::sync::OnceLock;

pub(crate) fn pt() -> bool {
    static PT: OnceLock<bool> = OnceLock::new();
    *PT.get_or_init(|| std::env::var("CALDAS_LANGUAGE").as_deref() == Ok("pt"))
}

pub(crate) fn tr<'a>(en: &'a str, portuguese: &'a str) -> &'a str {
    if pt() { portuguese } else { en }
}

fn label(column: u16, text: impl Into<String>, tone: Tone) -> Span {
    Span { column, text: text.into(), tone }
}

pub(crate) fn title(width: u16, caption: &str) -> Row {
    Row {
        band: Band::Title,
        spans: vec![
            label(3, "CALDAS", Tone::Heading),
            label(width.saturating_sub(caption.len() as u16), caption, Tone::Now),
        ],
    }
}

pub(crate) fn meter(done: u64, total: u64, colour: [u8; 3], thick: u8) -> Row {
    let fraction = u128::from(done.min(total)) * u128::from(u16::MAX) / u128::from(total.max(1));
    Row {
        band: Band::Meter { parts: vec![(fraction as u16, colour)], mark: None, thick },
        spans: vec![],
    }
}

fn compact_count(n: u64) -> String {
    if n < 10_000_000 { n.to_string() } else { format!("{n:.2e}") }
}

/// The denominator belongs to the current batch, not the whole game.
pub(crate) fn pipelines(made: u64, total: u64, limit: Option<(bool, usize)>, portuguese: bool) -> Panel {
    const WIDTH: u16 = 36;
    let done = made.min(total);
    let remaining = total - done;
    let percent = if total == 0 { "--%".to_owned() } else {
        format!("{}%", 100 * u128::from(done) / u128::from(total))
    };
    let counts = format!("{} / {}", compact_count(done), compact_count(total));
    let caption = if portuguese { "A COMPILAR PIPELINES" } else { "COMPILING PIPELINES" };
    let mut rows = vec![
        title(WIDTH, caption),
        Row { band: Band::Head, spans: vec![
            label(0, percent, Tone::Heading),
            label(WIDTH - counts.len() as u16, counts, Tone::Text),
        ] },
        meter(done, total, super::accent_rgb(), 6),
    ];
    let status = match (portuguese, total, remaining) {
        (true, 0, _) => "A preparar a fila",
        (false, 0, _) => "Preparing queue",
        (true, _, 0) => "A concluir",
        (false, _, 0) => "Finishing",
        (true, _, _) => "Por compilar",
        (false, _, _) => "Remaining",
    };
    let mut spans = vec![label(0, status, Tone::Dim)];
    if remaining > 0 {
        let count = compact_count(remaining);
        spans.push(label(WIDTH - count.len() as u16, count, Tone::Value));
    }
    rows.push(Row { band: Band::Plain, spans });
    if let Some((commit, slots)) = limit {
        let resource = if commit { "Windows commit" } else if portuguese { "RAM" } else { "available RAM" };
        let message = if portuguese {
            format!("{resource} | limite de {slots} tarefas")
        } else {
            let workers = if slots == 1 { "worker" } else { "workers" };
            format!("Low {resource} - up to {slots} {workers}")
        };
        rows.push(Row { band: Band::Plain, spans: vec![label(0, message, Tone::Fixed)] });
    }
    Panel { columns: WIDTH, rows }
}

#[cfg(test)]
pub(crate) fn preview(panel: &Panel, name: &str) {
    if let Some(dir) = std::env::var_os("CALDAS_PREVIEW_DIR") {
        let image = super::raster(panel, super::Look::corner(1.0));
        let path = std::path::PathBuf::from(dir).join(format!("{name}.ppm"));
        let mut bytes = format!("P6\n{} {}\n255\n", image.width, image.height).into_bytes();
        bytes.extend_from_slice(image.pixels.as_flattened());
        std::fs::write(path, bytes).unwrap();
    }
}

#[cfg(test)]
mod tests {
    use super::*;
    #[test]
    fn caldas_banner_boundaries_and_translations() {
        for pt in [false, true] {
            for (made, total, status) in [(0, 0, "--%"), (2, 3, "66%"), (99, 100, "99%"),
                (3, 2, "100%"), (u64::MAX - 1, u64::MAX, "99%")] {
                let p = pipelines(made, total, Some((true, 2)), pt);
                assert_eq!(p.rows[1].spans[0].text, status);
                for row in &p.rows {
                    for s in &row.spans {
                        assert!(s.text.is_ascii() && s.column as usize + s.text.len() <= p.columns as usize);
                    }
                }
            }
            preview(&pipelines(4260, 6000, None, pt), if pt { "pipelines-pt" } else { "pipelines-en" });
        }
    }
}
