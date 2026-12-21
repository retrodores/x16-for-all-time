param([Parameter(Mandatory=$true)][string]$Installer,[Parameter(Mandatory=$true)][string]$InstallDir,[Parameter(Mandatory=$true)][string]$Rom)
$ErrorActionPreference='Stop'
$setup=Start-Process -FilePath $Installer -Wait -PassThru -ArgumentList @('/VERYSILENT','/SUPPRESSMSGBOXES','/NORESTART',('/DIR="'+$InstallDir+'"'))
if($setup.ExitCode -ne 0){throw "Installer exited $($setup.ExitCode)"}
$exe=Join-Path $InstallDir 'X16ForAllTime.exe'
if((Get-Item $exe).VersionInfo.FileVersion -ne '1.0.21.0'){throw 'Unexpected installer version'}
$a=[Reflection.Assembly]::LoadFrom($exe)
$main=$a.GetType('CommanderX16.MainForm',$true)
$method=$main.GetMethod('PrepareFirmwareSession',[Reflection.BindingFlags]'Static,NonPublic')
$runtime=Join-Path $InstallDir 'FirmwareRuntime'
foreach($mhz in @('2','8')){
  $call=[object[]]@($runtime.PSObject.BaseObject,$Rom.PSObject.BaseObject,$mhz.PSObject.BaseObject,($mhz -eq '2'),$true,$true,'ML:X16DEMO64',$true,$true)
  $request=$method.Invoke($null,$call)
  $type=$request.GetType()
  $args=$type.GetField('Arguments').GetValue($request)
  if($args -notmatch '--burst' -or $args -notmatch '--network' -or $args -notmatch '--initial ML:X16DEMO64' -or $args -match '-meatloaf-device'){throw "Incorrect firmware launch args: $args"}
  if(($mhz -eq '2') -ne ($args -match '--calibrate-2mhz')){throw 'Calibration must be explicit and restricted to 2 MHz.'}
}
try {
  $call=[object[]]@($runtime.PSObject.BaseObject,$Rom.PSObject.BaseObject,'2',$false,$true,$true,'',$false,$true)
  $null=$method.Invoke($null,$call)
  throw '2MHz calibration was accepted without consent'
} catch {if($_.Exception.ToString() -notmatch 'temporary R49 IEC timing copy'){throw}}
Write-Host 'Installed firmware launch validation passed.'
