$ErrorActionPreference='Stop'
$root=Resolve-Path (Join-Path $PSScriptRoot '../..')
$zip=Join-Path $root 'NativeOverlay/x16emu-serial-network-windows-x86_64.zip'
if (!(Test-Path $zip -PathType Leaf)) {throw 'Build and test the pinned native overlay ZIP first (see firmware-preview.yml).'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$temp=Join-Path ([IO.Path]::GetTempPath()) ('native-overlay-'+[guid]::NewGuid().ToString('N'))
try {
  [IO.Compression.ZipFile]::ExtractToDirectory($zip,$temp)
  $exe=Get-Item (Join-Path $temp 'x16emu.exe')
  if (!(Test-Path (Join-Path $temp 'curl-ca-bundle.crt'))){throw 'Missing portable CA bundle'}
  $zipHash=(Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
  $exeHash=(Get-FileHash $exe.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
  # Stamp the exact tested ZIP and executable into the launcher and its install script.
  $source=Join-Path $root 'Launcher/SerialNetworkOverlay.cs'
  $s=[IO.File]::ReadAllText($source)
  $s=$s -replace 'BundledExeLength = \d+;', "BundledExeLength = $($exe.Length);"
  $s=$s -replace 'BundledExeHash = "[^"]+";', "BundledExeHash = `"$exeHash`";"
  [IO.File]::WriteAllText($source,$s)
  $script=Join-Path $root 'Scripts/X16.ps1'
  $s=[IO.File]::ReadAllText($script)
  $s=$s.Replace('__NATIVE_ZIP_HASH__',$zipHash).Replace('__NATIVE_EXE_HASH__',$exeHash).Replace('__NATIVE_EXE_LENGTH__',[string]$exe.Length)
  # Build from pristine source; refuse to silently reinterpret a previously stamped package.
  if (!$s.Contains($zipHash) -or !$s.Contains($exeHash)) {throw 'Native package changed after stamping; restore the tracked X16.ps1 template first.'}
  [IO.File]::WriteAllText($script,$s)
  Write-Host "Native 0.6.0-preview.3: ZIP SHA256 $zipHash; EXE $($exe.Length) bytes SHA256 $exeHash"
} finally {if (Test-Path $temp) {Remove-Item $temp -Recurse -Force}}
