using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using static CommanderX16.MainForm;

namespace CommanderX16
{
    internal sealed class LaunchSettingsForm : Form
    {
        private readonly Settings settings;
        private readonly ProgramEntry program;
        private readonly string profileId;
        private readonly Emulator initialEmulator;
        private readonly TextBox name = Entry(), prgPath = Entry();
        private readonly CheckBox startDefaults = new CheckBox { Text = "Use Favorites defaults", AutoSize = true };
        private readonly TableLayoutPanel launchFields = Table();
        private readonly Profile savedOptions;
        private readonly bool editingStartDefaults;
        private readonly string runOncePath;
        private readonly string gifDirectory;
        private readonly string runOnceKitRoot;
        private readonly bool recalledRunOnce;
        private readonly string runOnceSettingsLabel;
        private readonly bool runningEmulator;
        private readonly string emuBootstrapPath;
        private readonly TextBox emuFolder = Entry();
        private readonly ComboBox meatloafStartup = Combo(Launch.MountOnly, Launch.LoadAndRun, Launch.ListDirectory, Launch.RunTerminal);
        private bool LaunchingNow => runOncePath != null || runningEmulator;
        public string EmuFolder => Path.GetFullPath(emuFolder.Text.Trim());
        public string RememberedEmuStartup => meatloafStartup.SelectedItem as string ?? Launch.MountOnly;
        public string EmuStartup => runningEmulator && PeripheralOptions.SupportsIec(Emulator) && meatloafEnabled.Checked
            ? RememberedEmuStartup : Launch.MountOnly;
        private readonly ComboBox builds = Combo(), profiles = ProfileCombo();
        private readonly Label overlayVersion = new Label { AutoSize = true, AccessibleName = "Detected serial/network overlay" };
        private readonly Button togglePreview = Button("Hide arguments");
        private readonly ComboBox cpu = OptionsFor(HardwareOptions.Cpu, HardwareOptions.CpuName);
        private readonly ComboBox mhz = OptionsFor(HardwareOptions.Clock,
            value => value + " MHz" + (value == "8" ? " (standard)" : ""));
        private readonly ComboBox ram = OptionsFor(HardwareOptions.Ram, value =>
            value == "512" ? "512 KiB (standard)" : value == "1024" ? "1 MiB" : value == "1536" ? "1.5 MiB" : "2 MiB");
        private readonly ComboBox scale = OptionsFor(HardwareOptions.Scale, value => value + "×");
        private readonly TextBox gif = Entry(), extra = Entry(), rom = Entry(), sd = Entry(), fs = Entry();
        private readonly TextBox advancedClock = Entry(), advancedRam = Entry();
        private readonly CheckBox advanced = new CheckBox { Text = "Use custom clock / RAM overrides", AutoSize = true };
        private readonly CheckBox fullscreen = new CheckBox { Text = "Fullscreen", AutoSize = true };
        private readonly CheckBox serialCard = new CheckBox
        {
            Text = "Enable serial card (-serialcard)", AutoSize = true
        };
        private readonly CheckBox calypsoCard = new CheckBox
        {
            Text = "Enable Calypso card (-calypsocard)", AutoSize = true
        };
        private readonly TextBox serialAddress = Entry(), serialBTarget = Entry(), hostDevice = Entry();
        private readonly ComboBox serialBMode = Combo("Off", "TCP", "Device");
        private readonly CheckBox legacySerial = new CheckBox {Text="Legacy serial HostFS (-serial)", AutoSize=true};
        private readonly CheckBox noHostFs = new CheckBox {Text="Disable HostFS", AutoSize=true};
        private readonly CheckBox iecEnabled = new CheckBox {Text="Attach Commodore drive", AutoSize=true};
        private readonly TextBox iecDevice = Entry(), iecRom = Entry(), iecImage = Entry(), iecWriteback = Entry(), iecTrace = Entry();
        private readonly ComboBox iecModel = Combo("1541", "1541-II");
        private readonly CheckBox writebackEnabled = new CheckBox {Text="Create writable D64 copy (2 MHz)", AutoSize=true};
        private readonly Label driveHint = new Label {AutoSize=true};
        private readonly Label writebackHint = new Label {AutoSize=true};
        private readonly Label meatloafHint = new Label {AutoSize=true};
        private readonly Label startupPreview = new Label {AutoSize=true};
        private readonly Button copyStartupBasic = new Button {Text="Copy BASIC", AutoSize=true};
        private string startupBasicForCopy;
        private readonly Label effective = new Label {AutoSize=true};
        private readonly ErrorProvider errors = new ErrorProvider {BlinkStyle=ErrorBlinkStyle.NeverBlink};
        private bool applyingPreset;
        private static readonly string[] PresetKeys = {"","conference","santa","guestbook","hello","x16files"};
        private readonly CheckBox meatloafEnabled = new CheckBox {Text="Native Meatloaf", AutoSize=true};
        private readonly TextBox meatloafDevice = Entry(), meatloafRoot = Entry(), meatloafUrl = Entry();
        private readonly ComboBox meatloafPreset = Combo("Custom / None", "Conference disk", "Santa’s Good List", "Christmas Guestbook", "Conference — Hello World", "X16FILES (ML:)");
        private readonly CheckBox meatloafNetwork=new CheckBox {Text="Network device (16)", AutoSize=true};
        private readonly CheckBox iecSrq=new CheckBox {Text="Enable SRQ", AutoSize=true};
        private readonly Button terminalPreset=new Button {Text="X16 terminal preset", AutoSize=true};
        private readonly CheckBox fastSerial=new CheckBox {Text="Fast serial: see firmware tab", AutoSize=true, Enabled=false};
        private readonly TextBox firmwareImage=new TextBox {Text="Use Meatloaf firmware tab (preview)", Enabled=false};
        private readonly CheckBox meatloafReadOnly = new CheckBox {Text="Read-only local files and HTTP", AutoSize=true};
        private readonly TableLayoutPanel iecDisk = Table(), meatloafFields = Table(), networkFields = Table();
        private readonly Label iecSupport = new Label {AutoSize=true};
        private readonly CheckBox autorun = new CheckBox { Text = "Run after loading", AutoSize = true };
        private readonly TableLayoutPanel hardware = Table(), hardwareOutput = Table(), advancedFields = Table();
        private readonly TextBox preview = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, WordWrap = true, ScrollBars = ScrollBars.Vertical };
        private readonly Button confirm;
        private Profile options;
        private bool loading;
        private bool preserveUnassignedOptions;
        private bool importingProgram;
        private string importedDirectory;

        public Emulator Emulator => builds.SelectedItem as Emulator;
        public Profile Options { get; private set; }
        public bool UseStartDefaults => program != null && startDefaults.Checked;
        public string EntryName => name.Text.Trim();
        public string ProgramPath => Path.GetFullPath(prgPath.Text.Trim());

