pub(crate) fn draw(
    pixels: &mut [u32; 704],
    tick: i32,
    rise: i32,
    recording: bool,
    state: i32,
    last: i32,
) -> i32 {
    let (ink, fur, light, cream, rust) =
        (0xFF392136, 0xFFF97728, 0xFFFFAA41, 0xFFFFF2CF, 0xFFBB4023);
    let breath = i32::from(tick % 24 < 12);
    let wag = ((tick as f64 * 0.23).sin() * 2.).round_ties_even() as i32;
    let phase = (tick / 2) % 3;
    let mut key = rise
        | (breath << 3)
        | ((wag + 2) << 4)
        | (i32::from(tick % 43 < 3) << 7)
        | (i32::from(tick % 38 < 2) << 8);
    if recording {
        key |= (1 + tick % 4) << 9;
    }
    if state != 0 {
        key |= (state << 13) | (phase << 17);
    }
    if key == last {
        return key;
    }
    pixels.fill(0);
    let mut r = |x: i32, y: i32, w: i32, h: i32, color: u32| {
        for j in y..y + h {
            let i = (j * 32 + x) as usize;
            pixels[i..i + w as usize].fill(color);
        }
    };
    r(4, 20, 24, 1, 0x55392136);
    // Tail sweeps up behind the right shoulder.
    for i in 0..9 {
        let y = 15 - i * i / 7 + wag * i / 8;
        let h = if i < 6 { 7 } else { 13 - i };
        r(19 + i, y - 1, 4, h, ink);
        r(20 + i, y, 2, h - 2, if i >= 6 { cream } else { fur });
    }
    let back = 12 - rise;
    r(6, back, 17, 20 - back, ink);
    r(7, back + 1, 15, 18 - back, fur);
    r(12, back + 1, 6, 18 - back, cream);
    for i in 0..2 {
        let x = 7 + i * 10;
        r(x, 17, 5, 3, ink);
        r(x + 1, 17, 3, 2, cream);
    }
    let top = 8 - rise + breath;
    let mut p = |x, y, w, h, color| r(x, y + top, w, h, color);
    for i in 0..2 {
        let a = if i == 0 { 5 } else { 18 };
        let twitch = i32::from(tick % 43 < 3 && i == 1);
        p(a, -2 + twitch, 6, 5, ink);
        p(a + 1, -3 + twitch, 3, 2, ink);
        p(a + 1, -2 + twitch, 3, 5, fur);
        p(a + 2, twitch, 2, 3, 0xFFFFAB88);
    }
    p(6, 1, 17, 10, ink);
    p(4, 4, 21, 5, ink);
    p(9, 10, 11, 2, ink);
    p(7, 2, 15, 8, fur);
    p(5, 4, 19, 4, fur);
    p(9, 2, 10, 1, light);
    p(6, 8, 17, 1, rust);
    p(9, 9, 11, 1, cream);
    p(10, 10, 9, 1, cream);
    for i in 0..2 {
        let x = 7 + i * 10;
        p(x, 7, 5, 2, cream);
        p(x + 2, 6, 2, 2, cream);
        p(x, 6, 2, 1, 0xFFFF9970);
        if rise < 2 || tick % 38 < 2 {
            p(x + 2, 5, 3, 1, ink);
        } else {
            p(x + 2, 4, 2, if rise == 2 { 2 } else { 3 }, ink);
            p(x + 2, 4, 1, 1, 0xFFFFFFFF);
        }
    }
    p(12, 8, 5, 2, cream);
    p(13, 7, 3, 1, ink);
    p(14, 8, 1, 1, ink);
    if rise == 2 || recording {
        p(14, 9, 1, 1, 0xFFE8404A);
    }
    if rise == 0 {
        let y = 2 - breath;
        r(24, y, 3, 1, ink);
        r(25, y + 1, 1, 1, ink);
        r(24, y + 2, 3, 1, ink);
    }
    if recording {
        for i in 0..3 {
            r(26 + i * 2, 5, 1, 1 + (tick + i) % 4, 0xFFFF425D);
        }
    }
    if !recording && rise > 1 {
        let (sky, pink) = (0xFF88DAFF, 0xFFFF839B);
        match state {
            2 => {
                // Research

                let x = 18 + phase;
                r(x, 8, 5, 7, ink);
                r(x - 1, 9, 7, 5, ink);
                r(x, 10, 5, 3, sky);
                r(x + 1, 9, 3, 5, sky);
                r(x + 1, 10, 1, 2, cream);
                r(x + 5, 14, 2, 2, ink);
                r(x + 6, 16, 2, 2, ink);
            }
            3 => {
                // Work

                r(9, 14, 13, 6, ink);
                r(10, 15, 11, 4, 0xFF514866);
                r(8, 20, 15, 1, sky);
                r(11, 16, 2 + phase * 2, 1, sky);
                r(11, 18, 3, 1, cream);
            }
            1 => {
                // Thinking

                for i in 0..3 {
                    r(24 + 3 * i, if i == phase { 1 } else { 3 }, 2, 2, cream);
                }
            }
            5 => {
                // Reply

                r(25, 2 + phase, 2, 2, pink);
                r(28, 2 + phase, 2, 2, pink);
                r(26, 4 + phase, 3, 1, pink);
                r(27, 5 + phase, 1, 1, pink);
            }
            6 => {
                // Trouble
                r(26, phase, 2, 4, pink);
                r(26, phase + 5, 2, 2, pink);
            }
            7 => {
                // Waiting
                r(25, 1, 2, 5, light);
                r(29, 1, 2, 5, light);
            }
            _ => {}
        }
    }

    key
}
/// Safety: output must point to an exclusive buffer of 704 BGRA pixels.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_frame(
    output: *mut [u32; 704],
    tick: i32,
    rise: i32,
    mic: i32,
    state: i32,
    last: i32,
) -> i32 {
    if output.is_null()
        || !(0..=i32::MAX - 3).contains(&tick)
        || !(0..=4).contains(&rise)
        || !(0..=7).contains(&state)
    {
        return last;
    }
    draw(unsafe { &mut *output }, tick, rise, mic != 0, state, last)
}
#[test]
fn matches_wpf_frames() {
    let mut out = [0; 704];
    let mut hash = 14695981039346656037u64;
    let mut key = -1;
    for tick in 0..120 {
        for rise in 0..=4 {
            for state in 0..8 {
                for mic in [false, true] {
                    key = draw(&mut out, tick, rise, mic, state, key);
                    for v in out {
                        hash = (hash ^ v as u64).wrapping_mul(1099511628211);
                    }
                }
            }
        }
    }
    assert_eq!(hash, 10321057306875035054);
}

