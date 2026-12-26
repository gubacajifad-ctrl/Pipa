#![windows_subsystem = "windows"]

use std::{env, process::ExitCode};
use windows::{
    Win32::{
        Foundation::{CloseHandle, ERROR_ALREADY_EXISTS, GetLastError, HANDLE},
        System::{
            ClrHosting::{
                CLRCreateInstance, CLRRuntimeHost, CLSID_CLRMetaHost, ICLRMetaHost,
                ICLRRuntimeHost, ICLRRuntimeInfo,
            },
            Com::{COINIT_APARTMENTTHREADED, CoInitializeEx, CoUninitialize},
            Threading::{CreateMutexW, EVENT_MODIFY_STATE, OpenEventW, ReleaseMutex, SetEvent},
        },
        UI::WindowsAndMessaging::{MB_ICONERROR, MB_OK, MessageBoxW},
    },
    core::{HSTRING, Result, w},
};

enum Launch {
    Chat,
    Agenda,
    Check,
    Register,
    Deliver,
    Action(String),
    Plugin,
}

impl Launch {
    fn parse() -> Self {
        let mut args = env::args_os().skip(1);
        let first = args.next();
        let second = args.next();
        if args.next().is_some() {
            return Self::Chat;
        }
        match (first.as_deref().and_then(|s| s.to_str()), second.as_deref()) {
            (Some("--plugin-worker"), None) => Self::Plugin,
            (Some("--agenda-init"), None) => Self::Register,
            (Some("--agenda-deliver"), None) => Self::Deliver,
            (Some("--open-agenda"), None) => Self::Agenda,
            (Some("--check-ui"), None) => Self::Check,
            (Some("--agenda-action"), Some(value)) if value == "pipa-agenda:open" => Self::Agenda,
            (Some("--agenda-action"), Some(value)) => {
                Self::Action(value.to_string_lossy().into_owned())
            }
            _ => Self::Chat,
        }
    }

    fn method(&self) -> (&'static str, &str) {
        match self {
            Self::Plugin => ("Plugin", ""),
            Self::Register => ("Register", ""),
            Self::Deliver => ("Deliver", ""),
            Self::Action(uri) => ("Action", uri),
            Self::Check => ("Window", "check"),
            Self::Agenda => ("Window", "agenda"),
            Self::Chat => ("Window", ""),
        }
    }
}

struct Instance(HANDLE);
impl Drop for Instance {
    fn drop(&mut self) {
        // Only the creating thread owns this handle.
        unsafe {
            let _ = ReleaseMutex(self.0);
            let _ = CloseHandle(self.0);
        }
    }
}

fn run(mode: &Launch) -> Result<u32> {
    // Agenda delivery and plugin workers are independent of the UI mutex.
    let _guard = if matches!(mode, Launch::Plugin | Launch::Action(_) | Launch::Deliver) {
        None
    } else {
        unsafe {
            let mutex = CreateMutexW(None, true, w!("Local\\PipaDesktop_v2"))?;
            if GetLastError() == ERROR_ALREADY_EXISTS {
                CloseHandle(mutex)?;
                match mode {
                    Launch::Agenda => {
                        let event =
                            OpenEventW(EVENT_MODIFY_STATE, false, w!("Local\\PipaDesktop_v2Open"))?;
                        let sent = SetEvent(event);
                        CloseHandle(event)?;
                        sent?;
                    }
                    Launch::Chat => {
                        MessageBoxW(
                            None,
                            w!(
                                "A Pipa já está aberta. Clique duas vezes na raposa para abrir a tela cheia."
                            ),
                            w!("Pipa"),
                            MB_OK,
                        );
                    }
                    _ => return Ok(1),
                }
                return Ok(0);
            }
            Some(Instance(mutex))
        }
    };
    let dll = env::current_exe()?.with_file_name("Pipa.UI.dll");
    let (method, value) = mode.method();
    // WPF needs the calling thread to be an STA. No second process or polling loop.
    unsafe {
        let meta: ICLRMetaHost = CLRCreateInstance(&CLSID_CLRMetaHost)?;
        let runtime: ICLRRuntimeInfo = meta.GetRuntime(w!("v4.0.30319"))?;
        let host: ICLRRuntimeHost = runtime.GetInterface(&CLRRuntimeHost)?;
        host.Start()?;
        host.ExecuteInDefaultAppDomain(
            &HSTRING::from(dll.as_os_str()),
            w!("PipaBridge"),
            &HSTRING::from(method),
            &HSTRING::from(value),
        )
    }
}
fn main() -> ExitCode {
    let mode = Launch::parse();
    let result = unsafe { CoInitializeEx(None, COINIT_APARTMENTTHREADED) }
        .ok()
        .and_then(|_| {
            let result = run(&mode);
            unsafe { CoUninitialize() };
            result
        });
    match result {
        Ok(code) => ExitCode::from(code as u8),
        Err(e) => {
            if matches!(mode, Launch::Chat | Launch::Agenda) {
                let msg = HSTRING::from(format!("Falha ao abrir a interface da Pipa.\n{e}"));
                unsafe {
                    MessageBoxW(None, &msg, w!("Pipa"), MB_OK | MB_ICONERROR);
                }
            } else {
                eprintln!("{e}");
            }
            ExitCode::FAILURE
        }
    }
}
