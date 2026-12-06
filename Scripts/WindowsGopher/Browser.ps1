# Loaded by the Windows smoke workflow after closing the earlier test emulators.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Threading;

public static class GopherSmokeKeyboard {
    [DllImport("user32.dll")]
    static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")]
    static extern void keybd_event(byte key, byte scan, int flags, UIntPtr extra);

    public static void Press(byte key) {
        byte scan = (byte)MapVirtualKey(key, 0);
        int extended = key == 0x28 ? 1 : 0;
        keybd_event(key, scan, extended, UIntPtr.Zero);
        Thread.Sleep(45);
        keybd_event(key, scan, extended | 2, UIntPtr.Zero);
        Thread.Sleep(85);
    }
}
'@

function Wait-GopherJournal($file, $pattern, $offset = 0) {
    $deadline = [DateTime]::UtcNow.AddSeconds(20)
    do {
        [Windows.Forms.Application]::DoEvents()
        if (Test-Path -LiteralPath $file) {
            $journal = Get-Content -LiteralPath $file -Raw -ErrorAction SilentlyContinue
            if ($journal.Length -gt $offset -and $journal.Substring($offset) -match $pattern) { return $journal }
        }
        Start-Sleep -Milliseconds 100
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Missing '$pattern' in $file.`n$journal"
}

function Send-GopherText([string] $value) {
    foreach ($character in $value.ToCharArray()) {
        $key = switch ($character) {
            '.' { 0xBE }
            '/' { 0xBF }
            default { [int][char]::ToUpperInvariant($character) }
        }
        [GopherSmokeKeyboard]::Press($key)
    }
}

function Invoke-GopherBrowser($process, $directory, $endpoint, $offset) {
    $journal = Join-Path $directory 'GOPHER.LOG'
    $null = Wait-GopherJournal $journal 'MODEM INIT END' $offset
    $shell = New-Object -ComObject WScript.Shell
    if (!$shell.AppActivate([int]$process.Id)) { throw 'Could not activate the X16Emu browser window.' }
    Start-Sleep -Milliseconds 200

    Send-GopherText ($endpoint.Address.ToString())
    [GopherSmokeKeyboard]::Press(0x0D)
    Start-Sleep -Milliseconds 300
    Send-GopherText ($endpoint.Port.ToString())
    [GopherSmokeKeyboard]::Press(0x0D)
    Start-Sleep -Milliseconds 300
    Send-GopherText '/lab'
    [GopherSmokeKeyboard]::Press(0x0D)
    $null = Wait-GopherJournal $journal 'selector=/lab[\s\S]+DRAW END / FETCH END status=0' $offset

    [GopherSmokeKeyboard]::Press(0x0D)
    $null = Wait-GopherJournal $journal 'RECEIVE END bytes=4476 .*\s+HANGUP END / PARSE BEGIN close=0\s+PREVIOUS PAGE RESTORED status=69' $offset
    [GopherSmokeKeyboard]::Press(0x44)
    [GopherSmokeKeyboard]::Press(0x28)
    [GopherSmokeKeyboard]::Press(0x0D)
    [GopherSmokeKeyboard]::Press(0x28)
    [GopherSmokeKeyboard]::Press(0x0D)
    $null = Wait-GopherJournal $journal 'DIAGNOSTIC endpoint=[^\r\n]+bytes=4476 result=69 dot=0[^\r\n]+selector=/cut' $offset
    $null = Wait-GopherJournal $journal 'DIAGNOSTIC DISPLAYED endpoint=[^\r\n]+selector=/lab' $offset
    Write-Host "Verified /lab, /cut, restored menu and Diagnostics report in $directory."
}

function Test-HistoryOpenFolder($form, $formType, $tabs, $directory) {
    $list = $formType.GetField('historyList', 36).GetValue($form)
    $tabs.SelectedTab = @($tabs.TabPages | Where-Object Text -eq 'History')[0]
    [Windows.Forms.Application]::DoEvents()
    $row = $list.Items | Where-Object {
        $entry = $_.Tag
        $entry.GetType().GetField('Command').GetValue($entry).WorkingDirectory -eq $directory
    } | Select-Object -First 1
    if (!$row) { throw "History entry missing for $directory." }
    $row.Selected = $true
    $item = $list.ContextMenuStrip.Items | Where-Object Text -eq 'Open run folder' | Select-Object -First 1
    if (!$item) { throw 'History has no Open run folder command.' }

    $shell = New-Object -ComObject Shell.Application
    $item.PerformClick()
    $deadline = [DateTime]::UtcNow.AddSeconds(10)
    do {
        [Windows.Forms.Application]::DoEvents()
        foreach ($window in $shell.Windows()) {
            if ($window.LocationURL -and ([uri]$window.LocationURL).LocalPath -eq $directory) {
                $window.Quit()
                return
            }
        }
        Start-Sleep -Milliseconds 150
    } while ([DateTime]::UtcNow -lt $deadline)
    throw "Explorer did not open the History folder $directory."
}
