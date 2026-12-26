use std::{cell::RefCell, collections::HashMap, rc::Rc};
use webview2_com::{Microsoft::Web::WebView2::Win32::*, *};
use windows::{
    Win32::Foundation::{BOOL, HWND, RECT},
    core::{HSTRING, Interface, PCWSTR, PWSTR, Result, w},
};

type Notify = extern "C" fn(i32, i32, *const u16, i32) -> i32;
struct View {
    controller: ICoreWebView2Controller,
    web: ICoreWebView2,
    env: ICoreWebView2Environment,
}
impl Drop for View {
    fn drop(&mut self) {
        unsafe {
            let _ = self.controller.Close();
        }
    }
}
thread_local! {static VIEWS:RefCell<HashMap<i32,Rc<View>>>=RefCell::default();}
#[derive(Clone, Copy)]
struct Client {
    id: i32,
    notify: Notify,
}
impl Client {
    fn send(self, event: i32, text: &str) -> bool {
        let value = HSTRING::from(text);
        (self.notify)(self.id, event, value.as_ptr(), value.len() as i32) != 0
    }
    fn finish(self, result: Result<()>) {
        if result.is_err() {
            self.send(-1, "");
        }
    }
    fn start(self, parent: HWND, folder: PCWSTR, manual: bool) -> Result<()> {
        let handler =
            CreateCoreWebView2EnvironmentCompletedHandler::create(Box::new(move |result, env| {
                let init = || -> Result<()> {
                    result?;
                    if !self.send(0, "") {
                        return Ok(());
                    }
                    let env = env.ok_or_else(windows::core::Error::from_win32)?;
                    let api = env.cast::<ICoreWebView2Environment10>()?;
                    let handler = CreateCoreWebView2ControllerCompletedHandler::create(Box::new(
                        move |result, controller| {
                            let init = || -> Result<()> {
                                result?;
                                let controller =
                                    controller.ok_or_else(windows::core::Error::from_win32)?;
                                let view = Rc::new(View {
                                    web: unsafe { controller.CoreWebView2()? },
                                    controller,
                                    env: env.clone(),
                                });
                                if !self.send(0, "") {
                                    return Ok(());
                                }
                                self.configure(&view, manual)?;
                                VIEWS.with(|map| map.borrow_mut().insert(self.id, view));
                                self.send(1, "");
                                Ok(())
                            };
                            self.finish(init());
                            Ok(())
                        },
                    ));
                    unsafe {
                        let opts = api.CreateCoreWebView2ControllerOptions()?;
                        opts.SetIsInPrivateModeEnabled(true)?;
                        api.CreateCoreWebView2ControllerWithOptions(parent, &opts, &handler)
                    }
                };
                self.finish(init());
                Ok(())
            }));
        unsafe { CreateCoreWebView2EnvironmentWithOptions(PCWSTR::null(), folder, None, &handler) }
    }
    fn configure(self, view: &View, manual: bool) -> Result<()> {
        let core = &view.web;
        let mut token = Default::default();
        unsafe {
            let settings = core.Settings()?.cast::<ICoreWebView2Settings4>()?;
            settings.SetAreDevToolsEnabled(false)?;
            settings.SetAreHostObjectsAllowed(false)?;
            settings.SetIsWebMessageEnabled(false)?;
            settings.SetIsPasswordAutosaveEnabled(false)?;
            settings.SetIsGeneralAutofillEnabled(false)?;
            settings.SetAreDefaultScriptDialogsEnabled(false)?;
            settings.SetAreDefaultContextMenusEnabled(false)?;
            settings.SetAreBrowserAcceleratorKeysEnabled(false)?;
            settings.SetIsStatusBarEnabled(false)?;
            core.cast::<ICoreWebView2_8>()?.SetIsMuted(true)?;
            if let Ok(v) = core.cast::<ICoreWebView2_19>() {
                let _ = v.SetMemoryUsageTargetLevel(COREWEBVIEW2_MEMORY_USAGE_TARGET_LEVEL_LOW);
            }
            core.AddWebResourceRequestedFilter(w!("*"), COREWEBVIEW2_WEB_RESOURCE_CONTEXT_ALL)?;
            let env = view.env.clone();
            core.add_WebResourceRequested(
                &WebResourceRequestedEventHandler::create(Box::new(move |_, event| {
                    if let Some(e) = event {
                        let allowed = || -> Result<bool> {
                            let mut kind = COREWEBVIEW2_WEB_RESOURCE_CONTEXT_ALL;
                            e.ResourceContext(&mut kind)?;
                            if kind == COREWEBVIEW2_WEB_RESOURCE_CONTEXT_MEDIA
                                || kind == COREWEBVIEW2_WEB_RESOURCE_CONTEXT_FONT
                                || !manual && kind == COREWEBVIEW2_WEB_RESOURCE_CONTEXT_IMAGE
                            {
                                return Ok(false);
                            }
                            let req = e.Request()?;
                            let mut p = PWSTR::null();
                            req.Method(&mut p)?;
                            if !matches!(take_pwstr(p).as_str(), "GET" | "HEAD") {
                                return Ok(false);
                            }
                            req.Uri(&mut p)?;
                            Ok(self.send(2, &take_pwstr(p)))
                        };
                        if !allowed().unwrap_or(false) {
                            e.SetResponse(&env.CreateWebResourceResponse(
                                None,
                                403,
                                w!("Blocked"),
                                w!(""),
                            )?)?
                        }
                    }
                    Ok(())
                })),
                &mut token,
            )?;
            core.add_NewWindowRequested(
                &NewWindowRequestedEventHandler::create(Box::new(|_, e| {
                    if let Some(e) = e {
                        e.SetHandled(true)?
                    }
                    Ok(())
                })),
                &mut token,
            )?;
            core.add_PermissionRequested(
                &PermissionRequestedEventHandler::create(Box::new(|_, e| {
                    if let Some(e) = e {
                        e.SetState(COREWEBVIEW2_PERMISSION_STATE_DENY)?
                    }
                    Ok(())
                })),
                &mut token,
            )?;
            core.cast::<ICoreWebView2_4>()?.add_DownloadStarting(
                &DownloadStartingEventHandler::create(Box::new(|_, e| {
                    if let Some(e) = e {
                        e.SetCancel(true)?
                    }
                    Ok(())
                })),
                &mut token,
            )?;
            core.add_NavigationStarting(
                &NavigationStartingEventHandler::create(Box::new(move |_, e| {
                    if let Some(e) = e {
                        let mut p = PWSTR::null();
                        if e.Uri(&mut p).is_err() || !self.send(3, &take_pwstr(p)) {
                            e.SetCancel(true)?
                        }
                    }
                    Ok(())
                })),
                &mut token,
            )?;
            core.add_SourceChanged(
                &SourceChangedEventHandler::create(Box::new(move |web, _| {
                    if let Some(web) = web {
                        let mut p = PWSTR::null();
                        web.Source(&mut p)?;
                        self.send(4, &take_pwstr(p));
                    }
                    Ok(())
                })),
                &mut token,
            )?;
            core.add_NavigationCompleted(
                &NavigationCompletedEventHandler::create(Box::new(move |web, e| {
                    let mut ok = BOOL(0);
                    if let Some(e) = e {
                        e.IsSuccess(&mut ok)?
                    }
                    let mut p = PWSTR::null();
                    if let Some(web) = web {
                        let _ = web.DocumentTitle(&mut p);
                    }
                    self.send(if ok.as_bool() { 5 } else { 6 }, &take_pwstr(p));
                    Ok(())
                })),
                &mut token,
            )?;
            view.controller.SetIsVisible(true)
        }
    }
}
#[unsafe(no_mangle)]
extern "C" fn pipa_web(
    id: i32,
    op: i32,
    parent: HWND,
    text: PCWSTR,
    top: i32,
    right: i32,
    bottom: i32,
    notify: Notify,
) -> i32 {
    let client = Client { id, notify };
    if op == 0 {
        return client.start(parent, text, top != 0).is_ok() as i32;
    }
    if op == 1 {
        drop(VIEWS.with(|m| m.borrow_mut().remove(&id)));
        return 1;
    }
    let Some(view) = VIEWS.with(|m| m.borrow().get(&id).cloned()) else {
        return 0;
    };
    let web = &view.web;
    let run = || -> Result<()> {
        unsafe {
            match op {
                2 => view.controller.SetBounds(RECT {
                    left: 0,
                    top,
                    right,
                    bottom,
                }),
                3 => web.Navigate(text),
                4 => web.GoBack(),
                5 => web.GoForward(),
                6 => web.Reload(),
                7 => web.ExecuteScript(
                    &HSTRING::from(include_str!("observe.js")),
                    &ExecuteScriptCompletedHandler::create(Box::new(move |result, json| {
                        client.send(7, if result.is_ok() { &json } else { "null" });
                        Ok(())
                    })),
                ),
                8 => {
                    view.controller.SetIsVisible(false)?;
                    web.cast::<ICoreWebView2_3>()?
                        .TrySuspend(&TrySuspendCompletedHandler::create(Box::new(|_, _| Ok(()))))
                }
                9 => {
                    view.controller.SetIsVisible(true)?;
                    web.cast::<ICoreWebView2_3>()?.Resume()
                }
                10 => {
                    let infos = view
                        .env
                        .cast::<ICoreWebView2Environment8>()?
                        .GetProcessInfos()?;
                    let mut count = 0;
                    infos.Count(&mut count)?;
                    for i in 0..count {
                        let mut pid = 0;
                        infos.GetValueAtIndex(i)?.ProcessId(&mut pid)?;
                        client.send(8, &pid.to_string());
                    }
                    Ok(())
                }
                _ => Ok(()),
            }
        }
    };
    run().is_ok() as i32
}
