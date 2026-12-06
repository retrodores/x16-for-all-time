function Read-ServerHistory {
    $snapshot = Get-Content (Join-Path $state 'settings.json') -Raw -ErrorAction SilentlyContinue
    if ($snapshot) { ($snapshot | ConvertFrom-Json).History | Where-Object Mode -eq 'Servers' }
}

function Wait-Parity([scriptblock] $condition, [int] $seconds, [string] $errorMessage) {
    $deadline = [DateTime]::UtcNow.AddSeconds($seconds)
    do {
        [Windows.Forms.Application]::DoEvents()
        if (& $condition) { return }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "$errorMessage $($guestResults.Text) $($page.Controls.Find('GopherStatus', $true)[0].Text)"
}

function Get-TimingJournalState([string] $journal) {
    if (!(Test-Path -LiteralPath $journal)) { return $null }
    try {
        $result = $journalsType.GetMethod('Read', 40).Invoke($null, [object[]] @(
            [string]$journal, [Enum]::Parse($suiteType, 'Timing'), [bool]$false))
        return $result.GetType().GetMethod('Summary', 36).Invoke($result, $null)
    } catch [System.Management.Automation.MethodInvocationException] {
        if ($_.Exception.InnerException -is [IO.IOException]) { return $null }
        throw
    }
}

function Send-TimingPrompts($guest, [bool] $resume = $false) {
    Start-Sleep -Milliseconds 1350
    foreach ($prompt in 1..(2+[int]$resume)) {
        [GopherSmokeKeyboard]::Press($guest.MainWindowHandle, 0x0D)
        Start-Sleep -Milliseconds 420
    }
}

function Find-EmulatorWindow($skip) {
    Get-Process x16emu -ErrorAction SilentlyContinue |
        Where-Object { $_.Id -notin $skip -and $_.MainWindowHandle -ne 0 } | Select-Object -First 1
}

function Check-SuitePair([int] $method, [string] $programName, [string] $targetLabel, [int] $expected, [string] $configMarker) {
    $access.SelectedIndex = $method
    Select-RunTarget 'TexElec'
    $diagnostic.SelectedItem = "$programName.PRG"
    Select-RunTarget $targetLabel
    $planned = $page.Controls.Find('GopherOutputPath', $true)[0].Text
    $prior = @(Read-ServerHistory).Count
    $existing = @(Get-Process x16emu -ErrorAction SilentlyContinue | ForEach-Object Id)
    $runButton.PerformClick()
    if ($programName -eq 'GTIMING') {
        for ($n = 0; $n -lt 2; $n++) {
            Wait-Parity { $null -ne (Find-EmulatorWindow $existing) } 120 'Timing emulator did not open.'
            $guest = Find-EmulatorWindow $existing
            $existing += $guest.Id
            Send-TimingPrompts $guest
        }
    }
    Wait-Parity { $runButton.Enabled -and @(Read-ServerHistory).Count -ge ($prior+2) } 185 "Pair did not finish for $programName."
    $result = $guestResults.Text
    $passes = [regex]::Matches($result, "(?m)^.*$expected/$expected shared passes").Count
    if ($passes -ne 2 -or $result -notmatch 'Shared case results match\.|Case \d+') {
        throw "Wrong shared result for $programName, $targetLabel. $result"
    }
    if ($method -eq 0 -and $programName -eq 'GCOMPARE' -and $result -notmatch '5/5 TexElec modem passes') {
        throw "Native TexElec modem regression. $result"
    }
    if ($targetLabel -like 'Both installed*' -and
        ($result -notmatch 'Guest TEXELEC SOCKETS' -or $result -notmatch 'Guest CALYPSO SOCKETS')) {
        throw "The journals did not identify both requested socket backends. $result"
    }
    if (![object]::ReferenceEquals($server, $serverField.GetValue($form))) { throw 'The listener changed during a pair.' }

    $newRuns = @(Read-ServerHistory | Select-Object -Skip $prior)
    if ($newRuns.Count -ne 2 -or $newRuns[0].Command.WorkingDirectory -eq $newRuns[1].Command.WorkingDirectory) {
        throw 'Comparison did not make exactly two route folders.'
    }
    foreach ($run in $newRuns) {
        $dir = $run.Command.WorkingDirectory
        $portableRoute = $run.NetworkAccess -eq 'Portable sockets'
        $isCalypso = $run.NetworkCard -eq 'Calypso'
        $prefix = if ($portableRoute) { if ($isCalypso) { 'S' } else { 'T' } } elseif ($isCalypso) { 'C' } else { '' }
        $journal = @{ GCOMPARE = 'COMPARE'; GTIMING = 'TIMING'; GDIAG = 'GDIAG' }[$programName]
        $expectedConfig = "$configMarker$boundEndpoint"
        if ((Split-Path $dir) -ne $planned -or !$run.Path.EndsWith("$programName.PRG") -or
            !(Test-Path (Join-Path $dir "$prefix$journal.LOG")) -or
            (Get-Content (Join-Path $dir 'FIXTURE.CFG') -Raw).Trim() -ne $expectedConfig -or
            !(Test-Path $run.GopherTranscript) -or
            ($portableRoute -and (Get-Content (Join-Path $dir 'CARD.CFG') -Raw) -ne $(if ($isCalypso) { 'C' } else { 'T' }))) {
            throw "Wrong planned folder, journal, or config for $programName in $dir."
        }
        if ($targetLabel -like 'Both installed*' -and ($run.Command.Arguments -notmatch ' -serialcard(?: |$)' -or
            $run.Command.Arguments -notmatch ' -calypsocard(?: |$)')) { throw 'Both emulator devices were not enabled.' }
        Test-HistoryOpenFolder $form $formType $tabs $dir
        $tabs.SelectedTab = $page
    }
    Close-TestEmulators
    Write-Host "$programName $targetLabel verified. $result"
}

function Check-TimingResume {
    $access.SelectedIndex = 1
    $diagnostic.SelectedItem = 'GTIMING.PRG'
    Select-RunTarget 'Calypso'
    $existing = @(Get-Process x16emu -ErrorAction SilentlyContinue | ForEach-Object Id)
    $runButton.PerformClick()
    Wait-Parity { $null -ne (Find-EmulatorWindow $existing) } 20 'Resume test emulator did not launch.'
    $guest = Find-EmulatorWindow $existing
    Send-TimingPrompts $guest
    $run = Read-ServerHistory | Select-Object -Last 1
    $folder = $run.Command.WorkingDirectory
    $file = Join-Path $folder 'STIMING.LOG'
    Wait-Parity { (Get-TimingJournalState $file) -match '^[1-9]/12' } 35 'The timing test did not checkpoint before interruption.'
    Stop-Process -Id $guest.Id
    if (!$guest.WaitForExit(5000)) { throw 'The interrupted timing emulator did not exit.' }
    Wait-Parity { $runButton.Enabled } 10 'The launcher did not release the interrupted timing run.'
    $before = [IO.File]::ReadAllBytes($file)
    (Find-Control $page 'Stop').PerformClick()

    Test-HistoryOpenFolder $form $formType $tabs $folder
    $list = $formType.GetField('historyList', 36).GetValue($form)
    ($list.ContextMenuStrip.Items | Where-Object Text -eq 'Run again' | Select-Object -First 1).PerformClick()
    Wait-Parity { $null -ne (Find-EmulatorWindow $existing) } 20 'History did not replay the saved folder.'
    $guest = Find-EmulatorWindow $existing
    Send-TimingPrompts $guest $true
    Wait-Parity { (Get-TimingJournalState $file) -match '^12/12' } 120 'History replay did not finish the same timing journal.'
    if (!$guest.HasExited) { Stop-Process -Id $guest.Id }
    if (!$guest.WaitForExit(5000)) { throw 'The replayed timing emulator did not exit.' }
    $after = [IO.File]::ReadAllBytes($file)
    $restored = $serverField.GetValue($form)
    $address = $restored.GetType().GetProperty('Endpoint', 36).GetValue($restored)
    if ($after.Length -le $before.Length -or [Convert]::ToBase64String($after, 0, $before.Length) -ne
        [Convert]::ToBase64String($before) -or $address.ToString() -ne $boundEndpoint.ToString()) {
        throw 'Replay changed the existing journal prefix or fixture endpoint.'
    }
    $tabs.SelectedTab = $page
    Close-TestEmulators
    Write-Host 'History restored the original listener endpoint and resumed STIMING.LOG to 12/12.'
}
