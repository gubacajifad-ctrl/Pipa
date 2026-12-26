use std::{mem::zeroed, ptr::null};
use windows_sys::{
    Win32::{
        Foundation::*,
        Graphics::Gdi::*,
        System::LibraryLoader::GetModuleHandleW,
        UI::{
            Controls::{EM_GETLINECOUNT, ShowScrollBar},
            WindowsAndMessaging::*,
        },
    },
    core::w,
};

const LABEL: i32 = 1;
unsafe extern "system" fn procedure(hwnd: HWND, msg: u32, wp: WPARAM, lp: LPARAM) -> LRESULT {
    unsafe {
        match msg {
            WM_MOUSEACTIVATE => return MA_NOACTIVATE as isize,
            WM_CTLCOLORSTATIC | WM_CTLCOLOREDIT => {
                SetTextColor(wp as isize, 0);
                SetBkColor(wp as isize, 0xffffff);
                return GetStockObject(WHITE_BRUSH);
            }
            WM_PAINT => {
                let mut paint = zeroed();
                let dc = BeginPaint(hwnd, &mut paint);
                let region = CreateRectRgn(0, 0, 0, 0);
                GetWindowRgn(hwnd, region);
                FillRgn(dc, region, GetStockObject(WHITE_BRUSH));
                let edge = CreateSolidBrush(0xdcd4d6);
                FrameRgn(dc, region, edge, 1, 1);
                DeleteObject(edge);
                DeleteObject(region);
                EndPaint(hwnd, &paint);
                return 0;
            }
            WM_DESTROY => {
                let font = GetWindowLongPtrW(hwnd, GWLP_USERDATA);
                if font != 0 {
                    DeleteObject(font);
                }
            }
            _ => {}
        }
        DefWindowProcW(hwnd, msg, wp, lp)
    }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_speech_create() -> HWND {
    unsafe {
        let module = GetModuleHandleW(null());
        let mut cls: WNDCLASSW = zeroed();
        cls.lpszClassName = w!("Pipa.Speech");
        cls.hInstance = module;
        cls.lpfnWndProc = Some(procedure);
        cls.hCursor = LoadCursorW(0, IDC_ARROW);
        if RegisterClassW(&cls) == 0 && GetLastError() != ERROR_CLASS_ALREADY_EXISTS {
            return 0;
        }
        let hwnd = CreateWindowExW(
            WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TOPMOST,
            cls.lpszClassName,
            w!("Pipa • Mensagem"),
            WS_POPUP | WS_CLIPCHILDREN,
            0,
            0,
            1,
            1,
            0,
            0,
            module,
            null(),
        );
        if hwnd == 0 {
            return 0;
        }
        let label = CreateWindowExW(
            0,
            w!("EDIT"),
            null(),
            WS_CHILD
                | WS_VISIBLE
                | WS_VSCROLL
                | (ES_MULTILINE | ES_READONLY | ES_AUTOVSCROLL) as u32,
            0,
            0,
            1,
            1,
            hwnd,
            LABEL as isize,
            module,
            null(),
        );
        if label == 0 {
            DestroyWindow(hwnd);
            return 0;
        }
        hwnd
    }
}
// The caller owns the UTF-16 text for this synchronous call. Null repositions a visible bubble.
#[unsafe(no_mangle)]
unsafe extern "C" fn pipa_speech(
    hwnd: HWND,
    text: *const u16,
    font: i32,
    scale: f64,
    x: i32,
    y: i32,
    right: i32,
    bottom: i32,
    top: i32,
    flip: i32,
) {
    if hwnd == 0 || !(0.5..=8.).contains(&scale) {
        return;
    }
    let px = |v: i32| (v as f64 * scale).round() as i32;
    unsafe {
        let label = GetDlgItem(hwnd, LABEL);
        if !text.is_null() {
            let handle = CreateFontW(
                -px(font.clamp(8, 60)),
                0,
                0,
                0,
                500,
                0,
                0,
                0,
                1,
                0,
                0,
                5,
                0,
                w!("Segoe UI"),
            );
            if handle == 0 {
                return;
            }
            SendMessageW(label, WM_SETFONT, handle as usize, 0);
            let old = SetWindowLongPtrW(hwnd, GWLP_USERDATA, handle);
            if old != 0 {
                DeleteObject(old);
            }
            SetWindowTextW(label, text);
        }
        let edge = if flip == 0 { x } else { x + px(108) };
        let margin = px(15);
        let tail = px(11);
        let max_width = px(300)
            .min(if flip == 0 { edge } else { right - edge })
            .max(px(64));
        let dc = GetDC(label);
        let old = SelectObject(dc, GetWindowLongPtrW(hwnd, GWLP_USERDATA));
        let mut buf = vec![0u16; GetWindowTextLengthW(label) as usize + 1];
        let n = GetWindowTextW(label, buf.as_mut_ptr(), buf.len() as i32);
        let mut rect = RECT {
            left: 0,
            top: 0,
            right: max_width - margin * 2,
            bottom: 0,
        };
        DrawTextW(
            dc,
            buf.as_ptr(),
            n,
            &mut rect,
            DT_WORDBREAK | DT_NOPREFIX | DT_CALCRECT | DT_EDITCONTROL,
        );
        let mut metrics = zeroed();
        GetTextMetricsW(dc, &mut metrics);
        SelectObject(dc, old);
        ReleaseDC(label, dc);
        let line = metrics.tmHeight.max(1);
        let width = (rect.right + 2 * margin + px(5)).clamp(px(64), max_width);
        let offset = if flip == 0 { 0 } else { tail };
        let left = if flip == 0 { edge - width } else { edge - tail };
        let cap = (px(108) / line).max(1);
        let edit_width = width - 2 * margin;
        ShowScrollBar(label, SB_VERT, 0);
        MoveWindow(label, offset + margin, px(12), edit_width, line * cap, 0);
        let lines = SendMessageW(label, EM_GETLINECOUNT, 0, 0).max(1) as i32;
        let height = lines.min(cap) * line + px(24);
        let center = y + px(39);
        let upper = (center - height / 2).min(bottom - height).max(top);
        let mid = (center - upper).clamp(px(9), height - px(9));
        let join = if flip == 0 { width - 1 } else { tail + 1 };
        let points = [
            POINT {
                x: join,
                y: mid - px(8),
            },
            POINT {
                x: edge - left,
                y: mid,
            },
            POINT {
                x: join,
                y: mid + px(8),
            },
        ];
        let region = CreateRoundRectRgn(offset, 0, offset + width + 1, height + 1, px(32), px(32));
        let arrow = CreatePolygonRgn(points.as_ptr(), 3, WINDING);
        CombineRgn(region, region, arrow, RGN_OR);
        DeleteObject(arrow);
        if SetWindowRgn(hwnd, region, 0) == 0 {
            DeleteObject(region);
        }
        MoveWindow(
            label,
            offset + margin,
            px(12),
            edit_width,
            height - px(24),
            1,
        );
        ShowScrollBar(label, SB_VERT, i32::from(lines > cap));
        SetWindowPos(
            hwnd,
            HWND_TOPMOST,
            left,
            upper,
            width + tail,
            height,
            SWP_NOACTIVATE | SWP_SHOWWINDOW,
        );
        InvalidateRect(hwnd, null(), 1);
        InvalidateRect(label, null(), 1);
    }
}
