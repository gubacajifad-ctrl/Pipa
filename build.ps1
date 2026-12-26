param([switch]$MeasureOnly,[switch]$SkipInstaller,[switch]$SkipTests)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
function Build-Pipa([string]$entry,[string]$output,[string]$kind="winexe"){
 $config=if($kind -eq "library"){"$dest\Pipa.exe.config"}else{"$output.config"}
 & "$framework\csc.exe" /nologo /optimize+ /win32icon:assets\Pipa.ico /platform:x64 /r:System.Runtime.dll /codepage:65001 "/target:$kind" "/out:$output" /resource:src\UI\Fox.xaml,Fox.xaml /resource:src\UI\Panel.xaml,Panel.xaml /resource:src\UI\Studio.xaml,Studio.xaml /lib:"$framework\WPF" /lib:"$dest" /r:System.Numerics.dll,Jint.dll,Acornima.dll,HtmlAgilityPack.dll,Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.Wpf.dll,System.Drawing.dll,UIAutomationClient.dll,UIAutomationTypes.dll,PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Web.Extensions.dll,System.Net.Http.dll,System.Security.dll,System.Windows.Forms.dll @files $entry
 if($LASTEXITCODE){throw "Falha de compilação"}
 Copy-Item -LiteralPath src\App.config -Destination $config -Force
}
$cache=Join-Path $PSScriptRoot '.cache'
$out=Join-Path $PSScriptRoot 'dist'
$dest=Join-Path $cache 'runtime'
$zip=Join-Path $cache 'runtime-1.0.0.zip'
$null=New-Item -ItemType Directory -Force -Path $out,$dest
if(!(Test-Path $zip)){Invoke-WebRequest 'https://github.com/gubacajifad-ctrl/Pipa/releases/download/v1.0.0/Pipa-Windows-x64.zip' -OutFile $zip}
if((Get-FileHash $zip).Hash -ne '839ce99f6bcf970732c9d076de38c1ede6f53ca76c43dac591a63513463fecfa'){throw 'Pacote base incorreto'}
Expand-Archive -LiteralPath $zip -DestinationPath $dest -Force
Copy-Item assets\Pipa.ico -Destination $dest -Force
$rustTarget=Join-Path $PSScriptRoot 'native/target'
if(!$SkipTests){
& cargo test --target-dir $rustTarget --locked --manifest-path native/Cargo.toml
if($LASTEXITCODE){throw 'Testes Rust falharam'}
}
& cargo build --target-dir $rustTarget --locked --release --manifest-path native/Cargo.toml
if($LASTEXITCODE){throw 'Falha no núcleo Rust'}
Copy-Item native/target/release/pipa_core.dll -Destination $dest -Force
$files=@(Get-ChildItem .\src -Filter *.cs -Recurse -File|Where-Object Name -ne 'PipaBridge.cs'|ForEach-Object FullName)
$log=Join-Path $cache 'tests.log'
if($MeasureOnly){
 Build-Pipa tests\Perf.cs "$dest\PipaPerf.exe"
 $p=Start-Process "$dest\PipaPerf.exe" -WindowStyle Hidden -PassThru -Wait -RedirectStandardError $log
 Get-Content $log
 if($p.ExitCode){throw 'Falha na medição'}
 return
}
if(!$SkipTests){
$testExe=Join-Path $dest 'PipaTeste.exe'
Build-Pipa tests\Tests.cs $testExe
$token=[guid]::NewGuid().ToString()
foreach($arg in @("--test-write $token","--test-read $token","--test","--studio-test")){
 $result=Start-Process -FilePath $testExe -WindowStyle Hidden -ArgumentList $arg -PassThru -Wait -RedirectStandardError $log
 if($result.ExitCode){Get-Content $log -Tail 8;throw "Falhou $arg ($($result.ExitCode))"}
 Write-Host "OK $arg"
}
Remove-Item -LiteralPath $testExe,"$testExe.config"
}
Build-Pipa src\UI\PipaBridge.cs "$dest\Pipa.UI.dll" library
Copy-Item native\target\release\pipa_core.exe "$dest\Pipa.exe" -Force
& .\native\target\release\brand.exe $dest
if($LASTEXITCODE){throw 'Falha ao inserir ícone e versão'}
# Use an explicit manifest to keep user data and test fixtures out of releases.
$payload=Join-Path $cache 'payload'
$archive=[IO.Compression.ZipFile]::OpenRead($zip)
try{
 $names=@($archive.Entries.FullName)+@('pipa_core.dll','Pipa.UI.dll')
 foreach($name in $names){
  $file=Join-Path $payload $name
  $null=New-Item -ItemType Directory -Force -Path (Split-Path $file)
  Copy-Item -LiteralPath (Join-Path $dest $name) -Destination $file -Force
 }
}finally{$archive.Dispose()}
if(@(Get-ChildItem $payload -Force -File -Recurse).Count -ne $names.Count){throw 'Conteúdo inesperado no pacote'}
Compress-Archive -Path "$payload\*" -DestinationPath "$out\Pipa-Windows-x64.zip" -CompressionLevel Fastest -Force
if(!$SkipInstaller){
 & .\packaging\compile.ps1
 Get-FileHash "$out\Pipa-Setup-x64.exe","$out\Pipa-Windows-x64.zip"|ForEach-Object {$_.Hash.ToLower()+'  '+(Split-Path $_.Path -Leaf)}|Set-Content "$out\SHA256SUMS.txt" -Encoding ascii
}
