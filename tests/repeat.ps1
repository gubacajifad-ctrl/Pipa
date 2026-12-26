# The reference and current builds must use the same Perf.cs and a synthetic profile.
param([string]$ReferenceRoot=(Join-Path $PSScriptRoot '..\.cache\reference120'))
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
if((Get-FileHash "$root\tests\Perf.cs").Hash -ne (Get-FileHash "$ReferenceRoot\tests\Perf.cs").Hash){throw 'Perfis de teste diferentes'}
foreach($variant in 'current','reference'){
 $base=if($variant -eq 'current'){$root}else{$ReferenceRoot}
 $exe=Join-Path $base '.cache\runtime\PipaPerf.exe'
 $log=Join-Path $root ".cache\$variant-repeat.log"
 $p=Start-Process $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden -PassThru -RedirectStandardError $log -Wait
 if($p.ExitCode){Get-Content $log -Tail 5;throw 'Falha na medição'}
 $variant;Get-Content $log
}
