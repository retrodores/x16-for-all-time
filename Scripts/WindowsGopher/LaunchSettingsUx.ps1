param([string]$AssemblyPath,[string]$Output)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing
$a=[Reflection.Assembly]::LoadFrom((Resolve-Path $AssemblyPath))
$flags=[Reflection.BindingFlags]'Instance,Public,NonPublic'
$eType=$a.GetType('CommanderX16.Emulator',$true)
$pType=$a.GetType('CommanderX16.Profile',$true)
$sType=$a.GetType('CommanderX16.Settings',$true)
$fType=$a.GetType('CommanderX16.LaunchSettingsForm',$true)
$settings=[Activator]::CreateInstance($sType,$true)
$emu=[Activator]::CreateInstance($eType,$true)
function F($obj,$name) { return ,($obj.GetType().GetField($name,$flags).GetValue($obj)) }
function Put($obj,$name,$value) { $obj.GetType().GetField($name,$flags).SetValue($obj,$value) }
function Need($condition,$message) { if (!$condition) { throw $message } }
$null=New-Item -ItemType Directory -Force $Output
$exe=Join-Path $Output 'fixture-x16emu.exe'
[IO.File]::WriteAllText($exe,'preview only')
Put $emu Exe $exe
Put $emu Name 'R49 verified overlay'
Put $emu UpstreamOptions $true
Put $emu SerialOverlayVersion '0.5.0'
(F $settings Emulators).Add($emu)
$settings.EnsureDefaultProfiles()
$ctor=$fType.GetConstructor([type[]]@($sType,[string],$eType,$pType,$a.GetType('CommanderX16.ProgramEntry'),[string],[string],[string],[string],[bool],[string],[string],[string],[string],[string],[string]))
function Open-Dialog($build,$profile) {
    $source = if ($null -ne $profile) { $profile.PSObject.BaseObject } else { $null }
    $ctor.Invoke([object[]]@($settings.PSObject.BaseObject,[string]'Emu only',$build.PSObject.BaseObject,$source,$null,$null,$null,$null,$null,$false,$null,$null,$null,[string]$Output,[string]'Mount only',[string](Join-Path $Output 'startup.bas')))
}
function Shot($form,$name) {
    $bitmap=[Drawing.Bitmap]::new($form.Width,$form.Height)
    try {
        $form.DrawToBitmap($bitmap,[Drawing.Rectangle]::new(0,0,$bitmap.Width,$bitmap.Height))
        $bitmap.Save((Join-Path $Output $name),[Drawing.Imaging.ImageFormat]::Png)
    } finally { $bitmap.Dispose() }
}
$form=Open-Dialog $emu $null
try {
    $form.Show()
    $form.Size=[Drawing.Size]::new(988,700)
    [Windows.Forms.Application]::DoEvents()
    $enabled=F $form meatloafEnabled
    $url=F $form meatloafUrl
    $unit=F $form meatloafDevice
    $preset=F $form meatloafPreset
    $startup=F $form meatloafStartup
    $confirm=F $form confirm
    $preview=F $form preview
    $basic=F $form startupPreview
    $tab=$enabled
    while($tab -and $tab.GetType().Name -ne 'TabControl') {$tab=$tab.Parent}
    Need ($null -ne $tab) 'Missing launch tabs.'
    Need ((($tab.TabPages | ForEach-Object Text) -join '|') -eq 'System|Network|IEC|Advanced') 'Incorrect tabs.'
    $tab.SelectedIndex=2
    [Windows.Forms.Application]::DoEvents()
    Need $enabled.Checked 'Fresh Meatloaf must be enabled.'
    $net=F $form meatloafNetwork
    $srq=F $form iecSrq
    Need ($net.Visible -and !$net.Enabled -and $srq.Visible -and !$srq.Enabled) 'Old overlay must show new IEC controls disabled.'
    Need ($url.Width -ge $tab.ClientSize.Width * 0.75) "URL width $($url.Width), tab $($tab.ClientSize.Width)"
    $preset.SelectedIndex=4
    $startup.SelectedItem='Load and run'
    Need ($preview.Text -match 'conference.cgi/HELLO.PRG' -and $basic.Text -match 'LOAD"\$",10') 'Hello World preset failed.'
    $rom=F $form iecRom
    $page=$tab.TabPages[2]
    $visibleBottom=$page.PointToScreen([Drawing.Point]::new(0,$page.ClientSize.Height)).Y
    $romBottom=$rom.PointToScreen([Drawing.Point]::new(0,$rom.Height)).Y
    function Dump($c,$depth=0){
        if (!$c.Visible) {return}
        Write-Host ((' '*$depth)+$c.GetType().Name+" pos=$($c.Location) size=$($c.Size) text="+($c.Text -replace "\r?\n"," ").Substring(0,[Math]::Min(65,($c.Text -replace "\r?\n"," ").Length)))
        if($c.GetType().Name -eq 'TableLayoutPanel'){Write-Host ((' '*$depth)+" rows: "+($c.GetRowHeights() -join ','))}
        foreach($child in $c.Controls){Dump $child ($depth+1)}
    }
    Dump $form
    Shot $form 'iec-diagnostic.png'
    Need ($romBottom -le $visibleBottom) "Drive ROM is clipped at 988 x 700: $romBottom > $visibleBottom"
    Shot $form 'iec.png'
    $largeHeight=$tab.Height
    $toggle=F $form togglePreview
    $toggle.PerformClick()
    [Windows.Forms.Application]::DoEvents()
    Need (!$preview.Visible -and $tab.Height -gt $largeHeight+20) 'Hiding arguments failed to give space back to tabs.'
    $toggle.PerformClick()
    [Windows.Forms.Application]::DoEvents()
    Need ($preview.Visible) 'Arguments did not restore.'
    foreach($i in 0,1){$tab.SelectedIndex=$i;[Windows.Forms.Application]::DoEvents();Shot $form ("tab-"+$i+".png")}
    $tab.SelectedIndex=2
    $unit.Text='8'
    Need (!$confirm.Enabled) 'Device 8 conflict not rejected.'
    Shot $form 'iec-conflict.png'
    $unit.Text='10'
    $custom='http://example.test/Mixed/Long/Hello.PRG?Query=CaseSensitive'
    $url.Text=$custom
    $unit.Text='12'
    Need ($url.Text -ceq $custom -and $preset.SelectedIndex -eq 0) 'Custom URL altered.'
    $enabled.Checked=$false
    Need ($url.Visible -and !$url.Enabled -and $url.Text -ceq $custom) 'Dormant URL hidden or lost.'
    Need ($startup.SelectedItem -eq 'Load and run' -and $preview.Text -notmatch '-meatloaf|-bas ') 'Disabled startup leaked into invocation.'
    $enabled.Checked=$true
    Need ($basic.Text -match 'LOAD"\$",12') 'Startup was not restored.'
    $tab.SelectedIndex=3
    [Windows.Forms.Application]::DoEvents()
    $clock=F $form advancedClock
    Need ($clock.Visible -and !$clock.Enabled) 'Clock override must remain visible and disabled.'
    $adv=F $form advanced
    $adv.Checked=$true
    $clock.Text='12'
    $adv.Checked=$false
    Need ($clock.Visible -and !$clock.Enabled -and $clock.Text -eq '12') 'Inactive override was lost.'
    Shot $form 'advanced.png'
    $tab.SelectedIndex=2
    $form.Size=[Drawing.Size]::new(760,540)
    [Windows.Forms.Application]::DoEvents()
    Need ($tab.Height -gt 200 -and $tab.Height -lt $largeHeight) "Tab allocation did not resize: $($tab.Height), $largeHeight"
    Shot $form 'iec-compact.png'
    Need ($confirm.Visible -and $confirm.Bottom -le $confirm.Parent.ClientSize.Height) 'Run footer is not accessible at reduced size.'
    $form.Size=[Drawing.Size]::new(988,700)
    [Windows.Forms.Application]::DoEvents()
    $form.GetType().GetMethod('Confirm',$flags).Invoke($form,$null)
    $saved=$form.Options
    Need ($saved.MeatloafUrl -ceq $custom -and $saved.ClockOverrideDraft -eq '12') 'Dormant values did not survive Save.'
} finally { $form.Dispose() }
Write-Host 'Interactive launch settings validation passed.'

