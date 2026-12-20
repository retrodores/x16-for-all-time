param([Parameter(Mandatory=$true)][string]$InstallDir,[Parameter(Mandatory=$true)][string]$NativeTest)
$ErrorActionPreference='Stop'
$a=[Reflection.Assembly]::LoadFrom((Join-Path $InstallDir 'X16ForAllTime.exe'))
$overlay=$a.GetType('CommanderX16.SerialNetworkOverlay',$true)
$target=Join-Path $env:RUNNER_TEMP 'native-overlay-update'
New-Item -ItemType Directory -Force $target | Out-Null
'saved user file' | Set-Content (Join-Path $target 'keep-me.txt')
$request=Join-Path $env:RUNNER_TEMP 'native-install-request.json'
$result=Join-Path $env:RUNNER_TEMP 'native-install-result.json'
@{Action='Install';Destination=$target;Overwrite=$true;SerialOverlay=$true;Release=@{Tag='r49';Asset='x16emu_win64-r49.zip';Url='https://github.com/X16Community/x16-emulator/releases/download/r49/x16emu_win64-r49.zip'}} | ConvertTo-Json -Depth 5 | Set-Content -Encoding UTF8 $request
& powershell.exe -NoProfile -ExecutionPolicy Bypass -File (Join-Path $InstallDir 'X16.ps1') -RequestFile $request -ResultFile $result
if ($LASTEXITCODE -ne 0) {throw (Get-Content $result -Raw)}
$r=Get-Content $result -Raw | ConvertFrom-Json
if (!(Test-Path (Join-Path $r.Backup 'keep-me.txt'))) {throw 'Prior installation was not preserved'}
$v=$overlay.GetMethod('Detect').Invoke($null,@([string]$r.Exe))
if($v -ne '0.6.0-preview.3'){throw "Incorrect installed overlay version: $v"}
$exe=$r.Exe
# The actual native installed binary and transport, not the firmware runtime.
python -u $NativeTest --candidate $exe
if($LASTEXITCODE -ne 0){throw 'Installed native live tests failed'}
Write-Host 'Bundled native overlay install/update, detection and live traffic at both clocks verified.'
