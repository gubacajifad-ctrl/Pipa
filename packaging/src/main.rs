#![windows_subsystem = "windows"]
mod system;
mod ui;
use std::{
    env, fs,
    io::{self, Read, Write},
    os::windows::{fs::MetadataExt, process::CommandExt},
    path::{Path, PathBuf},
    process::{Command, ExitCode},
    time::{Duration, Instant},
};
use windows_sys::Win32::{
    Foundation::*,
    System::{LibraryLoader::*, Threading::*},
    UI::WindowsAndMessaging::*,
};
use windows_sys::core::w;
type Result<T> = std::result::Result<T, Box<dyn std::error::Error>>;
const REMOVE: &str = "Remover-Pipa.exe";
struct Paths {
    root: PathBuf,
    desktop: PathBuf,
    menu: PathBuf,
    registration: &'static str,
}
impl Paths {
    fn new(test: bool) -> Result<Self> {
        use windows::Win32::UI::Shell::*;
        let base = system::folder(&FOLDERID_LocalAppData)?;
        if test {
            let home = base.join("Pipa.InstallTest");
            check(&home)?;
            Ok(Self {
                root: home.join("Pipa"),
                desktop: home.join("Desktop"),
                menu: home.join("Menu"),
                registration: r"Software\PipaInstallerCheck",
            })
        } else {
            Ok(Self {
                root: base.join("Programs/Pipa"),
                desktop: system::folder(&FOLDERID_Desktop)?,
                menu: system::folder(&FOLDERID_Programs)?,
                registration: r"Software\Microsoft\Windows\CurrentVersion\Uninstall\Pipa.Desktop",
            })
        }
    }
    fn app(&self) -> PathBuf {
        self.root.join("Pipa.exe")
    }
    fn verify(&self) -> Result<()> {
        available()?;
        check(&self.root)?;
        check(&self.root.join("voz"))?;
        check(&self.root.join("Dados"))
    }
}
fn check(path: &Path) -> Result<()> {
    match path.symlink_metadata() {
        Ok(m) if m.file_attributes() & 0x400 != 0 => {
            Err(format!("O destino é um link. Confira {}", path.display()).into())
        }
        Err(e) if e.kind() != io::ErrorKind::NotFound => Err(e.into()),
        _ => Ok(()),
    }
}
fn available() -> Result<()> {
    unsafe {
        let h = OpenMutexW(0x100000, 0, w!("Local\\PipaDesktop_v2"));
        if h != 0 {
            CloseHandle(h);
            return Err("Feche a Pipa pelo X do chat pequeno e tente novamente.".into());
        }
        if GetLastError() != ERROR_FILE_NOT_FOUND {
            return Err(io::Error::last_os_error().into());
        }
    }
    Ok(())
}
fn resource(id: usize) -> Result<&'static [u8]> {
    unsafe {
        let h = GetModuleHandleW(std::ptr::null());
        let info = FindResourceW(h, id as _, 10 as *const u16);
        if info == 0 {
            return Err("Instalador incompleto.".into());
        }
        let n = SizeofResource(h, info);
        let data = LockResource(LoadResource(h, info));
        if data.is_null() || n == 0 {
            return Err("Recurso indisponível.".into());
        }
        Ok(std::slice::from_raw_parts(data.cast(), n as usize))
    }
}
fn safe_name(name: &str) -> Result<&str> {
    let file = name.strip_prefix("voz/").unwrap_or(name);
    if file.is_empty()
        || file.contains(['/', ':', '\\'])
        || file.contains("..")
        || file.ends_with([' ', '.'])
        || name.eq_ignore_ascii_case("Dados")
    {
        return Err("Nome de arquivo inválido no pacote.".into());
    }
    Ok(name)
}
fn remove_file(path: &Path) -> io::Result<()> {
    match fs::remove_file(path) {
        Err(e) if e.kind() == io::ErrorKind::NotFound => Ok(()),
        other => other,
    }
}
fn unpack(stage: &Path, mut progress: impl FnMut(i32)) -> Result<Vec<String>> {
    let mut zip = zip::ZipArchive::new(fs::File::open(env::current_exe()?)?)?;
    let mut names = Vec::new();
    let total = (0..zip.len())
        .map(|i| zip.by_index(i).map(|e| e.size()))
        .sum::<zip::result::ZipResult<u64>>()?;
    let mut copied = 0;
    let mut last = 0;
    let mut block = vec![0u8; 65536];
    for i in 0..zip.len() {
        let mut entry = zip.by_index(i)?;
        let name = safe_name(entry.name())?.to_owned();
        let mut out = fs::File::create_new(stage.join(&name))?;
        loop {
            let n = entry.read(&mut block)?;
            if n == 0 {
                break;
            }
            out.write_all(&block[..n])?;
            copied += n as u64;
            let value = (copied * 70 / total.max(1)) as i32;
            if value != last {
                progress(value);
                last = value;
            }
        }
        if out.metadata()?.len() != entry.size() {
            return Err("Arquivo incompleto.".into());
        }
        names.push(name);
    }
    fs::File::create_new(stage.join(REMOVE))?.write_all(resource(101)?)?;
    names.push(REMOVE.to_string());
    Ok(names)
}
fn install(paths: &Paths, shortcut: bool, mut progress: impl FnMut(i32)) -> Result<()> {
    paths.verify()?;
    let root = &paths.root;
    fs::create_dir_all(root)?;
    let stage = root.join(format!(".setup-{}", windows::core::GUID::new()?.to_u128()));
    fs::create_dir(&stage)?;
    let mut undo: Vec<(PathBuf, Option<PathBuf>)> = Vec::new();
    let operation = (|| -> Result<()> {
        fs::create_dir(stage.join("voz"))?;
        let names = unpack(&stage, &mut progress)?;
        paths.verify()?;
        fs::create_dir_all(root.join("voz"))?;
        fs::create_dir_all(root.join("Dados"))?;
        for name in names {
            let target = root.join(&name);
            check(&target)?;
            let backup = if target.try_exists()? {
                if !target.is_file() {
                    return Err("Há uma pasta no caminho de um arquivo.".into());
                }
                let old = stage.join(format!("old-{}", undo.len()));
                fs::rename(&target, &old)?;
                Some(old)
            } else {
                None
            };
            undo.push((target.clone(), backup));
            fs::rename(stage.join(name), target)?;
        }
        progress(85);
        for dir in [&paths.menu, &paths.desktop]
            .into_iter()
            .take(if shortcut { 2 } else { 1 })
        {
            check(dir)?;
            fs::create_dir_all(dir)?;
            let path = dir.join("Pipa.lnk");
            check(&path)?;
            if !system::owned_link(&path, paths)? {
                continue;
            }
            let backup = if path.try_exists()? {
                let old = stage.join(format!("old-{}", undo.len()));
                fs::copy(&path, &old)?;
                Some(old)
            } else {
                None
            };
            undo.push((path.clone(), backup));
            system::link(&path, paths)?;
        }
        system::register(paths)?;
        progress(95);
        Ok(())
    })();
    let mut cleanup = true;
    if operation.is_err() {
        for (target, backup) in undo.into_iter().rev() {
            if remove_file(&target).is_err() {
                cleanup = false;
                continue;
            }
            if let Some(path) = backup {
                if fs::rename(path, target).is_err() {
                    cleanup = false
                }
            }
        }
    }
    if cleanup {
        let _ = fs::remove_dir_all(stage);
    }
    operation?;
    let mut child = Command::new(paths.app())
        .current_dir(root)
        .arg("--agenda-init")
        .creation_flags(0x08000000)
        .spawn()?;
    let start = Instant::now();
    while start.elapsed() < Duration::from_secs(30) {
        if let Some(status) = child.try_wait()? {
            if status.success() {
                progress(100);
                return Ok(());
            }
            break;
        }
        std::thread::sleep(Duration::from_millis(80));
    }
    Err("Os arquivos foram instalados, mas o Windows não confirmou os lembretes. Feche a Pipa e tente novamente.".into())
}
fn uninstall(paths: &Paths) -> Result<()> {
    paths.verify()?;
    system::unregister_agenda(paths)?;
    for name in std::str::from_utf8(resource(102)?)?.lines() {
        let path = paths.root.join(safe_name(name)?);
        check(&path)?;
        remove_file(&path)?;
    }
    for folder in [&paths.menu, &paths.desktop] {
        let path = folder.join("Pipa.lnk");
        if system::owned_link(&path, paths)? {
            remove_file(&path)?
        }
    }
    system::delete_key(paths.registration)?;
    let _ = fs::remove_dir(paths.root.join("voz"));
    let temp = env::temp_dir().join(format!(
        "Pipa-{}.tmp",
        windows::core::GUID::new()?.to_u128()
    ));
    fs::rename(env::current_exe()?, &temp)?;
    let _ = remove_file(&temp);
    Ok(())
}
fn run(test: bool) -> Result<()> {
    let paths = Paths::new(test)?;
    let exe = env::current_exe()?;
    if resource(102).is_ok() {
        if !exe
            .to_string_lossy()
            .eq_ignore_ascii_case(&paths.root.join(REMOVE).to_string_lossy())
        {
            return Err("Abra o desinstalador na pasta da Pipa.".into());
        }
        if test
            || unsafe {
                MessageBoxW(
                    0,
                    w!(
                        "Remover a Pipa deste computador? As conversas e preferências ficarão salvas."
                    ),
                    w!("Pipa"),
                    MB_YESNO,
                ) == IDYES
            }
        {
            uninstall(&paths)?
        }
        Ok(())
    } else if test {
        install(&paths, true, |_| {})
    } else {
        ui::show(paths)
    }
}
fn main() -> ExitCode {
    let test = env::args_os()
        .skip(1)
        .eq([std::ffi::OsString::from("--self-test")]);
    unsafe {
        let lock = CreateMutexW(
            std::ptr::null(),
            1,
            if test {
                w!("Local\\Pipa.Setup.Test")
            } else {
                w!("Local\\Pipa.Setup")
            },
        );
        if lock == 0 || GetLastError() == ERROR_ALREADY_EXISTS {
            return ExitCode::from(2);
        }
        let result = system::apartment(|| run(test));
        CloseHandle(lock);
        if let Err(e) = result {
            eprintln!("{e}");
            if !test {
                MessageBoxW(
                    0,
                    system::wide(&e.to_string()).as_ptr(),
                    w!("Pipa"),
                    MB_ICONERROR,
                );
            }
            return ExitCode::FAILURE;
        }
    }
    ExitCode::SUCCESS
}
#[test]
fn archive_paths() {
    for bad in [
        "Dados/config",
        "../arquivo",
        "voz/../Pipa.exe",
        "C:/windows",
        "a:b",
        "voz\\..\\x",
        "voz/",
    ] {
        assert!(safe_name(bad).is_err())
    }
    assert!(safe_name("voz/whisper-cli.exe").is_ok());
}
