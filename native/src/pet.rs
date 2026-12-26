use std::{
    cell::Cell,
    mem::{size_of, zeroed},
    ptr::{null, null_mut},
};
use windows_sys::{
    Win32::{
        Foundation::*,
        Graphics::Gdi::*,
        System::LibraryLoader::GetModuleHandleW,
        UI::{
            Controls::{TOOLTIPS_CLASSW, TTF_IDISHWND, TTF_SUBCLASS, TTM_ADDTOOLW, TTTOOLINFOW},
            Input::KeyboardAndMouse::*,
            WindowsAndMessaging::*,
        },
    },
    core::w,
};

type Event = extern "C" fn(i32, i32, i32);
thread_local! {static LISTENER:Cell<Option<Event>>=const{Cell::new(None)};}

unsafe extern "system" fn procedure(hwnd: HWND, msg: u32, w: WPARAM, l: LPARAM) -> LRESULT {
    unsafe {
        let event = match msg {
            WM_MOUSEACTIVATE => return MA_NOACTIVATE as isize,
            WM_LBUTTONDOWN | WM_LBUTTONDBLCLK => {
                SetCapture(hwnd);
                if msg == WM_LBUTTONDOWN { 1 } else { 2 }
            }
            WM_MOUSEMOVE if GetCapture() == hwnd => 3,
            WM_MOUSEMOVE => 4,
            WM_LBUTTONUP if GetCapture() == hwnd => {
                ReleaseCapture();
                5
            }
            WM_RBUTTONUP if GetCapture() != hwnd => 6,
            WM_CLOSE => 7,
            WM_NCDESTROY => {
                LISTENER.set(None);
                return DefWindowProcW(hwnd, msg, w, l);
            }
            _ => return DefWindowProcW(hwnd, msg, w, l),
        };
        if let Some(callback) = LISTENER.get() {
            let mut pt = POINT { x: 0, y: 0 };
            GetCursorPos(&mut pt);
            callback(event, pt.x, pt.y)
        }
        0
    }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_pet_create(callback: Event) -> HWND {
    unsafe {
        let module = GetModuleHandleW(null());
        let name = w!("Pipa.NativeFox");
        let mut cls: WNDCLASSW = zeroed();
        cls.style = CS_DBLCLKS;
        cls.lpfnWndProc = Some(procedure);
        cls.hInstance = module;
        cls.hCursor = LoadCursorW(0, IDC_HAND);
        cls.lpszClassName = name;
        if RegisterClassW(&cls) == 0 && GetLastError() != ERROR_CLASS_ALREADY_EXISTS {
            return 0;
        }
        let hwnd = CreateWindowExW(
            WS_EX_LAYERED | WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE,
            name,
            w!("Pipa • Fox"),
            WS_POPUP,
            0,
            0,
            108,
            75,
            0,
            0,
            module,
            null(),
        );
        if hwnd != 0 {
            LISTENER.set(Some(callback));
            let tooltip = CreateWindowExW(
                WS_EX_TOPMOST,
                TOOLTIPS_CLASSW,
                null(),
                WS_POPUP,
                0,
                0,
                0,
                0,
                hwnd,
                0,
                module,
                null(),
            );
            if tooltip != 0 {
                let mut tool: TTTOOLINFOW = zeroed();
                tool.cbSize = size_of::<TTTOOLINFOW>() as u32;
                tool.hwnd = hwnd;
                tool.uId = hwnd as usize;
                tool.uFlags = TTF_IDISHWND | TTF_SUBCLASS;
                tool.lpszText=w!("Clique para falar • botão direito para o chat • dois cliques para tela cheia • arraste para mover").cast_mut();
                SendMessageW(
                    tooltip,
                    TTM_ADDTOOLW,
                    0,
                    (&tool as *const TTTOOLINFOW) as isize,
                );
            }
        }
        hwnd
    }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_pet_window(hwnd: HWND, op: i32, x: i32, y: i32) {
    unsafe {
        match op {
            0 => {
                DestroyWindow(hwnd);
            }
            1 => {
                ShowWindow(hwnd, SW_SHOWNOACTIVATE);
            }
            2 => {
                ShowWindow(hwnd, SW_HIDE);
            }
            3 => {
                SetWindowPos(
                    hwnd,
                    0,
                    x,
                    y,
                    0,
                    0,
                    SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOZORDER,
                );
            }
            _ => {}
        }
    }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_pet_frame(
    hwnd: HWND,
    width: i32,
    height: i32,
    flip: i32,
    tick: i32,
    rise: i32,
    mic: i32,
    state: i32,
    last: i32,
) -> i32 {
    if !(1..=2048).contains(&width)
        || !(1..=2048).contains(&height)
        || !(0..=4).contains(&rise)
        || !(0..=7).contains(&state)
        || !(0..=i32::MAX - 3).contains(&tick)
    {
        return last;
    }
    let mut pixels = [0; 704];
    let key = crate::art::draw(&mut pixels, tick, rise, mic != 0, state, last);
    if key == last {
        return last;
    }
    unsafe {
        let dc = CreateCompatibleDC(0);
        if dc == 0 {
            return last;
        }
        let mut info: BITMAPINFO = zeroed();
        info.bmiHeader.biSize = size_of::<BITMAPINFOHEADER>() as u32;
        info.bmiHeader.biWidth = width;
        info.bmiHeader.biHeight = -height;
        info.bmiHeader.biPlanes = 1;
        info.bmiHeader.biBitCount = 32;
        let mut data = null_mut();
        let bitmap = CreateDIBSection(dc, &info, DIB_RGB_COLORS, &mut data, 0, 0);
        if bitmap == 0 {
            DeleteDC(dc);
            return last;
        }
        let dst = std::slice::from_raw_parts_mut(data.cast::<u32>(), (width * height) as usize);
        for y in 0..height {
            for x in 0..width {
                let col = if flip == 0 { x } else { width - 1 - x };
                let pixel = pixels
                    [(((2 * y + 1) * 11 / height) * 32 + (2 * col + 1) * 16 / width) as usize];
                // A nearly transparent background keeps the same rectangular hit target.
                dst[(y * width + x) as usize] = match pixel {
                    0 => 0x01000000,
                    0x55392136 => 0x55130B12,
                    _ => pixel,
                };
            }
        }
        let old = SelectObject(dc, bitmap);
        let blend = BLENDFUNCTION {
            BlendOp: AC_SRC_OVER as u8,
            BlendFlags: 0,
            SourceConstantAlpha: 255,
            AlphaFormat: AC_SRC_ALPHA as u8,
        };
        let updated = UpdateLayeredWindow(
            hwnd,
            0,
            null(),
            &SIZE {
                cx: width,
                cy: height,
            },
            dc,
            &POINT { x: 0, y: 0 },
            0,
            &blend,
            ULW_ALPHA,
        );
        SelectObject(dc, old);
        DeleteObject(bitmap);
        DeleteDC(dc);
        if updated != 0 { key } else { last }
    }
}
