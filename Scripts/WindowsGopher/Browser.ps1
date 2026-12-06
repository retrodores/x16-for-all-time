# Loaded by the Windows smoke workflow after closing the earlier test emulators.
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
using System.Threading;

public static class GopherSmokeKeyboard {
    [DllImport("user32.dll")]
    static extern uint MapVirtualKey(uint code, uint mapType);
    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool PostMessage(IntPtr window, uint message, IntPtr key, IntPtr flags);

    public static void Press(IntPtr window, byte key) {
        int flags = 1 | ((int)MapVirtualKey(key, 0) << 16);
        if (key == 0x28) flags |= 1 << 24;
        if (!PostMessage(window, 0x100, (IntPtr)key, (IntPtr)flags))
            throw new InvalidOperationException("Could not post key down to X16Emu.");
        Thread.Sleep(45);
        if (!PostMessage(window, 0x101, (IntPtr)key, (IntPtr)(flags | unchecked((int)0xC0000000))))
            throw new InvalidOperationException("Could not post key up to X16Emu.");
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

function Send-GopherText([IntPtr] $window, [string] $value) {
    foreach ($character in $value.ToCharArray()) {
        $key = switch ($character) {
            '.' { 0xBE }
            '/' { 0xBF }
            default { [int][char]::ToUpperInvariant($character) }
        }
        [GopherSmokeKeyboard]::Press($window, $key)
    }
}

function Invoke-GopherBrowser($process, $directory, $endpoint, $offset) {
    $journal = Join-Path $directory 'GOPHER.LOG'
    Write-Host "Waiting for the browser at $directory, PID $($process.Id), offset $offset."
    $null = Wait-GopherJournal $journal 'MODEM INIT END' $offset
    $window = $process.MainWindowHandle
    Write-Host "Sending /lab to X16Emu window $window at $endpoint."

    Send-GopherText $window ($endpoint.Address.ToString())
    [GopherSmokeKeyboard]::Press($window, 0x0D)
    Start-Sleep -Milliseconds 300
    Send-GopherText $window ($endpoint.Port.ToString())
    [GopherSmokeKeyboard]::Press($window, 0x0D)
    Start-Sleep -Milliseconds 300
    Send-GopherText $window '/lab'
    [GopherSmokeKeyboard]::Press($window, 0x0D)
    $null = Wait-GopherJournal $journal 'selector=/lab[\s\S]+DRAW END / FETCH END status=0' $offset
    Write-Host 'Opened /lab.'

    [GopherSmokeKeyboard]::Press($window, 0x0D)
    $null = Wait-GopherJournal $journal 'RECEIVE END bytes=4476 .*\s+HANGUP END / PARSE BEGIN close=0\s+PREVIOUS PAGE RESTORED status=69' $offset
    [GopherSmokeKeyboard]::Press($window, 0x44)
    [GopherSmokeKeyboard]::Press($window, 0x28)
    [GopherSmokeKeyboard]::Press($window, 0x0D)
    [GopherSmokeKeyboard]::Press($window, 0x28)
    [GopherSmokeKeyboard]::Press($window, 0x0D)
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
