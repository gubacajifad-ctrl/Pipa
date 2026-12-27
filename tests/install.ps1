param([string]$Distribution=(Join-Path $env:LOCALAPPDATA 'Pipa.Build\dist'), [switch]$RestoreExisting)
$ErrorActionPreference='Stop'
$Distribution=(Resolve-Path -LiteralPath $Distribution).Path
$exe=Join-Path $Distribution 'Pipa-Setup-x64.exe'
$zip=Join-Path $Distribution 'Pipa-Windows-x64.zip'
$test=Join-Path $env:LOCALAPPDATA 'Pipa.InstallTest'
$desktop=Join-Path $test 'Desktop\Pipa.lnk'
$start=Join-Path $test 'Menu\Pipa.lnk'
$prior=Join-Path $env:LOCALAPPDATA 'Programs\Pipa\Pipa.exe'
$reg='HKCU:\Software\PipaInstallerCheck'
if((Get-Process Pipa -ErrorAction Ignore) -or (Test-Path $reg)){throw 'Feche a Pipa e confira se existe outro teste em execução.'}
if(!$RestoreExisting -and (Test-Path $prior)){throw 'O teste requer um perfil limpo ou -RestoreExisting.'}
$work=New-Item -ItemType Directory -Path (Join-Path $env:TEMP ('Pipa-QA-'+[guid]::NewGuid().ToString('N')))
$dir=Join-Path $test 'Pipa'
$main=Join-Path $dir 'Pipa.exe'
$uninstaller=Join-Path $dir 'Remover-Pipa.exe'
$marker=Join-Path $dir 'Dados\qa.txt'
if((Test-Path $main) -or (Test-Path $uninstaller) -or (Test-Path $marker)){throw 'Há arquivos de um teste anterior.'}
function Invoke-Installation([string]$file,[string]$phase){
 $log=Join-Path $work.FullName "$phase.log"
 $p=Start-Process $file -WindowStyle Hidden -PassThru -ArgumentList '--self-test' -RedirectStandardError $log
 if(!$p.WaitForExit(120000) -or $p.ExitCode){Get-Content $log -Tail 6;throw "Erro em $phase. Consulte $log"}
 if($file -eq $exe -and (Get-ItemProperty 'HKCU:\Software\Classes\pipa-agenda\shell\open\command').'(default)' -ne ('"'+$main+'" --agenda-action "%1"')){throw 'Agenda não confirmada'}
 Write-Host "$phase OK"
}
function Test-PipaLaunch([string]$path){
 $p=Start-Process $path -ArgumentList '--check-ui' -RedirectStandardError (Join-Path $work.FullName 'launch.log') -WorkingDirectory (Split-Path $path) -WindowStyle Hidden -PassThru
 if(!$p.WaitForExit(45000)){$p.Kill();$p.WaitForExit();throw 'Tempo limite ao abrir a interface'}
 if($p.ExitCode){Get-Content (Join-Path $work.FullName 'launch.log');throw "Falha ao renderizar $path ($($p.ExitCode))"}
 Write-Host 'Raposa, chat e tela cheia OK'
}
try{
 Write-Host "Logs em $work"
 Invoke-Installation $exe 'install'
 # Confirm notification registration and URI validation without managed assemblies.
 $ui=Join-Path $dir 'Pipa.UI.dll'
 $saved=Join-Path $dir 'Pipa.UI.suspended'
 if(Test-Path $saved){throw 'Há outro teste de agenda nesta pasta.'}
 Move-Item -LiteralPath $ui -Destination $saved
 try{
  foreach($case in @(@('--agenda-init',0),@('--agenda-action pipa-agenda:done-invalid',2))){
   $p=Start-Process $main -ArgumentList $case[0] -WindowStyle Hidden -PassThru -WorkingDirectory $dir
   if(!$p.WaitForExit(30000) -or $p.ExitCode -ne $case[1]){throw "Erro na agenda nativa $($case[0])"}
  }
 }finally{Move-Item -LiteralPath $saved -Destination $ui}
 Write-Host 'Agenda sem Pipa.UI.dll OK'
 if(!(Test-Path $reg) -or !(Test-Path $uninstaller)){throw 'Registro do desinstalador'}
 $shell=New-Object -ComObject WScript.Shell
 foreach($link in @($desktop,$start)){
  if($shell.CreateShortcut($link).TargetPath -ne $main){throw "Atalho incorreto $link"}
 }
 Set-Content -LiteralPath $marker -Value 'Pipa'
 Test-PipaLaunch $main
 Invoke-Installation $exe 'upgrade'
 if((Get-Content $marker) -ne 'Pipa'){throw 'Atualização alterou os dados'}
 $portable=Join-Path $work.FullName 'Portable'
 Expand-Archive -LiteralPath $zip -DestinationPath $portable
 foreach($f in Get-ChildItem -LiteralPath $portable -File -Recurse){
  $rel=$f.FullName.Substring($portable.Length+1)
  if($rel -like 'Dados\*' -or (Get-FileHash (Join-Path $dir $rel)).Hash -ne (Get-FileHash $f.FullName).Hash){throw "Divergência em $rel"}
 }
 Invoke-Installation $uninstaller 'uninstall'
 if((Test-Path $main) -or (Test-Path $reg) -or (Test-Path $desktop) -or (Test-Path $start) -or (Get-Content $marker) -ne 'Pipa'){throw 'Desinstalação incompleta'}
 Test-PipaLaunch (Join-Path $portable 'Pipa.exe')
 if($work.Parent.FullName -eq $env:TEMP -and $work.Name -match '^Pipa-QA-[a-f0-9]{32}$'){[IO.Directory]::Delete($work.FullName,$true)}
 Write-Host 'Instalação, voz empacotada, atalhos, atualização, remoção e ZIP OK'
}finally{
 if(Test-Path $uninstaller){try{Invoke-Installation $uninstaller 'cleanup'}catch{Write-Warning $_}}
 if((Test-Path $marker) -and (Get-Content $marker) -eq 'Pipa'){Remove-Item -LiteralPath $marker}
 if($RestoreExisting -and (Test-Path $prior)){
  $r=Start-Process $prior -ArgumentList '--agenda-init' -WindowStyle Hidden -PassThru -Wait
  if($r.ExitCode){throw 'Registro da agenda original'}
 }
}
