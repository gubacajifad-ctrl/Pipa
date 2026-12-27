use super::{Paths, REMOVE, Result};
use std::{
    path::{Path, PathBuf},
    ptr::{null, null_mut},
};
use windows::{
    Win32::{
        Foundation::{ERROR_FILE_NOT_FOUND, HLOCAL, LocalFree},
        Security::{
            Authorization::ConvertSidToStringSidW, GetTokenInformation, TOKEN_USER, TokenUser,
        },
        System::{
            Com::*,
            TaskScheduler::*,
            Threading::{GetCurrentProcess, OpenProcessToken},
        },
        UI::Shell::*,
    },
    core::{BSTR, GUID, HRESULT, HSTRING, Interface, PWSTR, VARIANT},
};
use windows_sys::Win32::System::Registry::*;

pub fn wide(text: &str) -> Vec<u16> {
    text.encode_utf16().chain([0]).collect()
}
pub fn apartment(f: impl FnOnce() -> Result<()>) -> Result<()> {
    unsafe {
        CoInitializeEx(None, COINIT_APARTMENTTHREADED).ok()?;
    }
    let result = f();
    unsafe {
        CoUninitialize();
    }
    result
}
pub fn folder(id: &GUID) -> Result<PathBuf> {
    unsafe {
        let ptr = SHGetKnownFolderPath(id, KF_FLAG_DEFAULT, None)?;
        let text = ptr.to_string();
        CoTaskMemFree(Some(ptr.0.cast()));
        Ok(text?.into())
    }
}
fn shortcut() -> Result<IShellLinkW> {
    Ok(unsafe { CoCreateInstance(&ShellLink, None, CLSCTX_INPROC_SERVER)? })
}
pub fn owned_link(path: &Path, paths: &Paths) -> Result<bool> {
    if !path.try_exists()? {
        return Ok(true);
    }
    let shell = shortcut()?;
    let persist: IPersistFile = shell.cast()?;
    let mut buf = vec![0; 32768];
    unsafe {
        if persist
            .Load(&HSTRING::from(path.as_os_str()), STGM_READ)
            .is_err()
        {
            return Ok(false);
        }
        shell.GetPath(&mut buf, null_mut(), SLGP_RAWPATH.0 as u32)?;
    }
    let end = buf.iter().position(|&c| c == 0).unwrap_or(buf.len());
    Ok(String::from_utf16(&buf[..end])?.eq_ignore_ascii_case(&paths.app().to_string_lossy()))
}
pub fn link(path: &Path, paths: &Paths) -> Result<()> {
    let shell = shortcut()?;
    unsafe {
        shell.SetPath(&HSTRING::from(paths.app().as_os_str()))?;
        shell.SetWorkingDirectory(&HSTRING::from(paths.root.as_os_str()))?;
        shell.SetIconLocation(&HSTRING::from(paths.root.join("Pipa.ico").as_os_str()), 0)?;
        shell
            .cast::<IPersistFile>()?
            .Save(&HSTRING::from(path.as_os_str()), true)?;
    }
    Ok(())
}
fn check(code: u32) -> Result<()> {
    if code == 0 {
        Ok(())
    } else {
        Err(std::io::Error::from_raw_os_error(code as i32).into())
    }
}
pub fn delete_key(path: &str) -> Result<()> {
    let status = unsafe { RegDeleteTreeW(HKEY_CURRENT_USER, wide(path).as_ptr()) };
    if status == 2 {
        return Ok(());
    }
    check(status)
}
pub fn register(paths: &Paths) -> Result<()> {
    let mut handle = 0;
    unsafe {
        check(RegCreateKeyExW(
            HKEY_CURRENT_USER,
            wide(paths.registration).as_ptr(),
            0,
            null(),
            0,
            KEY_SET_VALUE,
            null(),
            &mut handle,
            null_mut(),
        ))?;
        let values = [
            ("DisplayName", "Pipa".into()),
            ("DisplayVersion", env!("CARGO_PKG_VERSION").into()),
            ("InstallLocation", paths.root.display().to_string()),
            ("DisplayIcon", paths.app().display().to_string()),
            (
                "UninstallString",
                format!("\"{}\"", paths.root.join(REMOVE).display()),
            ),
        ];
        let result = values.iter().try_for_each(|(k, v)| {
            let data = wide(v);
            check(RegSetValueExW(
                handle,
                wide(k).as_ptr(),
                0,
                REG_SZ,
                data.as_ptr().cast(),
                (data.len() * 2) as u32,
            ))
        });
        RegCloseKey(handle);
        result
    }
}
fn sid() -> Result<String> {
    unsafe {
        let mut space = [0usize; 128];
        let mut n = 0;
        let mut token = windows::Win32::Foundation::HANDLE::default();
        OpenProcessToken(
            GetCurrentProcess(),
            windows::Win32::Security::TOKEN_QUERY,
            &mut token,
        )?;
        let read = GetTokenInformation(
            token,
            TokenUser,
            Some(space.as_mut_ptr().cast()),
            std::mem::size_of_val(&space) as u32,
            &mut n,
        );
        windows::Win32::Foundation::CloseHandle(token)?;
        read?;
        let user = &*space.as_ptr().cast::<TOKEN_USER>();
        let mut out = PWSTR::null();
        ConvertSidToStringSidW(user.User.Sid, &mut out)?;
        let text = out.to_string();
        LocalFree(HLOCAL(out.0.cast()));
        Ok(text?)
    }
}
pub fn unregister_agenda(paths: &Paths) -> Result<()> {
    let key = r"Software\Classes\pipa-agenda";
    let mut buf = vec![0u16; 32768];
    let mut n = (buf.len() * 2) as u32;
    unsafe {
        let code = RegGetValueW(
            HKEY_CURRENT_USER,
            wide(&format!(r"{key}\shell\open\command")).as_ptr(),
            null(),
            RRF_RT_REG_SZ,
            null_mut(),
            buf.as_mut_ptr().cast(),
            &mut n,
        );
        if code == 2 {
            return Ok(());
        }
        check(code)?;
        let command = String::from_utf16(&buf[..(n as usize / 2).saturating_sub(1)])?;
        if !command.eq_ignore_ascii_case(&format!(
            "\"{}\" --agenda-action \"%1\"",
            paths.app().display()
        )) {
            return Ok(());
        }
        let scheduler: ITaskService = CoCreateInstance(&TaskScheduler, None, CLSCTX_INPROC_SERVER)?;
        let empty = VARIANT::default();
        scheduler.Connect(&empty, &empty, &empty, &empty)?;
        let folder = scheduler.GetFolder(&BSTR::from("\\"))?;
        let task = BSTR::from(format!("Pipa - Agenda - {}", sid()?).as_str());
        if let Err(e) = folder.DeleteTask(&task, 0) {
            if e.code() != HRESULT::from_win32(ERROR_FILE_NOT_FOUND.0) {
                return Err(e.into());
            }
        }
    }
    delete_key(key)?;
    delete_key(r"Software\Classes\AppUserModelId\Pipa.Desktop.Agenda")
}
