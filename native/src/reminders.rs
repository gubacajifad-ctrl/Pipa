use windows::{
    Data::Xml::Dom::XmlDocument,
    UI::Notifications::{ToastNotification, ToastNotificationManager},
    Win32::{
        Foundation::{ERROR_FILE_NOT_FOUND, RPC_E_CHANGED_MODE, VARIANT_FALSE, VARIANT_TRUE},
        System::{
            Com::{CLSCTX_INPROC_SERVER, CoCreateInstance},
            Registry::*,
            TaskScheduler::*,
            WinRT::{RO_INIT_MULTITHREADED, RO_INIT_SINGLETHREADED, RoInitialize, RoUninitialize},
        },
    },
    core::{BSTR, HRESULT, HSTRING, Interface, PCWSTR, Result, VARIANT},
};

// Reuse the apartment selected by the caller. WPF uses STA and workers may use MTA.
fn in_apartment(work: impl FnOnce() -> Result<()>) -> i32 {
    unsafe {
        let init = RoInitialize(RO_INIT_MULTITHREADED);
        let init = match init {
            Err(e) if e.code() == RPC_E_CHANGED_MODE => RoInitialize(RO_INIT_SINGLETHREADED),
            other => other,
        };
        if let Err(e) = init {
            return e.code().0;
        }
        let result = work();
        RoUninitialize();
        result.map_or_else(|e| e.code().0, |_| 0)
    }
}
fn register_value(key: &str, name: &str, value: &str) -> Result<()> {
    let mut handle = HKEY::default();
    let data: Vec<u8> = value
        .encode_utf16()
        .chain([0])
        .flat_map(u16::to_le_bytes)
        .collect();
    unsafe {
        RegCreateKeyExW(
            HKEY_CURRENT_USER,
            &HSTRING::from(key),
            0,
            None,
            REG_OPTION_NON_VOLATILE,
            KEY_SET_VALUE,
            None,
            &mut handle,
            None,
        )
        .ok()?;
        let result = RegSetValueExW(handle, &HSTRING::from(name), 0, REG_SZ, Some(&data)).ok();
        RegCloseKey(handle).ok()?;
        result
    }
}
fn identity(test: bool) -> HSTRING {
    HSTRING::from(if test {
        "Pipa.Desktop.AgendaTest"
    } else {
        "Pipa.Desktop.Agenda"
    })
}
#[unsafe(no_mangle)]
pub(crate) extern "C" fn pipa_register(test: i32) -> i32 {
    in_apartment(|| {
        let test = test != 0;
        let id = identity(test);
        let app = format!(r"Software\Classes\AppUserModelId\{id}");
        let protocol = if test {
            r"Software\Classes\pipa-agendatest"
        } else {
            r"Software\Classes\pipa-agenda"
        };
        let exe = std::env::current_exe()?;
        register_value(
            &app,
            "DisplayName",
            if test { "Pipa Teste" } else { "Pipa" },
        )?;
        register_value(
            &app,
            "CustomActivator",
            if test {
                "{462A17D3-6445-4781-9D68-F26751FA2307}"
            } else {
                "{98906F38-C460-41A6-88A8-7E53C1F2B9E1}"
            },
        )?;
        register_value(protocol, "", "URL:Pipa Agenda")?;
        register_value(protocol, "URL Protocol", "")?;
        register_value(
            &format!(r"{protocol}\shell\open\command"),
            "",
            &format!("\"{}\" --agenda-action \"%1\"", exe.display()),
        )?;
        ToastNotificationManager::CreateToastNotifierWithId(&id)?;
        Ok(())
    })
}
/// Safety: both arguments are null-terminated strings borrowed for this call.
#[unsafe(no_mangle)]
pub(crate) unsafe extern "C" fn pipa_toast(test: i32, xml: PCWSTR, tag: PCWSTR) -> i32 {
    in_apartment(|| unsafe {
        let doc = XmlDocument::new()?;
        doc.LoadXml(&xml.to_hstring()?)?;
        let toast = ToastNotification::CreateToastNotification(&doc)?;
        toast.SetTag(&tag.to_hstring()?)?;
        ToastNotificationManager::CreateToastNotifierWithId(&identity(test != 0))?.Show(&toast)
    })
}
/// Safety: name is a valid UTF-16 string. Dates are both null or null-terminated.
#[unsafe(no_mangle)]
pub(crate) unsafe extern "C" fn pipa_schedule(name: PCWSTR, start: PCWSTR, end: PCWSTR) -> i32 {
    in_apartment(|| unsafe {
        let scheduler: ITaskService = CoCreateInstance(&TaskScheduler, None, CLSCTX_INPROC_SERVER)?;
        let empty = VARIANT::default();
        scheduler.Connect(&empty, &empty, &empty, &empty)?;
        let root = scheduler.GetFolder(&BSTR::from("\\"))?;
        let name = BSTR::from_wide(name.as_wide())?;
        if start.is_null() {
            return match root.DeleteTask(&name, 0) {
                Err(e) if e.code() == HRESULT::from_win32(ERROR_FILE_NOT_FOUND.0) => Ok(()),
                other => other,
            };
        }
        let task = scheduler.NewTask(0)?;
        task.RegistrationInfo()?.SetDescription(&BSTR::from(
            "Pipa · Próximo lembrete. Sem repetição periódica.",
        ))?;
        let cfg = task.Settings()?;
        cfg.SetDisallowStartIfOnBatteries(VARIANT_FALSE)?;
        cfg.SetStopIfGoingOnBatteries(VARIANT_FALSE)?;
        cfg.SetStartWhenAvailable(VARIANT_TRUE)?;
        cfg.SetExecutionTimeLimit(&BSTR::from("PT3M"))?;
        cfg.SetMultipleInstances(TASK_INSTANCES_QUEUE)?;
        cfg.SetRestartInterval(&BSTR::from("PT1M"))?;
        cfg.SetRestartCount(2)?;
        let trigger = task.Triggers()?.Create(TASK_TRIGGER_TIME)?;
        trigger.SetStartBoundary(&BSTR::from_wide(start.as_wide())?)?;
        trigger.SetEndBoundary(&BSTR::from_wide(end.as_wide())?)?;
        let action: IExecAction = task.Actions()?.Create(TASK_ACTION_EXEC)?.cast()?;
        let exe = std::env::current_exe()?;
        action.SetPath(&BSTR::from(exe.to_string_lossy().as_ref()))?;
        action.SetWorkingDirectory(&BSTR::from(
            exe.with_file_name("").to_string_lossy().as_ref(),
        ))?;
        action.SetArguments(&BSTR::from("--agenda-deliver"))?;
        root.RegisterTaskDefinition(
            &name,
            &task,
            TASK_CREATE_OR_UPDATE.0,
            &empty,
            &empty,
            TASK_LOGON_INTERACTIVE_TOKEN,
            &empty,
        )?;
        Ok(())
    })
}