// The window host schedules only the next frame. After settling, wait for input.
#[repr(C)]
#[derive(Default)]
struct Animation {
    previous: i32,
    nap: i32,
    rise: i32,
    frame: i32,
    delay_ms: i32,
}
impl Animation {
    fn advance(&mut self, tick: i32, active: bool, recording: bool) {
        if self.previous / 2 != tick / 2 {
            self.rise = (self.rise + if active { 1 } else { -1 }).clamp(0, 4);
        }
        self.previous = tick;
        if !active && self.rise == 0 {
            self.frame = 4 + 12 * self.nap;
            self.nap += 1;
            self.delay_ms = if self.nap == 4 { 0 } else { 650 };
            if self.delay_ms == 0 {
                self.nap = 0;
            }
        } else {
            self.nap = 0;
            self.frame = tick;
            self.delay_ms = if active && self.rise == 4 && !recording {
                200
            } else {
                100
            };
        }
    }
}
/// Safety: a valid, exclusive Animation initialized by the host.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_advance(anim: *mut Animation, tick: i32, active: i32, recording: i32) {
    if let Some(a) = unsafe { anim.as_mut() } {
        a.advance(tick, active != 0, recording != 0);
    }
}
#[test]
fn sleep_is_event_driven() {
    let mut a = Animation::default();
    for t in 1..=8 {
        a.advance(t, true, false);
    }
    assert_eq!((a.rise, a.delay_ms), (4, 200));
    a.advance(9, true, true);
    assert_eq!(a.delay_ms, 100);
    for t in 10..=16 {
        a.advance(t, false, false);
    }
    assert_eq!((a.rise, a.frame, a.delay_ms), (0, 4, 650));
    for t in [22, 29, 35] {
        a.advance(t, false, false);
    }
    assert_eq!((a.frame, a.delay_ms), (40, 0));
    a.advance(40, true, false);
    assert_eq!((a.rise, a.delay_ms), (1, 100));
}
#[test]
#[ignore = "medição explícita em tests/frames.ps1"]
fn frame_benchmark() {
    let mut out = [0; 704];
    let mut samples = [std::time::Duration::ZERO; 9];
    for sample in &mut samples {
        let start = std::time::Instant::now();
        let mut key = -1;
        for tick in 0..120 {
            for rise in 0..=4 {
                for state in 0..8 {
                    for mic in [false, true] {
                        key = draw(&mut out, tick, rise, mic, state, key);
                        std::hint::black_box(&out);
                    }
                }
            }
        }
        *sample = start.elapsed();
    }
    samples.sort_unstable();
    println!("{:.3} ms / 9600 frames", samples[4].as_secs_f64() * 1000.);
}
