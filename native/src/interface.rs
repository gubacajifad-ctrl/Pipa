#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_template(id: i32, len: *mut i32) -> *const u8 {
    let data: &[u8] = match id {
        0 => include_bytes!("../ui/Fox.xaml"),
        1 => include_bytes!("../ui/Panel.xaml"),
        2 => include_bytes!("../ui/Studio.xaml"),
        3 => include_bytes!("../ui/icons.tsv"),
        _ => return std::ptr::null(),
    };
    if len.is_null() {
        return std::ptr::null();
    }
    unsafe { *len = data.len() as i32 };
    data.as_ptr()
}
#[repr(C)]
struct Layout {
    x: f64,
    y: f64,
    left: f64,
    top: f64,
    width: f64,
    height: f64,
    sx: f64,
    sy: f64,
    room: f64,
    bx: f64,
    by: f64,
    tx: f64,
    ty: f64,
    flip: i32,
}
#[unsafe(no_mangle)]
extern "C" fn pipa_layout(
    x: f64,
    y: f64,
    l: f64,
    t: f64,
    r: f64,
    b: f64,
    w: f64,
    h: f64,
    expanded: i32,
) -> Layout {
    let x = x.min(r - 108.).max(l);
    let y = y.min(b - 75.).max(t);
    let before = x - l;
    let after = r - x - 108.;
    let left_side = before >= 300. || before >= after;
    let room = before.max(after).min(300.);
    let open = expanded != 0;
    let sx = if open && left_side { room } else { 0. };
    let top = if open {
        (y - 31.).min(b - 138.).max(t)
    } else {
        y
    };
    let sy = y - top;
    let edge = if left_side { sx } else { sx + 108. };
    Layout {
        x,
        y,
        left: x - sx,
        top,
        width: if open { 108. + room } else { 108. },
        height: if open { 138. } else { 75. },
        sx,
        sy,
        room,
        bx: if left_side { edge - w } else { edge },
        by: (sy + 39. - h / 2.).min(138. - h).max(0.),
        tx: edge + if left_side { -1. } else { 1. },
        ty: sy + 31.,
        flip: i32::from(!left_side),
    }
}

#[test]
fn bubble_fits_both_edges() {
    for x in [0., 1172.] {
        let p = pipa_layout(x, 645., 0., 0., 1280., 720., 300., 70., 1);
        assert!(p.left + p.bx >= 0. && p.left + p.bx + 300. <= 1280.);
        assert!(p.bx + 300. <= p.sx || p.bx >= p.sx + 108.);
        assert_eq!((p.left + p.sx, p.top + p.sy), (x, 645.));
    }
}
