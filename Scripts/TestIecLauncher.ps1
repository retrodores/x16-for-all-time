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
