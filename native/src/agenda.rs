// Local wall-clock ticks since 0001-01-01, matching the persisted Windows schedule.
const DAY: i64 = 864_000_000_000;
const LIMIT: i64 = 3652059 * DAY;

fn next(start: i64, from: i64, daily: bool, done: bool, skip: &[i32]) -> i64 {
    if !(0..LIMIT).contains(&start) || !(0..LIMIT).contains(&from) {
        return -1;
    }
    let mut t = start;
    if daily {
        if t < from {
            t += ((from - t + DAY - 1) / DAY) * DAY;
        }
    } else if done || t < from {
        return -1;
    }
    if !skip.is_empty() {
        let mut days = skip.to_vec();
        days.sort_unstable();
        for d in days {
            if i64::from(d) > t / DAY {
                break;
            }
            if i64::from(d) == t / DAY {
                if !daily {
                    return -1;
                }
                t += DAY;
            }
        }
    }
    if t >= LIMIT || t == 0 { -1 } else { t }
}
/// Safety: skip points to count consecutive valid day numbers or is null for zero.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_next(
    start: i64,
    from: i64,
    daily: i32,
    done: i32,
    skip: *const i32,
    count: i32,
) -> i64 {
    let days = if count == 0 {
        &[][..]
    } else if skip.is_null() || count < 0 {
        return -1;
    } else {
        unsafe { std::slice::from_raw_parts(skip, count as usize) }
    };
    next(start, from, daily != 0, done != 0, days)
}
#[test]
fn exact_due_and_snooze() {
    assert_eq!(next(DAY, DAY, false, false, &[]), DAY);
    assert_eq!(next(DAY, DAY + 1, false, false, &[]), -1);
    assert_eq!(next(DAY, DAY, false, true, &[]), -1);
    assert_eq!(next(DAY, DAY, false, false, &[1]), -1);
    assert_eq!(
        next(DAY + 1, DAY + 2, true, false, &[3, 2, 3, 1]),
        4 * DAY + 1
    );
    assert_eq!(next(LIMIT - 2, LIMIT - 1, true, false, &[]), -1);
}
#[test]
fn matches_calendar_loop() {
    for daily in [false, true] {
        for start in 1..32 {
            for from in 1..70 {
                let base = DAY * start + 3;
                let now = DAY * from + 4;
                let mut expected = base;
                let days = [2, 4, 5, 10, 11, 12, 63];
                while expected < now || days.contains(&((expected / DAY) as i32)) {
                    if !daily {
                        expected = -1;
                        break;
                    }
                    expected += DAY;
                }
                assert_eq!(next(base, now, daily, false, &days), expected);
            }
        }
    }
}