# Verify the new controls on a fixture identifying the new capability level.
Put $emu SerialOverlayVersion '0.6.0-preview.3'
$form=Open-Dialog $emu $null
try {
    $form.Show()
    $form.Size=[Drawing.Size]::new(988,700)
    [Windows.Forms.Application]::DoEvents()
    $enabled=F $form meatloafEnabled
    $net=F $form meatloafNetwork
    $srq=F $form iecSrq
    $preset=F $form terminalPreset
    $url=F $form meatloafUrl
    $confirm=F $form confirm
    $preview=F $form preview
    $startup=F $form meatloafStartup
    $tab=$enabled
    while($tab -and $tab.GetType().Name -ne 'TabControl') {$tab=$tab.Parent}
    $tab.SelectedIndex=2
    [Windows.Forms.Application]::DoEvents()
    Need ($net.Enabled -and $srq.Enabled -and $preset.Enabled -and !$srq.Checked) 'New supported controls missing or SRQ unexpectedly on.'
    $url.Text='ML:X16FILES'
    $basic=F $form startupPreview
    $copyBasic=F $form copyStartupBasic
    Need ($copyBasic.Visible -and $copyBasic.Enabled -and $basic.Text -match 'LOAD"\$",10 then LIST') 'Mounted directory lacks actionable BASIC help.'
    Need ((F $form startupBasicForCopy) -ceq ('LOAD"$",10' + "`n")) 'Wrong mount-only BASIC command.'
    $unit=F $form meatloafDevice
    $unit.Text='12'
    Need ($basic.Text -match 'LOAD"\$",12' -and (F $form startupBasicForCopy) -ceq ('LOAD"$",12' + "`n")) 'BASIC help did not follow device reassignment.'
    $unit.Text='10'
    $startup.SelectedItem='List directory'
    Need ($copyBasic.Enabled -and (F $form startupBasicForCopy) -ceq ('LOAD"$",10' + "`nLIST`n")) 'Directory bootstrap copy does not match the preview.'
    $startup.SelectedItem='Mount only'
    $unit.Text='8'
    Need (!$copyBasic.Enabled -and !$confirm.Enabled) 'Invalid device leaves BASIC copy enabled.'
    $unit.Text='10'
    Need $copyBasic.Enabled 'BASIC copy not restored after resolution.'
    $preset.PerformClick()
    Need (!$copyBasic.Enabled) 'Terminal preset unexpectedly offered BASIC commands.'
    Need ($net.Checked -and $srq.Checked -and $startup.SelectedItem -eq 'Run X16 terminal') 'Terminal preset did not enable its requirements.'
    Need ($url.Text -ceq 'ML:X16FILES') 'Terminal preset overwrote mounted location.'
    Need ($preview.Text -match '-prg .*PTERM-X16.PRG' -and $preview.Text -match '-meatloaf-network' -and $preview.Text -match '-iec-srq') 'Terminal preview missing options.'
    Shot $form 'iec-network-terminal.png'
    $hostId=F $form hostDevice
    $hostId.Text='16'
    Need (!$confirm.Enabled) 'Network device collision not rejected.'
    $hostId.Text=''
    $enabled.Checked=$false
    Need ($net.Visible -and !$net.Enabled -and $net.Checked -and $srq.Visible -and !$srq.Enabled -and $srq.Checked) 'Dormant network preferences not retained.'
    Need ($preview.Text -notmatch '-meatloaf-network|-iec-srq|-prg') 'Dormant network options leaked.'
    $enabled.Checked=$true
    $srq.Checked=$false
    Need ($preview.Text -match '-meatloaf-network' -and $preview.Text -notmatch '-iec-srq') 'Polling fallback cannot be selected.'
    $tab.SelectedIndex=3
    [Windows.Forms.Application]::DoEvents()
    $firmware=F $form firmwareImage
    $fast=F $form fastSerial
    Need ($firmware.Visible -and !$firmware.Enabled -and $fast.Visible -and !$fast.Enabled) 'Unimplemented advanced controls are not visibly disabled.'
    Shot $form 'advanced-firmware.png'
} finally { $form.Dispose() }
Write-Host 'Meatloaf network, terminal, visibility and conflict UX checks passed.'

$activityType=$a.GetType('CommanderX16.ActivityBar',$true)
$activity=[Activator]::CreateInstance($activityType,$true)
try {
    $set=$activityType.GetMethod('Set',$flags)
    $busy=$activityType.GetProperty('IsBusy',$flags)
    $label=$activityType.GetProperty('ActivityText',$flags)
    Need (!$busy.GetValue($activity)) 'Activity should start idle.'
    $set.Invoke($activity,@('Loading profile…'))
    Need ($busy.GetValue($activity) -and $label.GetValue($activity) -eq 'Loading profile…') 'Activity text did not update.'
    $set.Invoke($activity,@($null))
    Need (!$busy.GetValue($activity) -and $label.GetValue($activity) -eq 'Ready') 'Activity did not return to Ready.'
} finally {$activity.Dispose()}
