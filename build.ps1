param([switch]$MeasureOnly)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
function Build-Pipa([string]$entry,[string]$output){
 & "$framework\csc.exe" /nologo /optimize+ /win32icon:Pipa.ico /platform:x64 /lib:"$env:windir\System32\WinMetadata" /r:Windows.UI.winmd,Windows.Data.winmd,Windows.Foundation.winmd,System.Runtime.WindowsRuntime.dll,System.Runtime.dll /codepage:65001 /target:winexe "/out:$output" /resource:Fox.xaml /resource:Panel.xaml /resource:Studio.xaml /lib:"$framework\WPF" /lib:"$dest" /r:System.Numerics.dll,Jint.dll,Acornima.dll,HtmlAgilityPack.dll,Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Wpf.dll,System.Drawing.dll,UIAutomationClient.dll,UIAutomationTypes.dll,PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Net.Http.dll,System.Security.dll,System.Windows.Forms.dll Understanding.cs LiveSearch.cs ActivityLog.cs ReportSource.cs Rest.cs Routing.cs Research.cs PageWatch.cs Companion.cs Recall.cs MemoryPanel.cs NativeAgenda.cs WindowsAgenda.cs SpokenTasks.cs Agenda.cs Approvals.cs Addons.cs Icons.cs Settings.cs ChatActions.cs Conversations.cs WebSearch.cs Lite.cs Planner.cs ExtensionCatalog.cs WindowAction.cs Reader.cs Interaction.cs Navigation.cs DesktopTools.cs ComputerPanel.cs WorkspaceFiles.cs Fox.cs Art.cs LocalStore.cs ProviderApi.cs Models.cs Recorder.cs Studio.cs Agent.cs $entry
 if($LASTEXITCODE){throw "Falha de compilação"}
 Copy-Item -LiteralPath App.config -Destination "$output.config" -Force
}
$dest=Join-Path $env:LOCALAPPDATA 'Programs\Pipa'
if(Get-Process -Name Pipa -ErrorAction SilentlyContinue){throw 'Feche a Pipa antes de compilar.'}
if($MeasureOnly){
 if(Get-Process -Name PipaPerf -ErrorAction SilentlyContinue){throw 'Outra medição em andamento.'}
 $bench=Join-Path $dest 'PipaPerf.exe'
 Build-Pipa Perf.cs $bench
 try{
  $result=Start-Process -FilePath $bench -WindowStyle Hidden -PassThru -Wait -RedirectStandardError perf-result.csv
  Get-Content -LiteralPath perf-result.csv
  if($result.ExitCode){throw 'Medição interrompida. Confira perf-result.csv.'}
 }finally{
  Remove-Item -LiteralPath $bench,"$bench.config"
 }
 return
}
$null=New-Item -ItemType Directory -Path "$dest\Dados" -Force
$testExe=Join-Path $dest 'PipaTeste.exe'
if(!(Test-Path -LiteralPath "$dest\voz\whisper-cli.exe") -or !(Test-Path -LiteralPath "$dest\Jint.dll")){
 throw "Restaure as bibliotecas e a pasta voz da instalação em $dest antes de compilar."
}
Build-Pipa Tests.cs $testExe
$token=[guid]::NewGuid().ToString()
foreach($arg in @("--test-write $token","--test-read $token","--test","--studio-test")){
 $result=Start-Process -FilePath $testExe -WindowStyle Hidden -ArgumentList $arg -PassThru -Wait -RedirectStandardError pipa-check.log
 if($result.ExitCode){throw "Falhou $arg ($($result.ExitCode)). Consulte pipa-check.log"}
}
# Migrate once, without overwriting data already saved in the installed app.
if(!(Test-Path -LiteralPath "$dest\Dados\PipaFox.dat") -and !(Test-Path -LiteralPath "$dest\Dados\.installed")){
 foreach($name in 'PipaFox.dat','PipaFox.chat','PipaFox.position','PipaFox.chats','Agenda'){
  $source=Join-Path '..\Pipa-Desktop\Dados' $name
  if((Test-Path -LiteralPath $source) -and !(Test-Path -LiteralPath "$dest\Dados\$name")){
   Copy-Item -LiteralPath $source -Destination "$dest\Dados" -Recurse
  }
 }
}
Build-Pipa Program.cs "$dest\Pipa.exe"
$init=Start-Process -FilePath "$dest\Pipa.exe" -WindowStyle Hidden -ArgumentList '--agenda-init' -PassThru
if(!$init.WaitForExit(20000) -or $init.ExitCode -ne 0){throw 'Não foi possível integrar a agenda ao Windows.'}
$null=New-Item -Path "$dest\Dados\.installed" -ItemType File -Force
$null=New-Item -ItemType Directory -Path '..\Pipa-Desktop' -Force
$shortcut=(New-Object -ComObject WScript.Shell).CreateShortcut((Join-Path (Resolve-Path '..\Pipa-Desktop').Path 'Pipa.lnk'))
$shortcut.TargetPath=Join-Path $dest 'Pipa.exe'
$shortcut.WorkingDirectory=$dest
Copy-Item -LiteralPath Pipa.ico -Destination "$dest\Pipa.ico" -Force
$shortcut.IconLocation="$dest\Pipa.ico,0"
$shortcut.Save()
$desktop=[Environment]::GetFolderPath('DesktopDirectory')
$path=Join-Path $desktop 'Pipa.lnk'
$link=(New-Object -ComObject WScript.Shell).CreateShortcut($path)
if(!(Test-Path -LiteralPath $path) -or $link.TargetPath -eq $shortcut.TargetPath){
 $link.TargetPath=$shortcut.TargetPath
 $link.IconLocation=$shortcut.IconLocation
 $link.WorkingDirectory=$dest
 $link.Description='Abrir a Pipa'
 $link.Save()
}
Remove-Item -LiteralPath $testExe,"$testExe.config",pipa-check.log
