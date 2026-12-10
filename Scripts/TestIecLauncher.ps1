param([Parameter(Mandatory=$true)][string] $Exe)
$ErrorActionPreference = 'Stop'
$assembly = [Reflection.Assembly]::LoadFrom($Exe)
$diskType = $assembly.GetType('CommanderX16.IecRun', $true)
$disk = [Activator]::CreateInstance($diskType)
$unit = $diskType.GetField('Unit')
$diskType.GetField('Model').SetValue($disk, '1541-II')
$unit.SetValue($disk, 9)
$describe = $diskType.GetMethod('DescribeDevices', 36)
$map = $describe.Invoke($disk, [object[]]@('-sdcard "C:\disk images\card.img" -serialcard -calypsocard'))
foreach ($item in @('9 .* IEC 1541-II', '8 .* VERA SD', 'TexElec Serial', 'Calypso')) {
    if ($map -notmatch $item) { throw "Missing from IEC map. $item" }
}
function Check-Conflict([int] $device, [string] $arguments, [string] $reason) {
    $unit.SetValue($disk, $device)
    try { $null = $describe.Invoke($disk, [object[]]@($arguments)) }
    catch {
        if ($_.Exception.GetBaseException().Message -like "*$reason*") { return }
        throw
    }
    throw "IEC accepted conflicting arguments. $arguments"
}
Check-Conflict 8 '-sdcard test.img' 'VERA SD'
Check-Conflict 9 '-hostfsdev 9' 'HostFS'
Check-Conflict 9 '-serial -serialcard' '-serial'
Check-Conflict 9 '-prg test.prg' '-prg'
$unit.SetValue($disk, 8)
$map = $describe.Invoke($disk, [object[]]@('-fsroot "C:\disk images"'))
if ($map -match 'HostFS') { throw 'Implicit HostFS did not yield to IEC.' }

$storeType = $assembly.GetType('CommanderX16.SettingsStore', $true)
$state = Join-Path $env:RUNNER_TEMP 'iec-settings'
$store = $storeType.GetConstructor([type[]] @([string])).Invoke([object[]] @([string] $state))
$form = $null
try {
    $formType = $assembly.GetType('CommanderX16.MainForm', $true)
    $form = $formType.GetConstructor([type[]] @($storeType)).Invoke([object[]] @($store))
    $tabs = $formType.GetField('pages', 36).GetValue($form)
    $names = @($tabs.TabPages | ForEach-Object Text)
    if (($names[-3..-1] -join ',') -ne 'History,IEC disk drive,Servers') { throw "Unexpected tab order. $names" }
} finally {
    if ($form) { $form.Dispose() }
    $store.Dispose()
}

# An older History row must open its own output, even after the disk is replayed.
$folder = Join-Path $env:RUNNER_TEMP 'IEC output test'
$null = New-Item -ItemType Directory -Path $folder -Force
$recorded = Join-Path $folder 'iec-edited-recorded.d64'
$other = Join-Path $folder 'iec-edited-newer.d64'
try {
    [IO.File]::WriteAllBytes($recorded, [byte[]]::new(174848))
    [IO.File]::WriteAllBytes($other, [byte[]]::new(174848))
    [IO.File]::SetLastWriteTimeUtc($other, [DateTime]::UtcNow.AddMinutes(1))
    $requestType = $assembly.GetType('CommanderX16.Request', $true)
    $request = [Activator]::CreateInstance($requestType)
    $requestType.GetField('WorkingDirectory').SetValue($request, $folder)
    $requestType.GetField('Arguments').SetValue($request, ('-iec-writeback "' + $recorded + '"'))
    $historyType = $assembly.GetType('CommanderX16.RunHistoryEntry', $true)
    $entry = [Activator]::CreateInstance($historyType)
    $historyType.GetField('Command').SetValue($entry, $request)
    $diskType.GetField('Writeback').SetValue($disk, $true)
    $historyType.GetField('Iec').SetValue($entry, $disk)
    $savedCopy = $formType.GetMethod('SavedIecCopy', 40)
    if ($savedCopy.Invoke($null, [object[]]@($entry)) -ne $recorded) {
        throw 'The IEC History action selected the wrong D64.'
    }
    Remove-Item -LiteralPath $recorded
    if ($null -ne $savedCopy.Invoke($null, [object[]]@($entry))) {
        throw 'The IEC History action substituted a different D64 for a missing copy.'
    }
} finally {
    Remove-Item -LiteralPath $folder -Recurse -Force
}

