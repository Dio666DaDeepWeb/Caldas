//! Caldas 0.7.3 R2. Queue accounting and admission for speculative graphics.
//! A deferred entry owns no WAITING token. A promotion takes exactly one.
//! The queue lock serializes promotion, warm-up claims and release.
use super::*;

pub(super) fn enabled() -> bool {
    static ON: OnceLock<bool> = OnceLock::new();
    *ON.get_or_init(|| {
        std::env::var("CALDAS_PIPELINES").as_deref() == Ok("priority")
            && !lazy_pipelines()
    })
}

pub(super) fn can_defer(p: &Pending) -> bool {
    !p.computes()
        && !matches!(p.preload_tier(), TIER_DRAWN | TIER_PREDICTED)
        && !p.lasting()
        && !p.shaders.iter().any(|s| s.cull)
        && !p.base.as_ref().is_some_and(|base| prior_quads().contains(base.key()))
}

impl Queue {
    pub(super) fn pop_background(&mut self, worker: usize) -> Option<Arc<Pending>> {
        if worker != 0 || self.has_jobs() {
            return None;
        }
        // A draw can promote any queued entry without searching this list.
        let p = std::iter::from_fn(|| self.background.pop_front())
            .find(|p| p.queue_state.load(Ordering::Relaxed) == DEFERRED)?;
        self.deferred_count -= 1;
        self.begin(worker, &p);
        Some(p)
    }
}

static REMAINING: AtomicUsize = AtomicUsize::new(0);
static FRAME_PAUSE: AtomicU32 = AtomicU32::new(0);
static TYPICAL_US: AtomicU32 = AtomicU32::new(0);

pub(super) fn report(count: usize) {
    REMAINING.store(count, Ordering::Relaxed);
}

pub(crate) fn background_left() -> usize {
    REMAINING.load(Ordering::Relaxed)
}

// The frame thread only publishes a short pause. No waits, locks, syscalls,
// counters in the renderer's inner loop, or reliance on the F9 overlay.
fn pacing(us: u32, typical: u32, pause: u32) -> (u32, u32) {
    let us = us.clamp(1_000, 250_000);
    let usual = if typical == 0 { us } else { typical };
    let hitch = us > (usual + usual / 2).max(20_000) || us > 50_000;
    let average = (15 * usual + us.min(usual * 2)) / 16;
    (average, if hitch { 30 } else { pause.saturating_sub(1) })
}

pub(crate) fn frame_interval(us: u32) {
    if background_left() == 0 {
        return;
    }
    let (average, pause) = pacing(us, TYPICAL_US.load(Ordering::Relaxed), FRAME_PAUSE.load(Ordering::Relaxed));
    TYPICAL_US.store(average, Ordering::Relaxed);
    FRAME_PAUSE.store(pause, Ordering::Relaxed);
}

pub(super) fn idle() -> bool {
    !PHASE_PRELOADS.enabled(bulk_building())
        && !phases_pending(&LISTING, &WAITING)
        && IN_WAIT.load(Ordering::Relaxed) == 0
        && FRAME_PAUSE.load(Ordering::Relaxed) == 0
}

pub(super) fn room(headroom: Option<(u64, u64)>) -> bool {
    headroom.is_some_and(|(commit, ram)| commit.min(ram) >= COMMIT_LOW_BYTES)
}

pub(super) fn cooldown(cost: Duration) -> Duration {
    cost.clamp(Duration::from_millis(8), Duration::from_millis(250))
}

pub(super) fn delay(resume: Option<Instant>, now: Instant) -> Duration {
    resume.map_or(Duration::ZERO, |at| at.saturating_duration_since(now))
}

#[cfg(test)]
mod checks {
    use super::*;
    use super::super::tests::test_shader;

    fn graphics() -> Arc<Pending> {
        Arc::new(Pending::new(vec![test_shader("pixel", "1234567890abcdef")], None))
    }

    #[test]
    fn caldas_keeps_compute_history_predictions_and_culling_foreground() {
        let p = graphics();
        assert!(can_defer(&p));
        p.mark_preload_drawn();
        assert!(!can_defer(&p));
        p.preload_tier.store(TIER_PREDICTED, Ordering::Relaxed);
        assert!(!can_defer(&p));
        assert!(!can_defer(&Pending::new(vec![test_shader("compute", "0123456789abcdef")], None)));
        let mut cull = test_shader("pixel", "1234567890abcdef");
        Arc::get_mut(&mut cull).unwrap().cull = true;
        assert!(!can_defer(&Pending::new(vec![cull], None)));
    }

