param($Assembly, $Emulator, [string]$State)
$ErrorActionPreference = 'Stop'
$flags = [Reflection.BindingFlags]'Instance,Public,NonPublic'
$staticFlags = [Reflection.BindingFlags]'Static,Public,NonPublic'
$launch = $Assembly.GetType('CommanderX16.Launch', $true)
$profileType = $Assembly.GetType('CommanderX16.Profile', $true)
$storeType = $Assembly.GetType('CommanderX16.SettingsStore', $true)
$formType = $Assembly.GetType('CommanderX16.MainForm', $true)
function Set-Field($obj, $name, $value) { $obj.GetType().GetField($name,$flags).SetValue($obj,$value.PSObject.BaseObject) }
function Get-Field($obj, $name) { $obj.GetType().GetField($name,$flags).GetValue($obj) }
function Make-Request($profile,$startup,$scriptPath) {
    $launch.GetMethod('PrepareEmulator',$staticFlags).Invoke($null,
        [object[]]@($Emulator.PSObject.BaseObject,$profile.PSObject.BaseObject,[string]$folder,[string]$startup,[string]$scriptPath,$true))
}
function Write-Bootstrap($profile,$startup,$scriptPath) {
    $null = $launch.GetMethod('WriteMeatloafStartup',$staticFlags).Invoke($null,
        [object[]]@($Emulator.PSObject.BaseObject,$profile.PSObject.BaseObject,[string]$startup,[string]$scriptPath))
}
function Need($condition,$message) { if (!$condition) { throw $message } }
$folder = Join-Path $State 'Selected working folder'
$fixture = Join-Path $State 'Fixture'
$bootstrap = Join-Path $State 'Bootstrap folder\startup.bas'
$null = New-Item -ItemType Directory -Path $folder,$fixture -Force
$server = $null
$guest = $null
$form = $null
$store = $null
$preexisting = @(Get-Process x16emu -ErrorAction SilentlyContinue | ForEach-Object Id)
try {
    $profile = [Activator]::CreateInstance($profileType)
    Set-Field $profile Mhz '8'
    Set-Field $profile Scale '1'
    Set-Field $profile EnableSerialCard $false
    Set-Field $profile EnableCalypsoCard $true
    $bare = Make-Request $profile 'Mount only' $bootstrap
    $bareArgs = Get-Field $bare Arguments
    Need ($bareArgs -notmatch '(?:^| )-(?:prg|bas|run)(?: |$)') "Bare boot contains program startup flags: $bareArgs"
    Need ((Get-Field $bare WorkingDirectory) -eq $folder) 'Incorrect bare working directory.'
    Need ($bareArgs -match '-calypsocard') 'Bare boot lost Calypso configuration.'
    Need (!(Test-Path $bootstrap)) 'Preview created a script.'

    $python = (Get-Command python.exe).Source
    $fixtureScript = Join-Path $PSScriptRoot 'RunEmuFixture.py'
    $server = Start-Process -FilePath $python -ArgumentList @('-u',('"' + $fixtureScript + '"'),('"' + $fixture + '"')) -PassThru -WindowStyle Hidden
    $deadline = [DateTime]::UtcNow.AddSeconds(15)
    $portFile = Join-Path $fixture 'port.txt'
    while (!(Test-Path $portFile) -and [DateTime]::UtcNow -lt $deadline) {
        if ($server.HasExited) { throw 'Fixture server exited.' }
        Start-Sleep -Milliseconds 100
    }
    $port = (Get-Content $portFile -Raw).Trim()
    $url = "http://127.0.0.1:$port/Mixed/Hello.PRG?Id=CaseSensitive"
    Set-Field $profile MeatloafEnabled $true
    Set-Field $profile MeatloafDevice '12'
    Set-Field $profile MeatloafUrl $url
    Set-Field $profile MeatloafReadOnly $true
    Set-Field $profile Extra '-echo raw -warp -sound none'
    $request = Make-Request $profile 'Load and run' $bootstrap
    $argText = Get-Field $request Arguments
    Need ($argText.Contains($url)) 'URL case was changed.'
    Need ($argText -match '-meatloaf-device 12' -and $argText -match '-meatloaf-readonly' -and
        $argText -match '^-bas ' -and $argText -notmatch '(?:^| )-(?:prg|run)(?: |$)') "Bad startup command: $argText"
    Write-Bootstrap $profile 'Load and run' $bootstrap
    $expected = 'LOAD"$",12' + [char]10 + 'RUN' + [char]10
    Need ([IO.File]::ReadAllText($bootstrap) -ceq $expected) 'Incorrect automatic run bootstrap.'
    $listPath = Join-Path $State 'list.bas'
    Write-Bootstrap $profile 'List directory' $listPath
    Need ([IO.File]::ReadAllText($listPath) -ceq ('LOAD"$",12' + [char]10 + 'LIST' + [char]10)) 'Incorrect directory bootstrap.'
    $out = Join-Path $State 'guest.out'
    $err = Join-Path $State 'guest.err'
    $guest = Start-Process -FilePath (Get-Field $request Exe) -ArgumentList $argText -WorkingDirectory $folder -RedirectStandardOutput $out -RedirectStandardError $err -PassThru
    $deadline = [DateTime]::UtcNow.AddSeconds(35)
    $success = $false
    while ([DateTime]::UtcNow -lt $deadline -and !$guest.HasExited) {
        if ((Test-Path $out) -and ((Get-Content $out -Raw -ErrorAction SilentlyContinue) -match 'RUN-EMU-URL-PASS')) {
            $success = $true; break
        }
        Start-Sleep -Milliseconds 100
    }
    if (!$success) { Get-Content $out,$err -ErrorAction SilentlyContinue; throw 'Guest did not execute the HTTP PRG.' }
    Need ((Get-Content (Join-Path $fixture 'requests.log')) -ccontains '/Mixed/Hello.PRG?Id=CaseSensitive') 'Exact URL not requested.'
    Stop-Process -Id $guest.Id
    $guest = $null
    Write-Host 'Verified the mixed-case URL and exact generated script on the actual R49 Windows emulator.'

    # Drive the actual header button and modal launch-settings dialog.
    $settingsDir = Join-Path $State 'launcher state'
    $null = New-Item -ItemType Directory -Path $settingsDir
    @{
        Format=1; Emulators=@(@{Id=(Get-Field $Emulator Id); Name='R49 overlay'; Exe=(Get-Field $Emulator Exe); UpstreamOptions=$true; SerialOverlayVersion='0.5.0'})
        Profiles=@(); Programs=@(); RunFoldersRoot=$State
        RenamedDataDirectory=$true; StartOrderInitialized=$true; EntryOptionsMigrated=$true
        GenericExtrasMigrated=$true; ProfileCopiesMigrated=$true; RomCopiesMigrated=$true; BuildDefaultsMigrated=$true
        RunOnceLocalFolder='C:\Unchanged'; RunOnceEmulatorId='unrelated-run-once'
    } | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath (Join-Path $settingsDir 'settings.json') -Encoding ASCII
    $store = $storeType.GetConstructor([type[]]@([string])).Invoke([object[]]@([string]$settingsDir))
    $form = $formType.GetConstructor([type[]]@($storeType)).Invoke([object[]]@($store.PSObject.BaseObject))
    $form.Show()
    Write-Host "Created standalone launcher test window."
    [Windows.Forms.Application]::DoEvents()
    $button = Get-Field $form runEmu
    $local = Get-Field $form runLocal
    Need ($button.Text -eq 'Emu only…' -and $button.Enabled -and $button.Parent -eq $local.Parent -and $button.Left -gt $local.Left) 'Header Emu only button not adjacent.'
    $probe = @{ Error=$null; Seen=$false; Deadline=[DateTime]::UtcNow.AddSeconds(15) }
    $timer = [Windows.Forms.Timer]::new()
    $timer.Interval = 100
    $handler = {
        $dialog = @([Windows.Forms.Application]::OpenForms | Where-Object { $_.GetType().FullName -eq 'CommanderX16.LaunchSettingsForm' }) | Select-Object -First 1
        if (!$dialog) {
            if ([DateTime]::UtcNow -gt $probe.Deadline) {
                $probe.Error = 'Launch settings dialog did not open.'
                $timer.Stop()
                foreach ($window in @([Windows.Forms.Application]::OpenForms)) {
                    if ($window -ne $form) { $window.DialogResult = [Windows.Forms.DialogResult]::Cancel }
                }
            }
            return
        }
        $timer.Stop()
        try {
            $probe.Seen = $true
            $type = $dialog.GetType()
            $type.GetField('emuFolder',$flags).GetValue($dialog).Text = $folder
            $enabled = $type.GetField('meatloafEnabled',$flags).GetValue($dialog)
            $device = $type.GetField('meatloafDevice',$flags).GetValue($dialog)
            $urlBox = $type.GetField('meatloafUrl',$flags).GetValue($dialog)
            $preset = $type.GetField('meatloafPreset',$flags).GetValue($dialog)
            $startupBox = $type.GetField('meatloafStartup',$flags).GetValue($dialog)
            $tab = $enabled
            while ($tab -and $tab.GetType().Name -ne 'TabControl') { $tab = $tab.Parent }
            if (!$tab -or (($tab.TabPages | ForEach-Object Text) -join '|') -ne 'System|Network|IEC|Advanced') { throw 'Unexpected launch settings tabs.' }
            $tab.SelectedIndex = 2
            [Windows.Forms.Application]::DoEvents()
            if (!$enabled.Checked) { throw 'Meatloaf must default on for a fresh supported profile.' }
            if ($urlBox.Width -lt ($tab.ClientSize.Width * 0.75)) { throw "URL field too narrow: $($urlBox.Width) vs $($tab.ClientSize.Width)" }
            $preset.SelectedIndex = 2
            $urlBox.Text = $url
            $device.Text = '12'
            if ($urlBox.Text -cne $url -or $preset.SelectedIndex -ne 0) { throw 'Custom URL was overwritten by preset.' }
            $device.Text = '8'
            if ($type.GetField('confirm',$flags).GetValue($dialog).Enabled) { throw 'HostFS conflict did not block Run.' }
            $device.Text = '12'
            $startupBox.SelectedItem = 'Load and run'
            $enabled.Checked = $false
            if (!$urlBox.Visible -or $urlBox.Enabled -or $urlBox.Text -cne $url -or $startupBox.SelectedItem -ne 'Load and run') { throw 'Disabled Meatloaf controls hid or lost values.' }
            $disabledPreview = $type.GetField('preview',$flags).GetValue($dialog).Text
            if ($disabledPreview -match '-meatloaf|-bas ') { throw "Disabled device leaked arguments: $disabledPreview" }
            $enabled.Checked = $true
            $tab.SelectedIndex = 3
            [Windows.Forms.Application]::DoEvents()
            $clock = $type.GetField('advancedClock',$flags).GetValue($dialog)
            if (!$clock.Visible -or $clock.Enabled) { throw 'Advanced override must be visible and gray.' }
            $tab.SelectedIndex = 2
            [Windows.Forms.Application]::DoEvents()
            $type.GetField('meatloafStartup',$flags).GetValue($dialog).SelectedItem = 'Load and run'
            $preview = $type.GetField('preview',$flags).GetValue($dialog).Text
            if (!$preview.Contains($url) -or $type.GetField('startupPreview',$flags).GetValue($dialog).Text -notmatch 'LOAD"\$",12') { throw "Wrong dialog preview: $preview" }
            $confirm = $type.GetField('confirm',$flags).GetValue($dialog)
            if (!$confirm.Enabled -or $confirm.Text -ne 'Run') { throw 'Emu only dialog cannot run.' }
            $type.GetMethod('Confirm',$flags).Invoke($dialog,$null)
        } catch {
            $probe.Error = $_.Exception.Message
            $dialog.DialogResult = [Windows.Forms.DialogResult]::Cancel
        }
    }.GetNewClosure()
    $timer.add_Tick($handler)
    $timer.Start()
    try { $button.PerformClick() } finally { $timer.Stop(); $timer.Dispose() }
    Need ($probe.Seen -and !$probe.Error) "Emu only dialog failed: $($probe.Error)"
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    $saved = $null
    do {
        [Windows.Forms.Application]::DoEvents()
        $saved = Get-Content (Join-Path $settingsDir 'settings.json') -Raw | ConvertFrom-Json
        if ($saved.History.Count -ge 1 -and $saved.RunEmuStartup -eq 'Load and run') { break }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    Need ($saved.RunEmuFolder -eq $folder -and $saved.RunEmuStartup -eq 'Load and run' -and $saved.RunEmuOptions.MeatloafUrl -ceq $url) 'Emu only did not persist independent settings.'
    Need ($saved.RunOnceEmulatorId -eq 'unrelated-run-once' -and $saved.RunOnceLocalFolder -eq 'C:\Unchanged') 'Run once settings were changed.'
    Need ($saved.History.Count -eq 1 -and $saved.History[0].BareEmulator -and !$saved.History[0].Path -and $saved.History[0].Command.WorkingDirectory -eq $folder) 'Standalone History entry missing.'
    $entry = (Get-Field ($storeType.GetProperty('Data').GetValue($store)) History)[0]
    $beforeReplay = @(Get-Process x16emu -ErrorAction SilentlyContinue | ForEach-Object Id)
    $replay = $formType.GetMethod('ReplayHistory',$flags).Invoke($form,[object[]]@($entry.PSObject.BaseObject))
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    while (!$replay.IsCompleted -and [DateTime]::UtcNow -lt $deadline) {
        [Windows.Forms.Application]::DoEvents()
        Start-Sleep -Milliseconds 50
    }
    Need ($replay.IsCompleted -and !$replay.IsFaulted) 'History replay did not complete.'
    $newProcess = @(Get-Process x16emu -ErrorAction SilentlyContinue | Where-Object Id -notin $beforeReplay)
    Need ($newProcess.Count -ge 1) 'History did not start an emulator.'
    $again = Get-Content (Join-Path $settingsDir 'settings.json') -Raw | ConvertFrom-Json
    Need ($again.History.Count -eq 1) 'Replay created redundant history.'
    Write-Host 'Verified bare launch arguments, exact remote PRG startup (device 12), directory bootstrap, header dialog, persistence and History replay.'
} finally {
    if ($form) { $form.Dispose() }
    if ($store) { $store.Dispose() }
    if ($guest -and !$guest.HasExited) { Stop-Process -Id $guest.Id -Force }
    if ($server -and !$server.HasExited) { Stop-Process -Id $server.Id -Force }
    Get-Process x16emu -ErrorAction SilentlyContinue | Where-Object Id -notin $preexisting | Stop-Process -ErrorAction SilentlyContinue
}
