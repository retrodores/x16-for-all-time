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
    Need ($url.Width -ge $tab.ClientSize.Width * 0.75) "URL width $($url.Width), tab $($tab.ClientSize.Width)"
    $preset.SelectedIndex=4
    $startup.SelectedItem='Load and run'
    Need ($preview.Text -match 'conference.cgi/HELLO.PRG' -and $basic.Text -match 'LOAD"\$",10') 'Hello World preset failed.'
    $rom=F $form iecRom
    $page=$tab.TabPages[2]
    $visibleBottom=$page.PointToScreen([Drawing.Point]::new(0,$page.ClientSize.Height)).Y
    $romBottom=$rom.PointToScreen([Drawing.Point]::new(0,$rom.Height)).Y
    Need ($romBottom -le $visibleBottom) "Drive ROM is clipped at 988 x 700: $romBottom > $visibleBottom"
    Shot $form 'iec.png'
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
    Need ($confirm.Visible -and $confirm.Bottom -le $confirm.Parent.ClientSize.Height) 'Run footer is not accessible at reduced size.'
    $form.Size=[Drawing.Size]::new(988,700)
    [Windows.Forms.Application]::DoEvents()
    $form.GetType().GetMethod('Confirm',$flags).Invoke($form,$null)
    $saved=$form.Options
    Need ($saved.MeatloafUrl -ceq $custom -and $saved.ClockOverrideDraft -eq '12') 'Dormant values did not survive Save.'
} finally { $form.Dispose() }
Write-Host 'Interactive launch settings validation passed.'