    #[test]
    fn caldas_promotes_once_without_blocking_start_or_recompiling() {
        let mut queue = Queue::new();
        let a = graphics();
        let b = graphics();
        let c = graphics();
        for p in [&a, &b, &c] {
            assert_eq!(queue.push(p, DEFERRED), Some(false));
            assert_eq!(queue.push(p, DEFERRED), None);
        }
        assert!(!queue.has_jobs());
        assert_eq!(queue.deferred_count, 3);
        assert!(queue.pop_background(1).is_none());
        assert_eq!(queue.push(&b, QUEUED), Some(true));
        assert_eq!(queue.push(&b, REQUESTED), Some(false));
        assert_eq!(queue.push(&c, REQUESTED), Some(true));
        assert_eq!(queue.push(&c, REQUESTED), None);
        assert_eq!(queue.deferred_count, 1);
        assert!(queue.pop_background(0).is_none());
        assert!(Arc::ptr_eq(&queue.pop(1).unwrap(), &b));
        assert!(Arc::ptr_eq(&queue.pop(0).unwrap(), &c));
        assert!(queue.pop(0).is_none());
        assert!(Arc::ptr_eq(&queue.pop_background(0).unwrap(), &a));
        assert_eq!(queue.push(&a, REQUESTED), None);
        assert!(queue.pop_background(0).is_none());
        assert_eq!(queue.deferred_count, 0);
        assert!(a.was_deferred.load(Ordering::Relaxed));
        a.warmed.store(true, Ordering::Relaxed);
        a.queue_state.store(NOT_QUEUED, Ordering::Relaxed);
        assert_eq!(queue.push(&a, DEFERRED), None);
        assert_eq!(queue.push(&a, REQUESTED), Some(true));
    }

    #[test]
    fn caldas_pacing_suspends_on_spikes_and_memory_pressure() {
        let (typical, pause) = pacing(45_000, 16_667, 0);
        assert_eq!(pause, 30);
        assert!(typical < 20_000);
        let mut left = pause;
        for _ in 0..30 { left = pacing(16_667, typical, left).1; }
        assert_eq!(left, 0);
        assert_eq!(pacing(60_000, 55_000, 0).1, 30);
        assert!(!room(None));
        assert!(!room(Some((1 << 30, 8 << 30))));
        assert!(!room(Some((8 << 30, 1 << 30))));
        assert!(room(Some((4 << 30, 3 << 30))));
        let t = Instant::now();
        assert_eq!(delay(Some(t), t), Duration::ZERO);
        assert_eq!(cooldown(Duration::from_secs(2)), Duration::from_millis(250));
    }

    #[test]
    fn caldas_large_queue_conserves_jobs() {
        let mut q = Queue::new();
        let mut promoted = 0;
        for n in 0..96_000 {
            let p = Arc::new(Pending::new(Vec::new(), None));
            assert_eq!(q.push(&p, DEFERRED), Some(false));
            if n % 43 == 0 {
                assert_eq!(q.push(&p, REQUESTED), Some(true));
                promoted += 1;
            }
        }
        let mut ready = 0;
        while q.pop(0).is_some() { ready += 1; }
        assert_eq!(ready, promoted);
        assert_eq!(q.deferred_count + ready, 96_000);
        let mut warmed = 0;
        while q.pop_background(0).is_some() { warmed += 1; }
        assert_eq!(ready + warmed, 96_000);
        assert_eq!(q.deferred_count, 0);
    }

    #[test]
    #[ignore = "optional offline projection using a local pipeline history"]
    fn caldas_history_projection() {
        let path = std::env::var_os("CALDAS_TEST_HISTORY").expect("folder containing creation and draw history");
        let (list, drawn, quads) = crate::pipeline::created::caldas_fixture(std::path::Path::new(&path));
        let targets: HashSet<_> = list.iter().filter(|r| quads.contains(&r.key()))
            .filter_map(|r| r.graphics().map(|g| g.target_set())).collect();
        let mut queue = Queue::new();
        let (mut front, mut total, mut dispatch) = (0, 0, 0);
        for r in &list {
            let shaders = r.shaders.iter().map(|(stage, hash)| test_shader(stage, hash)).collect();
            let p = Arc::new(Pending::new(shaders, r.graphics()));
            let variant = p.graphics.as_ref().is_some_and(|g| targets.contains(&g.target_set()));
            let quad = variant.then(|| Arc::new(Pending::quad_of(&p)));
            for job in std::iter::once(p.clone()).chain(quad) {
                if drawn.contains(job.key()) || (job.base.is_some() && quads.contains(p.key())) {
                    job.mark_preload_drawn();
                }
                let priority = if can_defer(&job) { DEFERRED } else { QUEUED };
                dispatch += usize::from(job.computes());
                front += usize::from(queue.push(&job, priority).unwrap());
                total += 1;
            }
        }
        println!("Caldas offline projection: total={total} foreground={front} background={} compute={dispatch}", queue.deferred_count);
        assert!(total > 0);
        assert_eq!(total, front + queue.deferred_count);
        let mut count = 0;
        while queue.pop(0).is_some() { count += 1; }
        assert_eq!(count, front);
        while queue.pop_background(0).is_some() { count += 1; }
        assert_eq!(count, total);
    }
}