        public LaunchSettingsForm(Settings settings, string title, Emulator selected, Profile savedOptions,
            ProgramEntry program = null, string profileName = null, string profileId = null, string clearAction = null,
            string runOncePath = null, bool recalledRunOnce = false, string gifDirectory = null, string runOnceKitRoot = null,
            string runOnceSettingsLabel = null, string runEmuFolder = null, string runEmuStartup = null,
            string emuBootstrapPath = null)
        {
            this.settings = settings;
            this.program = program;
            this.profileId = profileId;
            initialEmulator = selected;
            bool fixedBuild = profileName != null;
            this.runOncePath = runOncePath;
            this.gifDirectory = gifDirectory;
            this.runOnceKitRoot = runOnceKitRoot;
            this.recalledRunOnce = recalledRunOnce;
            this.runOnceSettingsLabel = runOnceSettingsLabel;
            runningEmulator = runEmuFolder != null;
            this.emuBootstrapPath = emuBootstrapPath;
            emuFolder.Text = runEmuFolder ?? "";
            meatloafStartup.SelectedItem = runEmuStartup ?? Launch.MountOnly;
            if (meatloafStartup.SelectedIndex < 0) meatloafStartup.SelectedIndex = 0;
            editingStartDefaults = program == null && !fixedBuild && !LaunchingNow;
            this.savedOptions = savedOptions;
            preserveUnassignedOptions = program != null && selected == null && savedOptions != null;
            Text = title;
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(980, 650);
            MaximizeBox = true;
            errors.ContainerControl = this;
            Disposed += (sender,args) => errors.Dispose();
            MinimizeBox = false;

            var body = Table();
            var columns = Table();
            var tables = new[] { body, launchFields, columns, hardware, hardwareOutput, advancedFields };
            foreach (var table in tables) table.SuspendLayout();
            body.Padding = new Padding(12,10,12,2);
            body.AutoSize = false;
            body.Dock = DockStyle.Fill;
            launchFields.AutoSize = false;
            launchFields.Dock = DockStyle.Fill;
            if (program != null || fixedBuild)
            {
                name.Text = program?.Name ?? profileName;
                AddRow(body, LaunchPair(program == null ? "Profile name" : "PRG name", name));
            }
            if (program != null)
            {
                prgPath.Text = program.Path ?? "";
                startDefaults.Checked = settings.UsesStartDefaults(program);
                AddRow(body, LaunchPair("Program file", prgPath, Button("Browse…", PickProgram)));
                Disposed += (sender, args) => Catalog.DiscardExtraction(importedDirectory);
                AddRow(body, LaunchPair("Configuration", startDefaults));
            }
            else if (runOncePath != null)
            {
                AddRow(body, LaunchPair("Program file", new TextBox { Text = runOncePath, ReadOnly = true }));
                AddRow(body, LaunchPair("Run folder", new TextBox { Text = Path.GetDirectoryName(runOncePath), ReadOnly = true }));
            }
            if (runningEmulator)
                AddRow(body, LaunchPair("Working folder", emuFolder, Button("Browse…", () => PickFolder(emuFolder))));
            AddRow(launchFields, LaunchPair("Emulator", builds));
            AddRow(launchFields, overlayVersion);
            WrapText(overlayVersion, launchFields);
            if (!fixedBuild)
                AddRow(launchFields, LaunchPair(editingStartDefaults ? "Load settings" : "Prefill from profile", profiles));
            AddRow(hardware, LaunchPair("CPU", cpu));
            AddRow(hardware, LaunchPair("Clock", mhz));
            AddRow(hardware, LaunchPair("Banked RAM", ram));
            AddRow(advancedFields, TwoFields(LaunchPair("Clock override (MHz)", advancedClock), LaunchPair("RAM override (KiB)", advancedRam)));
            AddRow(hardwareOutput, LaunchPair("Display scale", scale));
            AddRow(hardwareOutput, LaunchPair("Display", fullscreen));
            AddRow(hardwareOutput, LaunchPair("GIF output", gif, Button("Browse…", PickGif)));
            AddRow(hardwareOutput, LaunchPair("SD card image", sd));
            AddRow(hardwareOutput, LaunchPair("Host filesystem root", fs, Button("Browse…",()=>PickFolder(fs))));
            AddRow(hardwareOutput, noHostFs);
            AddRow(hardwareOutput, LaunchPair("System ROM", rom, Button("Browse…", PickRom)));
            if (!LaunchingNow) AddRow(hardwareOutput, autorun);
            columns.ColumnCount = 2;
            columns.RowCount = 1;
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 48));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 52));
            hardwareOutput.Margin = new Padding(12, 0, 0, 0);
            columns.Controls.Add(hardware, 0, 0);
            columns.Controls.Add(hardwareOutput, 1, 0);
            AdaptiveColumns(columns, hardware, hardwareOutput, 655);
            var tabs = new TabControl {Dock=DockStyle.Fill};
            AddTab(tabs, "System", columns);
            AddRow(networkFields, serialCard);
            AddRow(networkFields, calypsoCard);
            AddTab(tabs, "Network", networkFields);
            var iec = Table();
            AddRow(meatloafFields, Flow(meatloafEnabled,iecSupport));
            AddRow(meatloafFields, TwoFields(LaunchPair("Device (8–15)", meatloafDevice, Button("Find free ID",()=>PickFreeDevice(true))), LaunchPair("Preset",meatloafPreset)));
            meatloafUrl.AccessibleName = "Initial URL or ML: code";
            AddRow(meatloafFields, LaunchPair("Initial URL / ML: code", meatloafUrl));
            AddRow(meatloafFields, TwoFields(LaunchPair("On startup", meatloafStartup), meatloafReadOnly));
            AddRow(meatloafFields, LaunchPair("Local file root", meatloafRoot, Button("Browse…",()=>PickFolder(meatloafRoot))));
            AddRow(meatloafFields, Flow(meatloafNetwork, iecSrq, terminalPreset, meatloafHint));
            terminalPreset.Click += (sender,args) =>
            {
                meatloafEnabled.Checked=true;
                meatloafNetwork.Checked=true;
                iecSrq.Checked=true;
                meatloafStartup.SelectedItem=Launch.RunTerminal;
                UpdatePreview();
            };
            var mlTips=new ToolTip();
            Disposed += (sender,args)=>mlTips.Dispose();
            mlTips.SetToolTip(meatloafEnabled,"Native compatibility mode. Supports mounted directories, HTTP(S) and supported ML: short codes without ESP32 firmware.");
            mlTips.SetToolTip(meatloafUrl,"Enter an exact URL or ML: short code. A mounted directory stays mounted after a relative or one-off absolute LOAD. Use the DOS command channel (CD:) to change directories.");
            mlTips.SetToolTip(meatloafStartup,"Mount only opens BASIC. List directory issues LOAD with the selected device, then LIST. Load and run loads a program URL or program code and runs it. Choose the action explicitly.");
            mlTips.SetToolTip(meatloafNetwork,"Enables separate IEC device 16 for TCP, basic Telnet and connected UDP. Socket sends are allowed even with read-only file and HTTP settings.");
            mlTips.SetToolTip(iecSrq,"IEC service-request interrupt on VIA1 CB1. Allows data arrival notifications; it does not enable 1571 burst mode.");
            mlTips.SetToolTip(terminalPreset,"Enable device 16 and SRQ, then launch the bundled X16 terminal. Existing URL and other device settings are preserved.");
            AddRow(iec, meatloafFields);
            var diskHeader=Table();
            diskHeader.ColumnCount=3;
            diskHeader.RowCount=1;
            diskHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,23));
            diskHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,47));
            diskHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,30));
            iecEnabled.Anchor=AnchorStyles.Left;
            diskHeader.Controls.Add(iecEnabled,0,0);
            diskHeader.Controls.Add(LaunchPair("Device (8–11)", iecDevice, Button("Find free ID",()=>PickFreeDevice(false))),1,0);
            var modelPair=LaunchPair("Model",iecModel);
            modelPair.ColumnStyles[0].Width=60;
            diskHeader.Controls.Add(modelPair,2,0);
            AddRow(iecDisk,diskHeader);
            AddRow(iecDisk, LaunchPair("D64 image", iecImage, Button("Browse…",()=>PickFile(iecImage,"D64 images (*.d64)|*.d64"))));
            AddRow(iecDisk, LaunchPair("Drive DOS ROM", iecRom, Button("Browse…",()=>PickFile(iecRom,"ROM images (*.rom;*.bin)|*.rom;*.bin|All files (*.*)|*.*"))));
            AddRow(iecDisk,driveHint);
            AddRow(iec, iecDisk);
            AddTab(tabs, "IEC", iec);

            var advancedPage=Table();
            AddRow(advancedPage, advanced);
            AddRow(advancedPage, advancedFields);
            AddRow(advancedPage, TwoFields(LaunchPair("Serial address (hex)", serialAddress), LaunchPair("Serial port B", serialBMode)));
            AddRow(advancedPage, LaunchPair("TCP or COM endpoint", serialBTarget));
            AddRow(advancedPage, TwoFields(LaunchPair("HostFS device (8–31)", hostDevice), legacySerial));
            AddRow(advancedPage, TwoFields(writebackEnabled, LaunchPair("New D64 copy", iecWriteback, Button("Browse…",()=>PickOutput(iecWriteback,"D64 images (*.d64)|*.d64")))));
            AddRow(advancedPage, writebackHint);
            AddRow(advancedPage, LaunchPair("New IEC trace CSV", iecTrace, Button("Browse…",()=>PickOutput(iecTrace,"CSV files (*.csv)|*.csv"))));
            firmwareImage.AccessibleName="Actual firmware is separate from native launch settings";
            fastSerial.AccessibleName="Fast serial is only in the firmware preview tab";
            AddRow(advancedPage, TwoFields(LaunchPair("Firmware backend",firmwareImage),fastSerial));
            AddRow(advancedPage, LaunchPair("Extra arguments", extra));
            AddTab(tabs,"Advanced",advancedPage);
            AddRow(launchFields,tabs,SizeType.Percent,100);
            AddRow(body, launchFields, SizeType.Percent, 100);
            AddRow(body,effective);
            WrapText(effective,body);
            WrapText(iecSupport,iec);
            WrapText(meatloafHint,meatloafFields);
            WrapText(startupPreview,body);
            WrapText(writebackHint,advancedPage);
            WrapText(driveHint,iecDisk);
            var commandLabel=new Label { Text = program == null && !LaunchingNow ? "Arguments preview" : "Command preview", AutoSize = true };
            startupPreview.Margin=new Padding(18,3,3,3);
            copyStartupBasic.AccessibleName="Copy BASIC startup commands";
            copyStartupBasic.Visible=runningEmulator;
            copyStartupBasic.Enabled=false;
            copyStartupBasic.Click += (sender,args) =>
            {
                if (!string.IsNullOrEmpty(startupBasicForCopy))
                {
                    try { Clipboard.SetText(startupBasicForCopy.Replace("\n","\r\n")); }
                    catch (Exception error) { LauncherDialogs.Message(this,error.Message,"Copy BASIC"); }
                }
            };
            var copyArgs=Button("Copy arguments", () =>
            {
                try { if (!string.IsNullOrEmpty(preview.Text)) Clipboard.SetText(overlayVersion.Text + Environment.NewLine + "Executable: " + (Emulator?.Exe ?? "(none)") + Environment.NewLine + preview.Text); }
                catch (Exception error) { LauncherDialogs.Message(this,error.Message,"Copy arguments"); }
            });
            AddRow(body, Flow(commandLabel,togglePreview,copyArgs,copyStartupBasic));
            AddRow(body,startupPreview);
            AddRow(body, preview, SizeType.Absolute, 52);
            var previewRow = body.RowStyles[body.RowCount-1];
            togglePreview.AccessibleName = "Show or hide command preview";
            togglePreview.Click += (sender,args) =>
            {
                preview.Visible = !preview.Visible;
                previewRow.Height = preview.Visible ? 52 * DeviceDpi / 96f : 0;
                togglePreview.Text = preview.Visible ? "Hide arguments" : "Show arguments";
                body.PerformLayout();
            };

            var cancel = Button("Cancel");
            cancel.DialogResult = DialogResult.Cancel;
            confirm = Button(LaunchingNow ? "Run" : "Save", Confirm);
            var actions = clearAction == null ? Flow(confirm, cancel)
                : Flow(confirm, Button(clearAction, () => DialogResult = DialogResult.Abort), cancel);
            var layout = Table();
            layout.AutoSize = false;
            layout.Dock = DockStyle.Fill;
            actions.Padding = new Padding(12, 4, 12, 8);
            AddRow(layout, body, SizeType.Percent, 100);
            AddRow(layout, actions);
            Controls.Add(layout);
            var area = Screen.FromControl(this).WorkingArea;
            MinimumSize = new Size(Math.Min(720,area.Width),Math.Min(540,area.Height));
            Size = new Size(Math.Min(Width,area.Width),Math.Min(Height,area.Height));
            Shown += (sender,args) =>
            {
                var screen=Screen.FromControl(this).WorkingArea;
                float dpi=DeviceDpi/96f;
                if(settings.LaunchDialogWidth>0 && settings.LaunchDialogHeight>0)
                    Size=new Size(Math.Max(MinimumSize.Width,Math.Min(screen.Width,(int)(settings.LaunchDialogWidth*dpi))),
                        Math.Max(MinimumSize.Height,Math.Min(screen.Height,(int)(settings.LaunchDialogHeight*dpi))));
                Left=Math.Max(screen.Left,Math.Min(Left,screen.Right-Width));
                Top=Math.Max(screen.Top,Math.Min(Top,screen.Bottom-Height));
            };
            AcceptButton = confirm;
            CancelButton = cancel;

            emuFolder.TextChanged += (sender, args) => UpdatePreview();
            meatloafStartup.SelectedIndexChanged += (sender, args) => UpdatePreview();
            name.TextChanged += (sender, args) => UpdatePreview();
            prgPath.TextChanged += (sender, args) => UpdatePreview();
            startDefaults.CheckedChanged += (sender, args) =>
            {
                launchFields.Enabled = !UseStartDefaults;
                UpdatePreview();
            };
            launchFields.Enabled = !UseStartDefaults;

            var available = settings.Emulators.Where(emulator => !LaunchingNow || File.Exists(emulator.Exe)).ToList();
            if (runOnceSettingsLabel != null && selected != null)
            {
                int recorded = available.FindIndex(emulator => emulator.Id == selected.Id);
                if (recorded >= 0) available[recorded] = selected;
                else available.Insert(0, selected);
            }
            builds.Items.AddRange(available.ToArray());
            builds.Enabled = !fixedBuild;
            int index = available.FindIndex(emulator => emulator.Id == selected?.Id);
            if (index >= 0) builds.SelectedIndex = index;
            builds.SelectedIndexChanged += (sender, args) => LoadBuild();
            profiles.SelectedIndexChanged += (sender, args) =>
            {
                if (loading || profiles.SelectedIndex < 0) return;
                LoadOptions(Profile.Snapshot(((ProfileChoice)profiles.SelectedItem).Source, Emulator));
            };
            foreach (var box in new[] { cpu, scale, ram, mhz, serialBMode, iecModel })
                box.SelectedIndexChanged += (sender, args) => UpdatePreview();
            foreach (var box in new[] { gif, extra, rom, sd, fs, advancedClock, advancedRam, serialAddress, serialBTarget, hostDevice, iecDevice, iecRom, iecImage, iecWriteback, iecTrace, meatloafDevice, meatloafRoot, meatloafUrl })
                box.TextChanged += (sender, args) => UpdatePreview();
            meatloafPreset.SelectedIndexChanged += (sender,args) => { if(!loading) ApplyMeatloafPreset(); };
            meatloafDevice.TextChanged += (sender,args) => { if(!loading && meatloafPreset.SelectedIndex>0) ApplyMeatloafPreset(); };
            meatloafUrl.TextChanged += (sender,args) =>
            {
                if (!loading && !applyingPreset && meatloafPreset.SelectedIndex != 0)
                    meatloafPreset.SelectedIndex = 0;
            };
            foreach (var box in new[] { fullscreen, autorun, serialCard, calypsoCard, legacySerial, noHostFs, iecEnabled, meatloafEnabled, meatloafReadOnly, meatloafNetwork, iecSrq, writebackEnabled })
                box.CheckedChanged += (sender, args) => UpdatePreview();
            advanced.CheckedChanged += (sender, args) =>
            {
                UpdatePreview();
            };
            if (savedOptions != null || fixedBuild)
            {
                RefreshProfiles();
                LoadOptions(Profile.Snapshot(savedOptions, selected));
            }
            else
                LoadBuild();
            foreach (var table in tables.Reverse()) table.ResumeLayout(false);
        }

        private static TableLayoutPanel LaunchPair(string label, Control field, params Control[] actions)
        {
            var pair = MainForm.Pair(label, field, actions);
            pair.ColumnStyles[0].SizeType = SizeType.AutoSize;
            return pair;
        }

        private static void AdaptiveColumns(TableLayoutPanel row, Control left, Control right, int threshold)
        {
            bool stacked = false;
            bool arranging = false;
            void Reflow()
            {
                if (arranging || row.ClientSize.Width <= 0) return;
                bool next = row.ClientSize.Width < threshold * row.DeviceDpi / 96f;
                if (next == stacked) return;
                arranging = true;
                row.SuspendLayout();
                try
                {
                    stacked = next;
                    row.Controls.Remove(right);
                    row.ColumnStyles.Clear();
                    row.RowStyles.Clear();
                    row.ColumnCount = next ? 1 : 2;
                    row.RowCount = next ? 2 : 1;
                    row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, next ? 100 : 50));
                    if (!next) row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
                    row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    if (next) row.RowStyles.Add(new RowStyle(SizeType.AutoSize));
                    row.Controls.Add(right, next ? 0 : 1, next ? 1 : 0);
                }
                finally { row.ResumeLayout(true); arranging = false; }
            }
            row.SizeChanged += (sender, args) => Reflow();
            row.HandleCreated += (sender, args) => Reflow();
        }

        private static TableLayoutPanel TwoFields(Control left, Control right)
        {
            var row=Table();
            row.ColumnCount=2;
            row.RowCount=1;
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            row.ColumnStyles.Add(new ColumnStyle(SizeType.Percent,50));
            row.Controls.Add(left,0,0);
            row.Controls.Add(right,1,0);
            AdaptiveColumns(row, left, right, 660);
            return row;
        }

        private static void AddTab(TabControl tabs,string label,Control content)
        {
            var page=new TabPage(label) {AutoScroll=true,Padding=new Padding(8)};
            page.Controls.Add(content);
            tabs.TabPages.Add(page);
        }
        private void UpdatePeripheralControls()
        {
            overlayVersion.Text = SerialNetworkOverlay.Describe(Emulator);
            bool supported=PeripheralOptions.SupportsIec(Emulator);
            bool upstream=Emulator?.UpstreamOptions==true;
            bool disk=supported && iecEnabled.Checked, meat=supported && meatloafEnabled.Checked;
            iecSupport.Text=!supported ? "IEC / Meatloaf requires a verified overlay with standard options enabled." :
                legacySerial.Checked ? "Legacy serial HostFS is enabled in Advanced. Turn it off to attach native IEC devices." :
                "IEC devices share a bus. Each active device needs its own number.";
            legacySerial.Enabled=upstream && (!disk && !meat || legacySerial.Checked);
            legacySerial.Text=(disk || meat) && !legacySerial.Checked ? "Legacy serial HostFS (disable native IEC first)" : "Legacy serial HostFS (-serial)";
            iecEnabled.Enabled=supported && (!legacySerial.Checked || disk);
            meatloafEnabled.Enabled=supported && (!legacySerial.Checked || meat);
            foreach(var field in new Control[]{iecDevice,iecModel,iecRom,iecImage})
                field.Parent.Enabled=disk;
            foreach(var field in new Control[]{meatloafDevice,meatloafRoot,meatloafUrl,meatloafPreset})
                field.Parent.Enabled=meat;
            bool networkSupport=PeripheralOptions.SupportsMeatloafNetwork(Emulator);
            meatloafNetwork.Enabled=meat && networkSupport;
            iecSrq.Enabled=(meat||disk) && networkSupport;
            terminalPreset.Enabled=meat && networkSupport && runningEmulator && !legacySerial.Checked;
            meatloafReadOnly.Enabled=meat;
            meatloafStartup.Parent.Enabled=meat && runningEmulator;
            meatloafHint.Text=!supported ? "Unavailable for this emulator." :
                !networkSupport ? "ML: / device 16 / SRQ need a newer overlay." :
                !meat ? "Settings retained." :
                !runningEmulator ? "Terminal startup in Emu only." : "SRQ signals incoming data.";
            string clock=advanced.Checked && advancedClock.Text.Trim().Length>0 ? advancedClock.Text.Trim() : Value(mhz);
            driveHint.Text = !disk ? "Attach a drive to use a D64." : writebackEnabled.Checked ? "Writable copy configured in Advanced." : "Read-only D64. Configure a new writable copy in Advanced." ;
            writebackEnabled.Enabled=disk && (clock=="2" || writebackEnabled.Checked);
            iecWriteback.Parent.Enabled=disk && clock=="2" && writebackEnabled.Checked;
            writebackHint.Text=!disk ? "Attach a Commodore drive to configure writeback." :
                clock!="2" ? "Writeback requires 2 MHz. Change the clock or turn off writeback." :
                "A new D64 is saved on normal emulator exit. The original stays unchanged.";
            iecTrace.Parent.Enabled=disk||meat;
            advanced.Enabled=upstream;
            advancedFields.Enabled=upstream && advanced.Checked;
            serialAddress.Parent.Enabled=serialCard.Enabled && serialCard.Checked;
            bool portB=serialCard.Enabled && serialCard.Checked &&
                (Emulator.SerialOverlayVersion=="0.4.0" || Emulator.SupportsIec);
            serialBMode.Parent.Enabled=portB;
            serialBTarget.Parent.Enabled=portB && serialBMode.SelectedIndex>0;
            noHostFs.Enabled=upstream;
            hostDevice.Parent.Enabled=upstream && !noHostFs.Checked;
            fs.Parent.Enabled=upstream && !noHostFs.Checked &&
                (IsPrgLaunch || string.IsNullOrWhiteSpace(sd.Text) || !string.IsNullOrWhiteSpace(hostDevice.Text));
        }

        private void PickFreeDevice(bool meat)
        {
            try
            {
                ReadOptions();
                var candidate = Profile.CopyOptions(options,Emulator);
                if (meat) candidate.MeatloafEnabled=false; else candidate.IecEnabled=false;
                bool prg = IsPrgLaunch;
                var occupied=PeripheralOptions.DeviceMap(Emulator,candidate,prg);
                int chosen = Enumerable.Range(8,meat?8:4).Where(id => !occupied.ContainsKey(id) &&
                    (!prg || id!=PeripheralOptions.HostId(candidate))).DefaultIfEmpty(-1).First();
                if(chosen<0) throw new InvalidOperationException("No free device in this range. Move or disable another device.");
                (meat?meatloafDevice:iecDevice).Text=chosen.ToString();
            }
            catch(Exception error) { LauncherDialogs.Message(this,error.Message,"IEC device selection"); }
        }
        private bool IsPrgLaunch => !runningEmulator &&
            (runOncePath != null || program != null) && !Launch.IsBasicProgram(runOncePath ?? prgPath.Text);

        private void ApplyMeatloafPreset()
        {
            int index=meatloafPreset.SelectedIndex;
            if(index<1) return;
            applyingPreset=true;
            try { meatloafUrl.Text=PresetUrl(index,meatloafDevice.Text); }
            finally { applyingPreset=false; }
        }
        private static string PresetUrl(int index,string device)
        {
            if(index<1 || index>=PresetKeys.Length) return null;
            if(index==5) return "ML:X16FILES";
            string[] apps={"","conference","santa","guestbook","conference"};
            string url="http://89.40.31.51/cgi-bin/x16/meatloaf/"+apps[index]+".cgi";
            if(index==4) url+="/HELLO.PRG";
            if((index==2 || index==3) && int.TryParse(device,out int unit) && unit>=8 && unit<=15 && unit!=10)
                url+="?unit="+unit;
            return url;
        }
        private void PickFolder(TextBox box)
        {
            using(var dialog=new FolderBrowserDialog())
            {
                if(Directory.Exists(box.Text)) dialog.SelectedPath=box.Text;
                if(dialog.ShowDialog(this)==DialogResult.OK) box.Text=dialog.SelectedPath;
            }
        }
        private void PickFile(TextBox box,string filter)
        {
            using(var dialog=new OpenFileDialog{Filter=filter})
                if(dialog.ShowDialog(this)==DialogResult.OK) box.Text=dialog.FileName;
        }
        private void PickOutput(TextBox box,string filter)
        {
            using(var dialog=new SaveFileDialog{Filter=filter,OverwritePrompt=false})
                if(dialog.ShowDialog(this)==DialogResult.OK) box.Text=dialog.FileName;
        }

        private void LoadBuild()
        {
            RefreshProfiles(preferDefault: !((editingStartDefaults || LaunchingNow) && HasSavedSettings));
            if (preserveUnassignedOptions && Emulator != null)
            {
                preserveUnassignedOptions = false;
                LoadOptions(Profile.Snapshot(options, Emulator));
                return;
            }
            LoadOptions(Profile.Snapshot(((ProfileChoice)profiles.SelectedItem).Source, Emulator));
        }

        private bool HasSavedSettings => savedOptions != null && Emulator?.Id == initialEmulator?.Id;
        private string SavedSettingsLabel => runOnceSettingsLabel ?? (runOncePath != null ? (recalledRunOnce ? "Last Run once settings" : "Favorites launch settings") :
            editingStartDefaults ? "Saved Favorites settings" : "Saved settings");
        private string BuiltInSettingsLabel => editingStartDefaults ? "Built-in emulator defaults" : "Emulator defaults";

        private void RefreshProfiles(bool preferDefault = false)
        {
            var emulator = Emulator;
            var currentDefault = settings.DefaultProfile(emulator);
            var choices = new List<ProfileChoice>();
            if (HasSavedSettings) choices.Add(new ProfileChoice(SavedSettingsLabel, savedOptions));
            var defaultChoice = currentDefault == null
                ? new ProfileChoice(BuiltInSettingsLabel)
                : new ProfileChoice(editingStartDefaults ? currentDefault.Name + " (emulator preset)" : currentDefault.Name,
                    currentDefault);
            choices.Add(defaultChoice);
            if (currentDefault != null) choices.Add(new ProfileChoice(BuiltInSettingsLabel));
            if (emulator != null)
            {
                choices.AddRange(settings.Profiles.Where(profile => profile.EmulatorId == emulator.Id && profile != currentDefault)
                    .Select(profile => new ProfileChoice(profile.Name, profile)));
                if (!editingStartDefaults)
                    choices.AddRange(settings.Profiles.Where(profile => profile.EmulatorId == null && profile.DetachedFrom != null)
                        .Select(profile => new ProfileChoice(profile.ToString(), profile)));
            }

            // Compare editable launch values so duplicate history entries don't crowd the picker.
            var groups = choices.GroupBy(choice =>
            {
                var snapshot = Profile.Snapshot(choice.Source, emulator);
                var serial = snapshot.EnableSerialCard;
                var address = snapshot.SerialCardAddress;
                string arguments = snapshot.Extra.Trim();
                if (emulator?.SupportsSerialCard == true)
                {
                    serial = serial != false;
                    arguments = Launch.RemoveSerialCardOption(arguments, out var suppliedAddress);
                    address = suppliedAddress ?? address;
                }
                var calypso = snapshot.EnableCalypsoCard;
                if (emulator?.SupportsCalypsoCard == true)
                {
                    arguments = Launch.RemoveCalypsoCardOption(arguments, out var suppliedCalypso);
                    calypso = calypso ?? suppliedCalypso;
                }
                return (snapshot.Cpu, snapshot.Mhz, snapshot.Ram, snapshot.Scale, LaunchingNow || snapshot.AutoRun, snapshot.Fullscreen,
                    snapshot.Gif?.Trim() ?? "", snapshot.Rom.Trim(), snapshot.SdCard?.Trim() ?? "",
                    snapshot.FsRoot?.Trim() ?? "", arguments, serial, address, calypso,
                    snapshot.SerialPortBMode, snapshot.SerialPortBTarget, snapshot.LegacySerial, snapshot.DisableHostFs, snapshot.HostFsDevice,
                    snapshot.IecEnabled, snapshot.IecDevice, snapshot.IecModel, snapshot.IecRom, snapshot.IecImage, snapshot.IecWriteback,
                    snapshot.IecTrace, snapshot.EnableIecWriteback, snapshot.UseHardwareOverrides, snapshot.ClockOverrideDraft, snapshot.RamOverrideDraft, snapshot.StandardMhz, snapshot.StandardRam, snapshot.MeatloafPreset, snapshot.MeatloafEnabled, snapshot.MeatloafDevice, snapshot.MeatloafRoot, snapshot.MeatloafUrl, snapshot.MeatloafReadOnly, snapshot.MeatloafNetwork, snapshot.IecSrq);
            })
                .OrderByDescending(group => group.Contains(defaultChoice))
                .ThenBy(group => group.Key.Cpu == "-c02" ? 0 : group.Key.Cpu == "-c816" ? 1 : 2)
                .ThenByDescending(group => int.TryParse(group.Key.Mhz, out int mhz) ? mhz : 0)
                .ThenByDescending(group => int.TryParse(group.Key.Ram, out int ram) ? ram : 0)
                .ToArray();

            loading = true;
            profiles.Items.Clear();
            var labels = new HashSet<string>(StringComparer.CurrentCultureIgnoreCase);
            foreach (var group in groups)
            {
                var choice = group.Contains(defaultChoice) ? defaultChoice : group.First();
                string label = choice.Label;
                for (int number = 2; !labels.Add(label); number++)
                    label = $"{choice.Label} ({number})";
                profiles.Items.Add(new ProfileChoice(label, choice.Source));
            }
            var initialChoice = preferDefault ? defaultChoice : choices[0];
            profiles.SelectedIndex = Array.FindIndex(groups, group => group.Contains(initialChoice));
            profiles.Enabled = emulator != null;
            hardware.Enabled = hardwareOutput.Enabled = emulator?.UpstreamOptions ?? (program != null);
            loading = false;
        }

        private sealed class ProfileChoice
        {
            public readonly string Label;
            public readonly Profile Source;

            public ProfileChoice(string label, Profile source = null)
            {
                Label = label;
                Source = source;
            }

            public override string ToString() => Label;
        }

        private sealed class Choice
        {
            public string Value;
            public string Label;
            public override string ToString() => Label;
        }

        private static ComboBox OptionsFor(string[] values, Func<string, string> label)
        {
            var box = Combo("Emulator default");
            box.Items.AddRange(values.Select(value => new Choice { Value = value, Label = label(value) }).ToArray());
            return box;
        }

        private static string Value(ComboBox box) => (box.SelectedItem as Choice)?.Value;
        private static void SelectValue(ComboBox box, string value)
        {
            var index = Array.FindIndex(box.Items.Cast<object>().ToArray(), item => item is Choice choice && choice.Value == value);
            box.SelectedIndex = Math.Max(0, index);
        }

        private void LoadOptions(Profile source)
        {
            options = source;
            loading = true;
            SelectValue(cpu, source.Cpu);
            SelectValue(mhz, source.StandardMhz ?? source.Mhz);
            SelectValue(ram, source.StandardRam ?? source.Ram);
            SelectValue(scale, source.Scale);
            advancedClock.Text = source.ClockOverrideDraft ?? (HardwareOptions.Clock.Contains(source.Mhz) ? "" : source.Mhz ?? "");
            advancedRam.Text = source.RamOverrideDraft ?? (HardwareOptions.Ram.Contains(source.Ram) ? "" : source.Ram ?? "");
            advanced.Checked = source.UseHardwareOverrides ?? HardwareOptions.NeedsAdvanced(source);
            autorun.Checked = source.AutoRun;
            fullscreen.Checked = source.Fullscreen;
            gif.Text = source.Gif ?? "";
            serialCard.Enabled = Emulator?.SupportsSerialCard == true;
            serialCard.Checked = Emulator?.SupportsSerialCard == true && source.EnableSerialCard != false;
            extra.Text = source.Extra ?? "";
            if (Emulator?.SupportsSerialCard == true && source.EnableSerialCard != false)
            {
                extra.Text = Launch.RemoveSerialCardOption(source.Extra, out var address);
                options.SerialCardAddress = address ?? source.SerialCardAddress;
            }
            calypsoCard.Enabled = Emulator?.SupportsCalypsoCard == true;
            calypsoCard.Checked = false;
            if (Emulator?.SupportsCalypsoCard == true && source.EnableCalypsoCard != false)
            {
                extra.Text = Launch.RemoveCalypsoCardOption(extra.Text, out var suppliedCalypso);
                calypsoCard.Checked = source.EnableCalypsoCard ?? suppliedCalypso;
            }
            if (serialCard.Checked && (Emulator?.SerialOverlayVersion=="0.4.0" || Emulator?.SupportsIec==true))
            {
                try
                {
                    extra.Text=Launch.RemovePortBOptions(extra.Text,out var suppliedMode,out var suppliedTarget);
                    source.SerialPortBMode=suppliedMode ?? source.SerialPortBMode;
                    source.SerialPortBTarget=suppliedTarget ?? source.SerialPortBTarget;
                }
                catch(InvalidOperationException) { /* Keep invalid legacy arguments visible for correction. */ }
            }
            serialAddress.Text = source.SerialCardAddress ?? "";
            serialBMode.SelectedIndex = source.SerialPortBMode == "TCP" ? 1 : source.SerialPortBMode == "Device" ? 2 : 0;
            serialBTarget.Text = source.SerialPortBTarget ?? "";
            hostDevice.Text=source.HostFsDevice ?? "";
            noHostFs.Checked=source.DisableHostFs;
            legacySerial.Checked=source.LegacySerial;
            iecEnabled.Checked=source.IecEnabled;
            iecDevice.Text=source.IecDevice ?? "9";
            iecModel.SelectedIndex=source.IecModel=="1541-II"?1:0;
            iecRom.Text=source.IecRom ?? "";
            iecImage.Text=source.IecImage ?? "";
            iecWriteback.Text=source.IecWriteback ?? "";
            writebackEnabled.Checked=PeripheralOptions.WritebackEnabled(source);
            iecTrace.Text=source.IecTrace ?? "";
            meatloafEnabled.Checked=source.MeatloafEnabled;
            meatloafDevice.Text=source.MeatloafDevice ?? "10";
            meatloafRoot.Text=source.MeatloafRoot ?? "";
            meatloafUrl.Text=source.MeatloafUrl ?? "";
            meatloafReadOnly.Checked=source.MeatloafReadOnly;
            meatloafNetwork.Checked=source.MeatloafNetwork;
            iecSrq.Checked=source.IecSrq;
            int presetIndex=Array.IndexOf(PresetKeys,source.MeatloafPreset);
            meatloafPreset.SelectedIndex=presetIndex>0 && PresetUrl(presetIndex,meatloafDevice.Text)==meatloafUrl.Text ? presetIndex : 0;
            rom.Text = source.Rom ?? "";
            sd.Text = source.SdCard ?? "";
            fs.Text = source.FsRoot ?? "";
            loading = false;
            UpdatePreview();
        }

        private async void PickProgram()
        {
            if (importingProgram) return;
            string path = LauncherDialogs.PickProgram(this);
            if (path != null) await SelectProgramFile(path);
        }

        private async Task SelectProgramFile(string path)
        {
            string extracted = null;
            try
            {
                if (string.Equals(Path.GetExtension(path), ".zip", StringComparison.OrdinalIgnoreCase))
                {
                    importingProgram = true;
                    UseWaitCursor = true;
                    effective.Text = "Extracting ZIP…";
                    confirm.Enabled = false;
                    preview.Text = "Extracting ZIP…";
                    extracted = Path.Combine(SettingsStore.Home, "LocalPrograms", Guid.NewGuid().ToString("N"));
                    string[] candidates = await Task.Run(() => Catalog.ExtractCandidates(path, extracted, null, includeBasic: true));
                    if (IsDisposed) return;
                    int selected = candidates.Length == 1 ? 0 :
                        LauncherDialogs.SelectItem(this, "Choose the startup program", candidates);
                    if (selected < 0) return;
                    path = Path.Combine(extracted, candidates[selected]);
                }

                if (!IsImportedProgram(path))
                {
                    Catalog.DiscardExtraction(importedDirectory);
                    importedDirectory = extracted;
                    extracted = null;
                }
                prgPath.Text = path;
                if (EntryName.Length == 0) name.Text = Path.GetFileNameWithoutExtension(path);
            }
            catch (Exception error)
            {
                if (!IsDisposed) LauncherDialogs.Message(this, error.Message, "Add program");
            }
            finally
            {
                Catalog.DiscardExtraction(extracted);
                importingProgram = false;
                if (!IsDisposed) { UseWaitCursor = false; UpdatePreview(); }
            }
        }

        internal void KeepImportedProgram()
        {
            if (IsImportedProgram(ProgramPath)) importedDirectory = null;
        }

        private bool IsImportedProgram(string path) =>
            importedDirectory != null &&
            path.StartsWith(importedDirectory + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private void PickRom()
        {
            using (var dialog = new OpenFileDialog { Filter = "ROM images (*.bin;*.rom)|*.bin;*.rom|All files (*.*)|*.*" })
                if (dialog.ShowDialog(this) == DialogResult.OK) rom.Text = dialog.FileName;
        }

        private void PickGif()
        {
            using (var dialog = new SaveFileDialog
            {
                Filter = "GIF recording (*.gif)|*.gif", DefaultExt = "gif",
                InitialDirectory = runningEmulator ? emuFolder.Text : gifDirectory ?? Path.GetDirectoryName(runOncePath ?? program?.Path) ?? "",
                OverwritePrompt = false
            })
                if (dialog.ShowDialog(this) == DialogResult.OK) gif.Text = dialog.FileName;
        }

        private void ReadOptions()
        {
            options.Cpu = Value(cpu);
            options.UseHardwareOverrides = advanced.Checked;
            options.ClockOverrideDraft = advancedClock.Text.Trim();
            options.RamOverrideDraft = advancedRam.Text.Trim();
            options.StandardMhz = Value(mhz) ?? "";
            options.StandardRam = Value(ram) ?? "";
            options.Mhz = advanced.Checked && advancedClock.Text.Trim().Length != 0
                ? advancedClock.Text.Trim() : Value(mhz);
            options.Ram = advanced.Checked && advancedRam.Text.Trim().Length != 0
                ? advancedRam.Text.Trim() : Value(ram);
            options.Scale = Value(scale);
            options.AutoRun = !runningEmulator && (runOncePath != null || autorun.Checked);
            options.Fullscreen = fullscreen.Checked;
            options.Gif = gif.Text.Trim();
            options.Extra = extra.Text.Trim();
            if (serialCard.Enabled)
            {
                options.EnableSerialCard = serialCard.Checked;
                options.SerialCardAddress = serialAddress.Text.Trim();
                options.SerialPortBMode = serialBMode.SelectedItem as string;
                options.SerialPortBTarget = serialBTarget.Text.Trim();
            }
            if (calypsoCard.Enabled)
            {
                options.EnableCalypsoCard = calypsoCard.Checked;
            }
            options.Rom = rom.Text.Trim();
            options.SdCard = sd.Text.Trim();
            options.FsRoot = fs.Text.Trim();
            if (Emulator?.UpstreamOptions == true)
            {
                options.LegacySerial=legacySerial.Checked;
                options.DisableHostFs=noHostFs.Checked;
                options.HostFsDevice=hostDevice.Text.Trim();
            }
            if (PeripheralOptions.SupportsIec(Emulator))
            {
                options.IecEnabled=iecEnabled.Checked;
                options.IecDevice=iecDevice.Text.Trim();
                options.IecModel=iecModel.SelectedItem as string;
                options.IecRom=iecRom.Text.Trim();
                options.IecImage=iecImage.Text.Trim();
                options.IecWriteback=iecWriteback.Text.Trim();
                options.EnableIecWriteback=writebackEnabled.Checked;
                options.IecTrace=iecTrace.Text.Trim();
                options.MeatloafEnabled=meatloafEnabled.Checked;
                options.MeatloafDevice=meatloafDevice.Text.Trim();
                options.MeatloafRoot=meatloafRoot.Text.Trim();
                options.MeatloafUrl=meatloafUrl.Text.Trim();
                options.MeatloafPreset=meatloafPreset.SelectedIndex>0 ? PresetKeys[meatloafPreset.SelectedIndex] : null;
                options.MeatloafReadOnly=meatloafReadOnly.Checked;
                options.MeatloafNetwork=meatloafNetwork.Checked;
                options.IecSrq=iecSrq.Checked;
            }
        }

        private void UpdatePreview()
        {
            if (loading || importingProgram) return;
            confirm.Enabled = false;
            errors.Clear();
            startupPreview.Text=runningEmulator ? "Startup BASIC: none (mount only)" : "";
            startupBasicForCopy=null;
            copyStartupBasic.Enabled=false;
            UpdatePeripheralControls();
            try
            {
                ReadOptions();
                var effectiveOptions=options;
                var effectiveEmulator=UseStartDefaults ? settings.ResolveLaunch(null,out effectiveOptions) : Emulator;
                effective.Text = effectiveEmulator == null ? "Choose an emulator." :
                    (effectiveOptions.Cpu == null ? "Default CPU" : HardwareOptions.CpuName(effectiveOptions.Cpu)) + " · " +
                    (effectiveOptions.Mhz == null ? "Default clock" : effectiveOptions.Mhz + " MHz") + " · " +
                    (effectiveOptions.Ram == null ? "Default RAM" : effectiveOptions.Ram + " KiB") + " · " +
                    PeripheralOptions.DescribeDevices(effectiveEmulator, effectiveOptions, IsPrgLaunch || (runningEmulator && EmuStartup==Launch.RunTerminal));
                if (runningEmulator)
                {
                    var request = Launch.PrepareEmulator(Emulator, options, emuFolder.Text, EmuStartup, emuBootstrapPath, false);
                    preview.Text = CommandPreview(request);
                    string script = Launch.MeatloafStartupScript(Emulator, options, EmuStartup);
                    if (EmuStartup==Launch.RunTerminal) startupPreview.Text="Startup: bundled PTERM-X16.PRG";
                    else if (script != null)
                    {
                        startupPreview.Text="Startup BASIC: " + script.Trim().Replace("\n", " then ");
                        startupBasicForCopy=script;
                    }
                    else if (PeripheralOptions.SupportsIec(Emulator) && options.MeatloafEnabled)
                    {
                        int unit=PeripheralOptions.Id(options.MeatloafDevice,10,15,"Meatloaf");
                        if (!string.IsNullOrWhiteSpace(options.MeatloafUrl) || !string.IsNullOrWhiteSpace(options.MeatloafRoot))
                        {
                            startupBasicForCopy="LOAD\"$\","+unit+"\n";
                            startupPreview.Text="Mount only: "+startupBasicForCopy.Trim()+" then LIST (directory) or RUN (program).";
                        }
                        else startupPreview.Text="BASIC ready; Meatloaf device "+unit+" has no initial location.";
                    }
                    copyStartupBasic.Enabled=startupBasicForCopy!=null;
                    preview.SelectionStart=0;
                    preview.ScrollToCaret();
                }
                else if (runOncePath != null)
                    preview.Text = CommandPreview(Launch.Prepare(Emulator, options, runOncePath, false, runOnceKitRoot, gifDirectory));
                else if (program != null)
                {
                    if (string.IsNullOrWhiteSpace(prgPath.Text) ||
                        !Launch.IsProgramFile(ProgramPath))
                        throw new InvalidOperationException("Choose a .prg or .bas file.");
                    if (EntryName.Length == 0) throw new InvalidOperationException("Enter a PRG name.");
                    var launchOptions = options;
                    var emulator = UseStartDefaults ? settings.ResolveLaunch(null, out launchOptions) : Emulator;
                    preview.Text = emulator == null
                        ? (UseStartDefaults ? "Set an emulator in Favorites defaults before launching." :
                            "Settings can be saved. Choose an emulator before launching.")
                        : CommandPreview(Launch.Prepare(emulator, launchOptions, ProgramPath, false,
                            Same(program.Path, ProgramPath) ? program.SdKitRoot : null));
                }
                else
                {
                    string args = Launch.OptionArguments(Emulator, options);
                    string autoRun = options.AutoRun ? "-run" : "";
                    string display = (autoRun + " " + args).Trim();
                    preview.Text = display.Length == 0 ? "Emulator defaults" : display;
                }
                confirm.Enabled = true;
            }
            catch (Exception error)
            {
                effective.Text = error.Message;
                if(runningEmulator) startupPreview.Text="Startup unavailable until configuration is valid." ;
                startupBasicForCopy=null;
                copyStartupBasic.Enabled=false;
                preview.Text = error.Message;
                string message=error.Message;
                if(message.Contains("Device") || message.Contains("device IDs"))
                {
                    if(iecEnabled.Checked && iecDevice.Enabled) errors.SetError(iecDevice,message);
                    if(meatloafEnabled.Checked && meatloafDevice.Enabled) errors.SetError(meatloafDevice,message);
                    if(hostDevice.Enabled && message.Contains("HostFS")) errors.SetError(hostDevice,message);
                }
                if(message.Contains("2 MHz") || message.Contains("writeback")) errors.SetError(writebackEnabled,message);
                if(message.Contains("Extra arguments") || message.Contains("extra argument")) errors.SetError(extra,message);
                if(message.Contains("HTTP(S) URL") || message.Contains("ML:") || message.Contains("initial URL")) errors.SetError(meatloafUrl,message);
                if(message.Contains("device 16") || message.Contains("Device 16") || message.Contains("terminal requires")) errors.SetError(meatloafNetwork,message);
                if(message.Contains("PRG autoload")) errors.SetError(noHostFs,message);
            }
        }

        private void Confirm()
        {
            UpdatePreview();
            if (!confirm.Enabled) return;
            if (program != null && settings.HasProgramName(EntryName, program.Id))
            {
                LauncherDialogs.Message(this, "This name is already in Favorites. Add a version or another distinguishing detail.", Text);
                name.Focus();
                name.SelectAll();
                return;
            }
            if (!LaunchingNow && program == null && !builds.Enabled && (EntryName.Length == 0 || settings.Profiles.Any(profile =>
                profile.Id != profileId && profile.EmulatorId == Emulator.Id && Same(profile.Name, EntryName))))
            {
                LauncherDialogs.Message(this, EntryName.Length == 0 ? "Enter a profile name." :
                    "That profile name is already in use for this emulator.", Text);
                name.Focus();
                return;
            }
            Options = options;
            settings.LaunchDialogWidth=(int)(Width*96f/DeviceDpi);
            settings.LaunchDialogHeight=(int)(Height*96f/DeviceDpi);
            DialogResult = DialogResult.OK;
        }
    }
}