# Install the same verified R49 package used by the checkbox, then check the launch gate.
$base = Split-Path -Parent $Exe
$requestFile = Join-Path $env:RUNNER_TEMP 'iec-install-request.json'
$resultFile = Join-Path $env:RUNNER_TEMP 'iec-install-result.json'
$install = @{
    Action = 'Install'
    Destination = Join-Path $env:RUNNER_TEMP 'R49 IEC'
    SerialOverlay = $true
    Release = @{
        Tag = 'r49'
        Asset = 'x16emu_win64-r49.zip'
        Url = 'https://github.com/X16Community/x16-emulator/releases/download/r49/x16emu_win64-r49.zip'
    }
}
$install | ConvertTo-Json | Set-Content -LiteralPath $requestFile -Encoding UTF8
& powershell.exe -NoProfile -NonInteractive -File (Join-Path $base 'X16.ps1') -RequestFile $requestFile -ResultFile $resultFile
if ($LASTEXITCODE -ne 0) { throw (Get-Content -LiteralPath $resultFile -Raw) }
$installed = (Get-Content -LiteralPath $resultFile -Raw | ConvertFrom-Json).Exe
$overlay = $assembly.GetType('CommanderX16.SerialNetworkOverlay', $true)
if ($overlay.GetMethod('Detect').Invoke($null, [object[]]@($installed.PSObject.BaseObject)) -ne 'IEC draft 1bacc27') {
    throw 'Installer did not install a recognized IEC emulator.'
}

$older = Join-Path $env:RUNNER_TEMP 'R49 overlay 0.3.0'
$olderZip = Join-Path $env:RUNNER_TEMP 'r49-overlay-030.zip'
Invoke-WebRequest -UseBasicParsing -TimeoutSec 120 -Uri 'https://github.com/oodler577/x16-emulator/releases/download/serial-network-v0.3.0/x16emu-serial-network-windows-x86_64.zip' -OutFile $olderZip
if ((Get-FileHash -LiteralPath $olderZip -Algorithm SHA256).Hash -ne '774e1d5268139f0780b6d7197cc7676378a28da14c1d5e4ad3c94a5526d40209') {
    throw 'The legacy overlay test ZIP has the wrong checksum.'
}
Add-Type -AssemblyName System.IO.Compression.FileSystem
[IO.Compression.ZipFile]::ExtractToDirectory($olderZip, $older)
Copy-Item -LiteralPath (Join-Path (Split-Path -Parent $installed) 'rom.bin') -Destination $older
$olderExe = Join-Path $older 'x16emu.exe'
if ($overlay.GetMethod('Detect').Invoke($null, [object[]]@($olderExe.PSObject.BaseObject)) -ne '0.3.0') {
    throw 'The prior network extension is no longer recognized.'
}
$check = $assembly.GetType('CommanderX16.EmulatorProcess', $true).GetMethod('CheckIecSupport', 40)
$requestType.GetField('Exe').SetValue($request, $olderExe.PSObject.BaseObject)
$requestType.GetField('Arguments').SetValue($request, '-serialcard -calypsocard')
$check.Invoke($null, [object[]]@($request))
foreach ($flag in @('-iec', '-iec-writeback', '-iec-trace')) {
    $requestType.GetField('Arguments').SetValue($request, "$flag placeholder")
    $rejected = $false
    try { $check.Invoke($null, [object[]]@($request)) }
    catch {
        if ($_.Exception.GetBaseException().Message -notlike '*does not support IEC*') { throw }
        $rejected = $true
    }
    if (!$rejected) { throw "The prior extension was allowed to launch with $flag." }
    $requestType.GetField('Exe').SetValue($request, $installed.PSObject.BaseObject)
    $check.Invoke($null, [object[]]@($request))
    $requestType.GetField('Exe').SetValue($request, $olderExe.PSObject.BaseObject)
}

