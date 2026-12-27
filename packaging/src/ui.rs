use super::{
    Paths, Result, install,
    system::{apartment, wide},
};
use std::{cell::Cell, mem::zeroed, process::Command, ptr::null, sync::OnceLock};
use windows_sys::{
    Win32::{
        Foundation::*,
        Graphics::Gdi::*,
        System::LibraryLoader::GetModuleHandleW,
        UI::{
            Controls::*,
            Input::KeyboardAndMouse::{EnableWindow, SetFocus},
            WindowsAndMessaging::*,
        },
    },
    core::w,
};

const RUN: i32 = 1;
const CANCEL: i32 = 2;
const CHECK: i32 = 3;
const BAR: i32 = 4;
const TITLE: i32 = 5;
const NOTE: i32 = 6;
const PROGRESS: u32 = WM_APP + 1;
const FINISH: u32 = WM_APP + 2;
static PATHS: OnceLock<Paths> = OnceLock::new();
thread_local! {
 static BUSY:Cell<bool>=const{Cell::new(false)};
 static DONE:Cell<bool>=const{Cell::new(false)};
 static DPI:Cell<i32>=const{Cell::new(96)};
}
fn px(n: i32) -> i32 {
    (n * DPI.get() + 48) / 96
}
fn font(size: i32, weight: i32) -> HFONT {
    unsafe {
        CreateFontW(
            -px(size),
            0,
            0,
            0,
            weight,
            0,
            0,
            0,
            1,
            0,
            0,
            5,
            0,
            w!("Segoe UI"),
        )
    }
}
fn child(hwnd: HWND, id: i32) -> HWND {
    unsafe { GetDlgItem(hwnd, id) }
}
fn text(hwnd: HWND, id: i32, value: &str) {
    unsafe {
        SetWindowTextW(child(hwnd, id), wide(value).as_ptr());
    }
}
fn paint(hwnd: HWND) {
    unsafe {
        let mut ps = zeroed();
        let dc = BeginPaint(hwnd, &mut ps);
        let rect = |x, y, width, height| RECT {
            left: px(x),
            top: px(y),
            right: px(x + width),
            bottom: px(y + height),
        };
        let fill = |area: RECT, color| {
            let brush = CreateSolidBrush(color);
            FillRect(dc, &area, brush);
            DeleteObject(brush);
        };
        fill(rect(0, 0, 680, 430), 0xffffff);
        fill(rect(0, 368, 680, 62), 0xf7f4f4);
        fill(rect(0, 0, 218, 368), 0x1f1416);
        let dots = CreateSolidBrush(0x533a41);
        for y in 0..24 {
            for x in 0..19 {
                let n = if (x * 7 + y * 13) % 5 == 0 { 3 } else { 1 };
                FillRect(dc, &rect(x * 12, y * 12, n, n), dots);
            }
        }
        DeleteObject(dots);
        for (x, y) in [(33, 83), (174, 46), (143, 236)] {
            fill(rect(x - 4, y, 11, 3), 0x60a3ff);
            fill(rect(x, y - 4, 3, 11), 0x60a3ff);
        }
        let icon = LoadImageW(
            GetModuleHandleW(null()),
            32512 as _,
            IMAGE_ICON,
            px(192),
            px(192),
            LR_DEFAULTCOLOR,
        );
        if icon != 0 {
            DrawIconEx(dc, px(13), px(53), icon, px(192), px(192), 0, 0, DI_NORMAL);
            DestroyIcon(icon);
        }
        fill(rect(28, 320, 10, 10), 0x60a3ff);
        let word = font(29, 700);
        let old = SelectObject(dc, word);
        SetBkMode(dc, TRANSPARENT as i32);
        SetTextColor(dc, 0xffffff);
        TextOutW(dc, px(45), px(305), w!("Pipa"), 4);
        SelectObject(dc, old);
        DeleteObject(word);
        EndPaint(hwnd, &ps);
    }
}
fn start(hwnd: HWND) {
    if BUSY.get() {
        return;
    }
    let Some(paths) = PATHS.get() else { return };
    unsafe {
        if DONE.get() {
            match Command::new(paths.app()).current_dir(&paths.root).spawn() {
                Ok(_) => {
                    DestroyWindow(hwnd);
                }
                Err(err) => {
                    MessageBoxW(
                        hwnd,
                        wide(&err.to_string()).as_ptr(),
                        w!("Pipa"),
                        MB_ICONERROR,
                    );
                }
            }
            return;
        }
        let shortcut = SendMessageW(child(hwnd, CHECK), BM_GETCHECK, 0, 0) == 1;
        BUSY.set(true);
        for id in [CHECK, RUN, CANCEL] {
            EnableWindow(child(hwnd, id), 0);
        }
        text(hwnd, RUN, "Instalando…");
        text(
            hwnd,
            NOTE,
            "Preparando os arquivos do aplicativo e o modelo de voz em português…",
        );
        ShowWindow(child(hwnd, BAR), SW_SHOW);
        SendMessageW(child(hwnd, BAR), PBM_SETPOS, 0, 0);
        std::thread::spawn(move || {
            let result = apartment(|| {
                install(paths, shortcut, |n| {
                    PostMessageW(hwnd, PROGRESS, n as usize, 0);
                })
            });
            // SendMessage is synchronous. The error text stays owned by this worker.
            let error = result.err().map(|err| wide(&err.to_string()));
            SendMessageW(
                hwnd,
                FINISH,
                0,
                error.as_ref().map_or(0, |s| s.as_ptr() as isize),
            );
        });
    }
}
unsafe extern "system" fn procedure(hwnd: HWND, msg: u32, wp: WPARAM, lp: LPARAM) -> LRESULT {
    unsafe {
        match msg {
            WM_PAINT => paint(hwnd),
            WM_CTLCOLORSTATIC => {
                SetTextColor(
                    wp as isize,
                    if lp == child(hwnd, 7) {
                        0x665759
                    } else {
                        0x251a1c
                    },
                );
                SetBkColor(wp as isize, 0xffffff);
                return GetStockObject(WHITE_BRUSH);
            }
            WM_COMMAND => match (wp & 65535) as i32 {
                RUN => start(hwnd),
                CANCEL if !BUSY.get() => {
                    DestroyWindow(hwnd);
                }
                _ => {}
            },
            PROGRESS => {
                SendMessageW(child(hwnd, BAR), PBM_SETPOS, wp, 0);
                if wp == 85 {
                    text(hwnd, NOTE, "Criando atalhos e configurando os lembretes…");
                }
            }
            FINISH => {
                BUSY.set(false);
                EnableWindow(child(hwnd, RUN), 1);
                EnableWindow(child(hwnd, CANCEL), 1);
                if lp == 0 {
                    DONE.set(true);
                    text(hwnd, TITLE, "Pipa instalada");
                    text(hwnd, RUN, "Abrir Pipa");
                    text(hwnd, CANCEL, "Fechar");
                    ShowWindow(child(hwnd, CHECK), SW_HIDE);
                    text(
                        hwnd,
                        NOTE,
                        "Clique na raposa para falar. Use o botão direito para abrir o chat ou dois cliques para entrar em tela cheia.\r\n\r\nPara começar, escolha seu provedor de IA nas configurações.",
                    );
                    SendMessageW(child(hwnd, BAR), PBM_SETPOS, 100, 0);
                } else {
                    EnableWindow(child(hwnd, CHECK), 1);
                    ShowWindow(child(hwnd, BAR), SW_HIDE);
                    text(hwnd, RUN, "Repetir");
                    text(
                        hwnd,
                        NOTE,
                        "Instalação incompleta. Confira a mensagem e tente novamente.",
                    );
                    MessageBoxW(hwnd, lp as _, w!("Pipa"), MB_ICONERROR);
                }
                SetFocus(child(hwnd, RUN));
            }
            WM_CLOSE if BUSY.get() => {}
            WM_DESTROY => PostQuitMessage(0),
            _ => return DefWindowProcW(hwnd, msg, wp, lp),
        }
        0
    }
}
pub fn show(paths: Paths) -> Result<()> {
    let dir = format!("Pasta de instalação\r\n{}", paths.root.display());
    PATHS.set(paths).map_err(|_| "Instalação em curso.")?;
    unsafe {
        InitCommonControlsEx(&INITCOMMONCONTROLSEX {
            dwSize: std::mem::size_of::<INITCOMMONCONTROLSEX>() as u32,
            dwICC: ICC_PROGRESS_CLASS,
        });
        let module = GetModuleHandleW(null());
        let mut cls: WNDCLASSW = zeroed();
        cls.hInstance = module;
        cls.hCursor = LoadCursorW(0, IDC_ARROW);
        cls.hIcon = LoadIconW(module, 32512 as _);
        cls.lpfnWndProc = Some(procedure);
        cls.lpszClassName = w!("Pipa.Setup");
        if RegisterClassW(&cls) == 0 {
            return Err(std::io::Error::last_os_error().into());
        }
        let dc = GetDC(0);
        DPI.set(GetDeviceCaps(dc, LOGPIXELSX as i32));
        ReleaseDC(0, dc);
        let mut r = RECT {
            left: 0,
            top: 0,
            right: px(680),
            bottom: px(430),
        };
        let style = WS_CAPTION | WS_SYSMENU | WS_MINIMIZEBOX | WS_CLIPCHILDREN;
        AdjustWindowRect(&mut r, style, 0);
        let width = r.right - r.left;
        let height = r.bottom - r.top;
        let hwnd = CreateWindowExW(
            0,
            cls.lpszClassName,
            w!("Instalação da Pipa"),
            style,
            (GetSystemMetrics(SM_CXSCREEN) - width) / 2,
            (GetSystemMetrics(SM_CYSCREEN) - height) / 2,
            width,
            height,
            0,
            0,
            module,
            null(),
        );
        if hwnd == 0 {
            return Err(std::io::Error::last_os_error().into());
        }
        let normal = font(14, 400);
        let bold = font(24, 700);
        let small = font(12, 400);
        let add = |id, kind, label: &str, flags, x, y, width, height, font| {
            let h = CreateWindowExW(
                0,
                kind,
                wide(label).as_ptr(),
                WS_CHILD | flags,
                px(x),
                px(y),
                px(width),
                px(height),
                hwnd,
                id as isize,
                module,
                null(),
            );
            SendMessageW(h, WM_SETFONT, font as usize, 0);
            h
        };
        add(
            TITLE,
            w!("STATIC"),
            concat!("Pipa ", env!("CARGO_PKG_VERSION")),
            WS_VISIBLE,
            244,
            24,
            414,
            48,
            bold,
        );
        add(
            NOTE,
            w!("STATIC"),
            "Converse por voz ou texto, pesquise na internet e organize seus lembretes.\r\n\r\nA instalação vale só para você e não exige senha de administrador. Suas conversas e preferências serão mantidas.",
            WS_VISIBLE,
            246,
            86,
            403,
            141,
            normal,
        );
        add(
            7,
            w!("STATIC"),
            &dir,
            WS_VISIBLE | 0x4080,
            246,
            233,
            412,
            61,
            small,
        );
        let check = add(
            CHECK,
            w!("BUTTON"),
            "Criar atalho na Área de Trabalho",
            WS_VISIBLE | WS_TABSTOP | BS_AUTOCHECKBOX as u32,
            246,
            294,
            410,
            30,
            normal,
        );
        SendMessageW(check, BM_SETCHECK, 1, 0);
        add(
            BAR,
            PROGRESS_CLASSW,
            "Progresso da instalação",
            0,
            246,
            331,
            406,
            12,
            normal,
        );
        let install = add(
            RUN,
            w!("BUTTON"),
            "Instalar",
            WS_VISIBLE | WS_TABSTOP | BS_DEFPUSHBUTTON as u32,
            430,
            382,
            112,
            34,
            normal,
        );
        add(
            CANCEL,
            w!("BUTTON"),
            "Cancelar",
            WS_VISIBLE | WS_TABSTOP,
            552,
            382,
            106,
            34,
            normal,
        );
        ShowWindow(hwnd, SW_SHOW);
        SetFocus(install);
        let mut msg = zeroed();
        while GetMessageW(&mut msg, 0, 0, 0) > 0 {
            if IsDialogMessageW(hwnd, &msg) == 0 {
                TranslateMessage(&msg);
                DispatchMessageW(&msg);
            }
        }
        for f in [normal, bold, small] {
            DeleteObject(f);
        }
    }
    Ok(())
}
