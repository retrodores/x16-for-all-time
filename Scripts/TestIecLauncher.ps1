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
$store = [Activator]::CreateInstance($storeType, [object[]]@((Join-Path $env:RUNNER_TEMP 'iec-settings')))
$form = $null
try {
    $form = [Activator]::CreateInstance($assembly.GetType('CommanderX16.MainForm', $true), [object[]]@($store))
    $tabs = $form.Controls.Find('LauncherTabs', $true)
    if ($tabs.Count -eq 0) {
        $tabs = @($form.GetType().GetField('pages', 36).GetValue($form))
    }
    $names = @($tabs[0].TabPages | ForEach-Object Text)
    if (($names[-3..-1] -join ',') -ne 'History,IEC,Servers') { throw "Unexpected tab order. $names" }
} finally {
    if ($form) { $form.Dispose() }
    $store.Dispose()
}