$acceptance = Join-Path $env:RUNNER_TEMP 'iec-acceptance'
$null = New-Item -ItemType Directory -Path $acceptance -Force
@{
    Format = 1
    Emulators = @(
        @{ Id = 'current'; Name = 'R49 IEC'; Exe = $installed; UpstreamOptions = $true },
        @{ Id = 'older'; Name = 'R49 0.3.0'; Exe = $olderExe; UpstreamOptions = $true }
    )
    Profiles = @()
    Programs = @()
    RunFoldersRoot = $acceptance
} | ConvertTo-Json -Depth 4 | Set-Content -LiteralPath (Join-Path $acceptance 'settings.json') -Encoding ASCII
python "$PSScriptRoot\TestIecGuest.py" $installed $acceptance
$guestExit = $LASTEXITCODE
$acceptanceStore = $storeType.GetConstructor([type[]] @([string])).Invoke([object[]] @($acceptance.PSObject.BaseObject))
$acceptanceForm = $formType.GetConstructor([type[]] @($storeType)).Invoke([object[]] @($acceptanceStore))
function Wait-Acceptance([scriptblock]$condition, [int]$seconds) {
    $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
    do {
        [Windows.Forms.Application]::DoEvents()
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    return $false
}
function Close-AcceptanceEmulators {
    foreach ($process in @(Get-Process x16emu -ErrorAction SilentlyContinue)) {
        if ($process.HasExited) { continue }
        if ($process.CloseMainWindow() -and (Wait-Acceptance { $process.HasExited } 6)) { continue }
        if (!$process.HasExited) { Stop-Process -Id $process.Id -ErrorAction SilentlyContinue }
    }
    [Windows.Forms.Application]::DoEvents()
}
$env:SDL_AUDIODRIVER = 'dummy'
try {
    $acceptanceForm.Show()
    $tabs = $formType.GetField('pages', 36).GetValue($acceptanceForm)
    $tabs.SelectedTab = $tabs.TabPages | Where-Object Text -eq 'Emulators'
    $start = $formType.GetField('startEmulator', 36).GetValue($acceptanceForm)
    $launchStatus = $formType.GetField('status', 36).GetValue($acceptanceForm)
    $start.PerformClick()
    if (!(Wait-Acceptance { $launchStatus.Text -eq 'Emulator launched' } 15)) {
        throw "Start emulator failed. $($launchStatus.Text)"
    }
    Close-AcceptanceEmulators
    $page = $tabs.TabPages | Where-Object Text -eq 'Servers'
    $tabs.SelectedTab = $page
    $access = $page.Controls.Find('GopherAccessMethod', $true)[0]
    $access.SelectedItem = 'Portable sockets'
    $page.Controls.Find('GopherDiagnostic', $true)[0].SelectedItem = 'SPROBE.PRG'
    $targets = $page.Controls.Find('GopherRunTarget', $true)[0]
    $targets.SelectedItem = $targets.Items | Where-Object { [string]$_ -eq 'Compare TexElec and Calypso' }
    $button = $page.Controls.Find('GopherRun', $true)[0]
    if (!(Wait-Acceptance { $button.CanSelect -and $button.Text -eq 'Start listener and compare (2 runs)' } 5)) {
        throw "Cannot start both portable probes. Status: $($page.Controls.Find('GopherStatus', $true)[0].Text). Action: $($button.Text)."
    }
    $button.PerformClick()
    $results = $page.Controls.Find('GopherGuestResults', $true)[0]
    if (!(Wait-Acceptance { $button.Enabled -and $results.Text } 65)) { throw 'Loopback probes timed out.' }
    Write-Host $results.Text
    $logs = @(Get-ChildItem -LiteralPath $acceptance -Filter 'GOPHER.LOG' -Recurse)
    if ($logs.Count -ne 2) { throw 'Two independent guest journals were expected.' }
    foreach ($backend in @('TEXELEC', 'CALYPSO')) {
        $journal = $logs | ForEach-Object { Get-Content -LiteralPath $_.FullName -Raw } |
            Where-Object { $_ -like "*ACTIVE BACKEND $backend INIT STATUS 0*" }
        Write-Host $journal
        if ($journal -notlike '*FIXTURE bytes=4867 checksum=33302*' -or $journal -notlike '*RECONNECT PASS*') {
            throw "Portable sockets loopback failed for $backend."
        }
    }
} finally {
    Close-AcceptanceEmulators
    Write-Host 'Closed test emulator processes.'
    $acceptanceForm.Close()
    $acceptanceForm.Dispose()
    $acceptanceStore.Dispose()
}

if ($guestExit -ne 0) { throw 'Windows IEC guest acceptance failed.' }

Write-Host "Windows acceptance completed."
exit 0
