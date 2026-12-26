use super::{Client, Notify, pipa_web};
use std::{cell::RefCell, collections::HashMap, mem::zeroed, ptr::null};
use windows::Win32::Foundation::HWND as Handle;
use windows::core::PCWSTR as Wide;
use windows_sys::{
    Win32::{
        Foundation::*,
        Graphics::Gdi::*,
        System::LibraryLoader::GetModuleHandleW,
        UI::{
            Controls::{DRAWITEMSTRUCT, EM_SETMARGINS},
            Input::KeyboardAndMouse::SetFocus,
            WindowsAndMessaging::*,
        },
    },
    core::{PCWSTR, w},
};

const BACK: usize = 4;
const FORWARD: usize = 5;
const REFRESH: usize = 6;
const GO: usize = 11;
const CLOSE: usize = 12;
const ADDRESS: usize = 13;
const STATUS: usize = 14;
const CONTENT: usize = 15;
#[derive(Copy, Clone)]
struct Shell {
    client: Client,
    manual: bool,
    font: HFONT,
    bg: HBRUSH,
    edit: HBRUSH,
    button: HBRUSH,
    scale: f64,
}
thread_local! {static HOSTS:RefCell<HashMap<HWND,Shell>>=RefCell::default();}
fn host(hwnd: HWND) -> Option<Shell> {
    HOSTS.with(|m| m.borrow().get(&hwnd).copied())
}
fn child(hwnd: HWND, id: usize) -> HWND {
    unsafe { GetDlgItem(hwnd, id as i32) }
}
fn submit(hwnd: HWND) {
    if let Some(h) = host(hwnd) {
        let mut text = [0u16; 8192];
        let n =
            unsafe { GetWindowTextW(child(hwnd, ADDRESS), text.as_mut_ptr(), text.len() as i32) };
        h.client
            .send(10, &String::from_utf16_lossy(&text[..n as usize]));
    }
}
unsafe extern "system" fn edit_proc(hwnd: HWND, msg: u32, wp: WPARAM, lp: LPARAM) -> LRESULT {
    unsafe {
        let prev = GetPropW(hwnd, w!("Pipa.Address.Proc"));
        if msg == WM_CHAR && wp == 13 {
            submit(GetParent(hwnd));
            return 0;
        }
        if msg == WM_NCDESTROY {
            RemovePropW(hwnd, w!("Pipa.Address.Proc"));
        }
        if prev == 0 {
            return DefWindowProcW(hwnd, msg, wp, lp);
        }
        CallWindowProcW(
            std::mem::transmute::<isize, WNDPROC>(prev),
            hwnd,
            msg,
            wp,
            lp,
        )
    }
}
impl Shell {
    fn px(self, n: i32) -> i32 {
        (self.scale * n as f64).round() as i32
    }
    fn command(self, op: i32, width: i32, height: i32) {
        pipa_web(
            self.client.id,
            op,
            Wide::null(),
            width,
            height,
            self.client.notify,
        );
    }
    fn layout(self, hwnd: HWND) {
        unsafe {
            let mut rect = zeroed();
            GetClientRect(hwnd, &mut rect);
            let width = rect.right;
            let height = rect.bottom;
            let place = |id, x, y, w, h| {
                MoveWindow(child(hwnd, id), x, y, w, h, 1);
            };
            let p = |n| self.px(n);
            if self.manual {
                for (i, id) in [BACK, FORWARD, REFRESH].into_iter().enumerate() {
                    place(id, p(10 + i as i32 * 42), p(8), p(38), p(30));
                }
                place(ADDRESS, p(139), p(8), width - p(193), p(30));
                place(GO, width - p(50), p(8), p(40), p(30));
            }
            let y = p(if self.manual { 46 } else { 4 });
            place(STATUS, p(12), y, width - p(110), p(32));
            place(CLOSE, width - p(86), y, p(74), p(32));
            let top = y + p(40);
            place(CONTENT, 0, top, width, (height - top).max(1));
            self.command(2, width, (height - top).max(1));
        }
    }
}
unsafe extern "system" fn proc(hwnd: HWND, msg: u32, wp: WPARAM, lp: LPARAM) -> LRESULT {
    unsafe {
        let Some(h) = host(hwnd) else {
            return DefWindowProcW(hwnd, msg, wp, lp);
        };
        match msg {
            WM_GETMINMAXINFO => {
                (*(lp as *mut MINMAXINFO)).ptMinTrackSize = POINT {
                    x: h.px(540),
                    y: h.px(360),
                };
            }
            WM_SIZE => {
                if wp == SIZE_MINIMIZED as usize {
                    h.command(8, 0, 0)
                } else {
                    h.layout(hwnd);
                    h.command(9, 0, 0)
                }
            }
            WM_MOVE => h.command(11, 0, 0),
            WM_COMMAND => match wp & 0xffff {
                BACK | FORWARD | REFRESH => h.command((wp & 0xffff) as i32, 0, 0),
                GO => submit(hwnd),
                CLOSE => {
                    PostMessageW(hwnd, WM_CLOSE, 0, 0);
                }
                _ => {}
            },
            WM_CTLCOLORSTATIC | WM_CTLCOLOREDIT => {
                let dc = wp as isize;
                SetTextColor(dc, 0xffffff);
                if msg == WM_CTLCOLOREDIT {
                    SetBkColor(dc, 0x343131);
                    return h.edit;
                }
                SetBkColor(dc, 0x1c1a1a);
                return h.bg;
            }
            WM_DRAWITEM => {
                let item = &*(lp as *const DRAWITEMSTRUCT);
                let mut text = [0; 32];
                let n = GetWindowTextW(item.hwndItem, text.as_mut_ptr(), 32);
                FillRect(
                    item.hDC,
                    &item.rcItem,
                    if item.itemState & 1 != 0 {
                        h.edit
                    } else {
                        h.button
                    },
                );
                SetTextColor(item.hDC, 0xffffff);
                SetBkMode(item.hDC, TRANSPARENT as i32);
                let mut r = item.rcItem;
                DrawTextW(
                    item.hDC,
                    text.as_ptr(),
                    n,
                    &mut r,
                    DT_CENTER | DT_SINGLELINE | DT_VCENTER,
                );
                if item.itemState & 16 != 0 {
                    DrawFocusRect(item.hDC, &r);
                }
                return 1;
            }
            WM_ERASEBKGND => {
                let mut r = zeroed();
                GetClientRect(hwnd, &mut r);
                FillRect(wp as isize, &r, h.bg);
                return 1;
            }
            WM_CLOSE => {
                DestroyWindow(hwnd);
            }
            WM_DESTROY => {
                h.command(1, 0, 0);
                h.client.send(9, "");
            }
            WM_NCDESTROY => {
                HOSTS.with(|m| m.borrow_mut().remove(&hwnd));
                for obj in [h.font, h.bg, h.edit, h.button] {
                    DeleteObject(obj);
                }
                return DefWindowProcW(hwnd, msg, wp, lp);
            }
            _ => return DefWindowProcW(hwnd, msg, wp, lp),
        }
        0
    }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_browser_open(id: i32, manual: i32, folder: Wide, notify: Notify) -> HWND {
    unsafe {
        let module = GetModuleHandleW(null());
        let mut cls: WNDCLASSW = zeroed();
        cls.lpszClassName = w!("Pipa.NativeBrowser");
        cls.lpfnWndProc = Some(proc);
        cls.hInstance = module;
        cls.hCursor = LoadCursorW(0, IDC_ARROW);
        if RegisterClassW(&cls) == 0 && GetLastError() != ERROR_CLASS_ALREADY_EXISTS {
            return 0;
        }
        let dc = GetDC(0);
        let scale = GetDeviceCaps(dc, LOGPIXELSX as i32) as f64 / 96.;
        ReleaseDC(0, dc);
        let mut area: RECT = zeroed();
        SystemParametersInfoW(SPI_GETWORKAREA, 0, (&mut area as *mut RECT).cast(), 0);
        let width = ((990. * scale) as i32).min(area.right - area.left);
        let height = ((690. * scale) as i32).min(area.bottom - area.top);
        let hwnd = CreateWindowExW(
            0,
            cls.lpszClassName,
            w!("Pipa  /  Navegador privado"),
            WS_OVERLAPPEDWINDOW | WS_CLIPCHILDREN,
            (area.right + area.left - width) / 2,
            (area.bottom + area.top - height) / 2,
            width,
            height,
            0,
            0,
            module,
            null(),
        );
        if hwnd == 0 {
            return 0;
        }
        let manual = manual != 0;
        let h = Shell {
            client: Client { id, notify },
            manual,
            scale,
            font: CreateFontW(
                -(14. * scale) as i32,
                0,
                0,
                0,
                400,
                0,
                0,
                0,
                1,
                0,
                0,
                5,
                0,
                w!("Segoe UI"),
            ),
            bg: CreateSolidBrush(0x1c1a1a),
            edit: CreateSolidBrush(0x343131),
            button: CreateSolidBrush(0x383333),
        };
        HOSTS.with(|m| m.borrow_mut().insert(hwnd, h));
        let add = |id: usize, kind: PCWSTR, title: PCWSTR, style: u32| {
            let control = CreateWindowExW(
                0,
                kind,
                title,
                WS_CHILD | WS_VISIBLE | style,
                0,
                0,
                1,
                1,
                hwnd,
                id as isize,
                module,
                null(),
            );
            SendMessageW(control, WM_SETFONT, h.font as usize, 0);
            control
        };
        for (id, title) in [
            (CLOSE, w!("Fechar")),
            (BACK, w!("←")),
            (FORWARD, w!("→")),
            (REFRESH, w!("↻")),
            (GO, w!("Ir")),
        ] {
            if manual || id == CLOSE {
                add(id, w!("BUTTON"), title, BS_OWNERDRAW as u32 | WS_TABSTOP);
            }
        }
        if manual {
            let edit = add(
                ADDRESS,
                w!("EDIT"),
                w!(""),
                ES_AUTOHSCROLL as u32 | WS_TABSTOP,
            );
            SendMessageW(edit, EM_SETMARGINS, 3, 0x80008);
            let old = SetWindowLongPtrW(edit, GWLP_WNDPROC, edit_proc as *const () as isize);
            SetPropW(edit, w!("Pipa.Address.Proc"), old);
        }
        add(
            STATUS,
            w!("STATIC"),
            w!("Iniciando navegador privado…"),
            0x00004280,
        );
        let panel = add(
            CONTENT,
            w!("STATIC"),
            w!(""),
            WS_CLIPCHILDREN | if manual { 0 } else { WS_DISABLED },
        );
        if panel == 0
            || h.client
                .start(Handle(panel as *mut _), folder, manual)
                .is_err()
        {
            DestroyWindow(hwnd);
            return 0;
        }
        h.layout(hwnd);
        ShowWindow(hwnd, SW_SHOW);
        hwnd
    }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_browser_window(hwnd: HWND, op: i32, text: PCWSTR) {
    let Some(h) = host(hwnd) else { return };
    unsafe {
        match op {
            0 => {
                DestroyWindow(hwnd);
            }
            1 => {
                h.layout(hwnd);
                if h.manual {
                    SetFocus(child(hwnd, ADDRESS));
                }
            }
            2 => {
                SetWindowTextW(child(hwnd, STATUS), text);
            }
            3 if h.manual => {
                SetWindowTextW(child(hwnd, ADDRESS), text);
            }
            4 => {
                if IsIconic(hwnd) != 0 {
                    ShowWindow(hwnd, SW_RESTORE);
                }
                SetForegroundWindow(hwnd);
            }
            _ => {}
        }
    }
}
