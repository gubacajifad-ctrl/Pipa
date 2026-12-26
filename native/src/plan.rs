// The host supplies parsed requests and performs permission checks before executing.
// One plan lives for one goal. Never retain results after the goal ends.
const MAX: usize = 12;
#[derive(Default)]
struct Plan {
    verify: bool,
    check_screen: bool,
    steps: usize,
    misses: usize,
    seen: Vec<String>,
    tracked: bool,
}
#[repr(i32)]
#[derive(Debug, PartialEq)]
enum Step {
    Execute,
    VerifyAfter,
    Finished,
    TooMany,
    NoRoom,
    Duplicate,
    Invalid,
}
impl Plan {
    fn decide(&mut self, action: &str, arg: &str) -> Step {
        if self.check_screen && action != "screen" {
            return Step::Invalid;
        }
        self.steps += 1;
        if action == "finish" {
            return Step::Finished;
        }
        if self.steps > MAX {
            return Step::TooMany;
        }
        let max = match action {
            "open" | "keyboard" | "tasks" | "extension" | "skill" => 1,
            "mouse" | "browse" => 2,
            "screen" | "link" => MAX as u8,
            _ => return Step::Invalid,
        };
        self.check_screen = self.verify && matches!(action, "mouse" | "keyboard");
        if self.check_screen && self.steps == MAX {
            return Step::NoRoom;
        }
        // At most 12 steps. Keep only repeat-sensitive actions, no hash table.
        self.tracked = !matches!(action, "screen" | "link");
        if !self.tracked {
            return Step::Execute;
        }
        let mut key = String::with_capacity(action.len() + 1 + arg.len());
        key.push_str(action);
        key.push(' ');
        key.extend(arg.trim().chars().flat_map(char::to_uppercase));
        if self.seen.iter().filter(|x| **x == key).count() >= usize::from(max) {
            return Step::Duplicate;
        }
        self.seen.push(key);
        if self.check_screen {
            Step::VerifyAfter
        } else {
            Step::Execute
        }
    }
    fn missing(&mut self) -> bool {
        self.misses += 1;
        if self.tracked
            && let Some(last) = self.seen.pop()
        {
            self.seen.retain(|s| s != &last);
        }
        self.verify && self.misses <= 2
    }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_plan_new(verify: i32) -> *mut Plan {
    Box::into_raw(Box::new(Plan {
        verify: verify != 0,
        ..Default::default()
    }))
}
/// Safety: handle is returned by pipa_plan_new and released exactly once.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_plan_free(plan: *mut Plan) {
    if !plan.is_null() {
        drop(unsafe { Box::from_raw(plan) });
    }
}
/// Safety: plan is exclusively borrowed and the input slices live through this call.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_decide(
    plan: *mut Plan,
    op: *const u16,
    n: i32,
    arg: *const u16,
    m: i32,
) -> Step {
    if plan.is_null()
        || op.is_null()
        || arg.is_null()
        || !(1..=16).contains(&n)
        || !(0..=12000).contains(&m)
    {
        return Step::Invalid;
    }
    let read = |p, len| String::from_utf16(unsafe { std::slice::from_raw_parts(p, len as usize) });
    match (read(op, n), read(arg, m)) {
        (Ok(action), Ok(value)) => unsafe { &mut *plan }.decide(&action, &value),
        _ => Step::Invalid,
    }
}
/// Safety: a live plan, exclusively borrowed.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_missing(plan: *mut Plan) -> i32 {
    i32::from(unsafe { plan.as_mut() }.is_some_and(Plan::missing))
}
#[test]
fn never_skip_verification() {
    let mut p = Plan {
        verify: true,
        ..Default::default()
    };
    assert_eq!(p.decide("keyboard", "texto"), Step::VerifyAfter);
    assert_eq!(p.decide("finish", "ok"), Step::Invalid);
    assert_eq!(p.decide("screen", ""), Step::Execute);
    assert_eq!(p.decide("keyboard", " TEXTO "), Step::Duplicate);
    let mut p = Plan {
        verify: true,
        steps: MAX - 1,
        ..Default::default()
    };
    assert_eq!(p.decide("mouse", "ok"), Step::NoRoom);
}
#[test]
fn bounded_retries() {
    let mut p = Plan {
        verify: true,
        ..Default::default()
    };
    for i in 0..3 {
        assert_eq!(p.decide("keyboard", "Olá"), Step::VerifyAfter);
        assert_eq!(p.missing(), i < 2);
        assert_eq!(p.decide("screen", ""), Step::Execute);
    }
    assert_eq!(p.decide("unknown", ""), Step::Invalid);
}

#[test]
fn missing_screen_does_not_forget_a_previous_action() {
    let mut p = Plan {
        verify: true,
        ..Default::default()
    };
    assert_eq!(p.decide("open", "editor"), Step::Execute);
    assert_eq!(p.decide("screen", ""), Step::Execute);
    assert!(p.missing());
    assert_eq!(p.decide("open", "editor"), Step::Duplicate);
}
