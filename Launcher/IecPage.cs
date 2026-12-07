using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CommanderX16
{
    internal sealed partial class MainForm
    {
        private Action<RunHistoryEntry, string> openSavedIecDisk;
        private Func<Request, RunHistoryEntry, Action<string, string>> showIecRun;

        private void BuildIecPage(TabPage page)
        {
            var body = PageBody(page);
            ComboBox Picker(params object[] items)
            {
                var picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
                picker.Items.AddRange(items);
                if (items.Length != 0) picker.SelectedIndex = 0;
                return picker;
            }

            string Browse(string title, string filter, string current)
            {
                using (var dialog = new OpenFileDialog { Title = title, Filter = filter, FileName = current })
                    return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
            }

            var builds = Picker();
            var profiles = Picker();
            var model = Picker("1541", "1541-II");
            var unit = Picker(8, 9, 10, 11);
            unit.SelectedItem = 9;
            var clock = Picker(HardwareOptions.Clock.Cast<object>().ToArray());
            var rom = new TextBox { ReadOnly = true };
            var image = new TextBox { ReadOnly = true };
            var destination = new TextBox { ReadOnly = true };
            var summary = new Label { AutoSize = true };
            var setup = new Label { AutoSize = true };
            var map = new Label { AutoSize = true };
            var serial = new CheckBox { AutoSize = true, Text = "TexElec Serial" };
            var calypso = new CheckBox { AutoSize = true, Text = "Calypso" };
            var mode = Picker("Open disk read-only", "Save changes in a new D64");
            var trace = new CheckBox { AutoSize = true, Text = "Record IEC bus trace" };
            var launch = Button("Start X16 with this disk");
            var commands = new Label { AutoSize = true };
            var open = Button("Open folder");
            var continueDisk = Button("Continue with this disk…");
            var useNine = Button("Use device 9", () => unit.SelectedItem = 9);
            var message = new Label { AutoSize = true };
            bool updating = false;
            bool startingDisk = false;
            Request lastRun = null;
            RunHistoryEntry lastEntry = null;
            string lastSavedDisk = null;

            Emulator Build() => builds.SelectedItem as Emulator;
            Profile Saved() => profiles.SelectedItem as Profile;
            bool OriginalModel() => model.SelectedIndex == 0;
            Profile Options()
            {
                var options = Profile.CopyOptions(Saved(), Build());
                options.Mhz = (string)clock.SelectedItem;
                options.EnableSerialCard = serial.Checked;
                options.EnableCalypsoCard = calypso.Checked;
                return options;
            }

            IecRun Disk() => new IecRun
            {
                Model = (string)model.SelectedItem, Unit = (int)unit.SelectedItem,
                DriveRom = rom.Text, Image = image.Text, Writeback = mode.SelectedIndex == 1, Trace = trace.Checked
            };

            void RefreshDisk()
            {
                if (updating) return;
                rom.Text = (OriginalModel() ? Saved()?.Drive1541Rom : Saved()?.Drive1541IIRom) ?? "";
                summary.Text = $"{model.SelectedItem} · Device {unit.SelectedItem} · {clock.SelectedItem} MHz";
                if (clock.SelectedIndex == 0) summary.Text += " (tested for reading and writing)";
                commands.Text = $"In BASIC, wait for the drive to start. Type LOAD\"$\",{unit.SelectedItem} then LIST to see the disk directory.";
                useNine.Visible = false;
                map.Text = "";
                setup.Text = Build() == null
                    ? "Set up an IEC-capable R49 emulator in Drive settings."
                    : Saved() == null
                        ? "Choose an emulator profile in Drive settings."
                        : IecRun.DriveRomProblem(rom.Text, (string)model.SelectedItem) ?? "";
                if (setup.Text.Length == 0)
                    setup.Text = image.Text.Length == 0 ? "Choose a D64 disk image." : IecRun.ImageProblem(image.Text) ?? "";
                launch.Enabled = !startingDisk && setup.Text.Length == 0;
                if (Build() == null) return;
                var disk = Disk();
                string arguments = null;
                try
                {
                    arguments = Launch.OptionArguments(Build(), Options());
                    map.Text = disk.DescribeDevices(arguments);
                }
                catch (InvalidOperationException error)
                {
                    map.Text = error.Message;
                    launch.Enabled = false;
                    if (arguments == null || disk.Unit == 9) return;
                    disk.Unit = 9;
                    try { disk.DescribeDevices(arguments); useNine.Visible = true; }
                    catch (InvalidOperationException) { }
                }
            }

            void BindProfiles(string preferred, bool restoreCards)
            {
                var build = Build();
                var available = store.Data.Profiles.Where(p => build != null && p.EmulatorId == build.Id).ToArray();
                updating = true;
                profiles.Items.Clear();
                profiles.Items.AddRange(available);
                profiles.SelectedItem = available.FirstOrDefault(p => p.Id == (preferred ?? build?.DefaultProfileId)) ??
                    available.FirstOrDefault();
                updating = false;
                if (restoreCards || Saved()?.Id != preferred) LoadCards();
                RefreshDisk();
            }

            void LoadCards()
            {
                var selected = Saved();
                var extra = selected?.Extra ?? Build()?.Extra;
                updating = true;
                serial.Checked = Build() != null && selected?.EnableSerialCard != false;
                calypso.Checked = Build() != null && (selected?.EnableCalypsoCard ?? Launch.HasExtraOption(extra, "-calypsocard"));
                updating = false;
            }

            void BindBuilds(string preferredBuild = null, string preferredProfile = null)
            {
                string previousBuild = Build()?.Id;
                string previousProfile = Saved()?.Id;
                var available = store.Data.Emulators.Where(e => e.SupportsIec && e.UpstreamOptions && File.Exists(e.Exe)).ToArray();
                updating = true;
                builds.Items.Clear();
                builds.Items.AddRange(available);
                builds.SelectedItem = available.FirstOrDefault(e => e.Id == (preferredBuild ?? previousBuild)) ?? available.FirstOrDefault();
                updating = false;
                string profile = preferredProfile ?? (Build()?.Id == previousBuild ? previousProfile : null);
                BindProfiles(profile, Build()?.Id != previousBuild || (preferredProfile != null && preferredProfile != previousProfile));
            }

            var browseRom = Button("Choose drive ROM…", () => Attempt(() =>
            {
                string id = Saved()?.Id;
                if (id == null) throw new InvalidOperationException("Choose an IEC emulator profile first.");
                string path = Browse("Choose a 1541 drive ROM", "Drive ROM (*.rom;*.bin)|*.rom;*.bin|All files (*.*)|*.*", rom.Text);
                if (path == null) return;
                string problem = IecRun.DriveRomProblem(path, (string)model.SelectedItem);
                if (problem != null) throw new InvalidOperationException(problem);
                store.Save(data =>
                {
                    var profile = data.Profiles.Single(p => p.Id == id);
                    if (OriginalModel()) profile.Drive1541Rom = path;
                    else profile.Drive1541IIRom = path;
                });
                BindBuilds();
            }));

            var advanced = Table();
            advanced.Padding = new Padding(12);
            var emulatorSetup = new Label { AutoSize = true, Text = "For first-time setup, unpack the Windows IEC build and place the matching stock R49 X16 system rom.bin next to x16emu.exe. The floppy drive uses its own 16 KiB ROM, which you choose below." };
            AddRow(advanced, emulatorSetup);
            WrapText(emulatorSetup, advanced);
            AddRow(advanced, Flow(Button("Get Windows IEC build…", () => Attempt(() =>
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "https://github.com/oodler577/x16-emulator/actions/runs/47760197797/artifacts/16033677634")
                    { UseShellExecute = true }))),
                Button("Register emulator…", () => { EditEmulator(null); BindBuilds(); })));
            AddRow(advanced, Pair("Emulator", builds));
            AddRow(advanced, Pair("Profile", profiles));
            AddRow(advanced, Pair("Drive model", model));
            AddRow(advanced, Pair("Drive ROM", rom, browseRom));
            AddRow(advanced, Pair("Device number", unit));
            AddRow(advanced, Pair("Clock (MHz)", clock));
            AddRow(advanced, Flow(serial, calypso, trace));
            var settings = Button("Drive settings…", () =>
            {
                using (var dialog = new Form { Text = "IEC drive settings", ClientSize = new Size(650, 380),
                    Font = Font, AutoScaleMode = AutoScaleMode.Dpi, ShowInTaskbar = false,
                    StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false })
                {
                    var done = Button("Done");
                    done.DialogResult = DialogResult.OK;
                    dialog.AcceptButton = dialog.CancelButton = done;
                    AddConfigurationContent(dialog, advanced, Flow(done));
                    try { LauncherDialogs.Show(dialog, this); }
                    finally { advanced.Parent.Controls.Remove(advanced); }
                }
                RefreshDisk();
            });
            page.Disposed += (sender, args) => advanced.Dispose();

            AddRow(body, Pair("D64 disk image", image, Button("Choose a D64…", () =>
            {
                string path = Browse("Choose a D64 disk image", "D64 images (*.d64)|*.d64", image.Text);
                if (path != null) image.Text = path;
            })));
            AddRow(body, Flow(summary, settings));
            AddRow(body, setup);
            AddRow(body, Pair("Disk access", mode));
            var saveHelp = new Label { AutoSize = true, Text = "Close the emulator normally to write your copy." };
            AddRow(body, saveHelp);
            AddRow(body, map);
            AddRow(body, useNine);
            AddRow(body, Flow(launch));
            AddRow(body, commands);
            AddRow(body, Pair("Last run folder", destination, open));
            AddRow(body, message);
            AddRow(body, Flow(continueDisk));
            foreach (var label in new[] { setup, map, commands, message }) WrapText(label, body);

            builds.SelectedIndexChanged += (sender, args) => { if (!updating) BindProfiles(null, true); };
            profiles.SelectedIndexChanged += (sender, args) => { if (!updating) { LoadCards(); RefreshDisk(); } };
            foreach (var picker in new[] { model, unit, clock })
                picker.SelectedIndexChanged += (sender, args) => RefreshDisk();
            image.TextChanged += (sender, args) => RefreshDisk();
            serial.CheckedChanged += (sender, args) => RefreshDisk();
            calypso.CheckedChanged += (sender, args) => RefreshDisk();
            mode.SelectedIndexChanged += (sender, args) => saveHelp.Visible = mode.SelectedIndex == 1;
            saveHelp.Visible = false;
            pages.SelectedIndexChanged += (sender, args) => { if (pages.SelectedTab == page) BindBuilds(); };
            open.Enabled = false;
            open.Click += (sender, args) => Attempt(() => OpenRunDirectory(destination.Text));
            continueDisk.Visible = false;
            continueDisk.Click += (sender, args) => openSavedIecDisk(lastEntry, lastSavedDisk);
            openSavedIecDisk = (entry, path) =>
            {
                pages.SelectedTab = page;
                BindBuilds(entry.Emulator?.Id, entry.Options?.Id);
                model.SelectedItem = entry.Iec.Model;
                unit.SelectedItem = entry.Iec.Unit;
                if (clock.Items.Contains(entry.Options?.Mhz ?? "")) clock.SelectedItem = entry.Options.Mhz;
                mode.SelectedIndex = 0;
                image.Text = path;
                RefreshDisk();
                mode.Focus();
            };

            showIecRun = (request, entry) =>
            {
                lastRun = request;
                lastEntry = entry;
                lastSavedDisk = null;
                destination.Text = request.WorkingDirectory;
                open.Enabled = true;
                continueDisk.Visible = false;
                message.Text = "Starting the emulator…";
                return (status, copy) =>
                {
                    if (lastRun != request) return;
                    message.Text = status;
                    lastSavedDisk = copy;
                    continueDisk.Visible = copy != null;
                };
            };

            launch.Click += async (sender, args) =>
            {
                if (launching) return;
                var disk = Disk();
                var build = Build();
                var options = Options();
                startingDisk = launching = true;
                RefreshDisk();
                try
                {
                    var request = disk.Prepare(build, options,
                        NewRunDirectory(RunFoldersRoot, Path.GetFileNameWithoutExtension(disk.Image)));
                    Directory.CreateDirectory(request.WorkingDirectory);
                    var entry = new RunHistoryEntry { Name = Path.GetFileName(disk.Image), Path = disk.Image,
                        Mode = "Disk", Iec = disk }.WithSettings(build, options);
                    await StartIecRun(request, showIecRun(request, entry), entry);
                }
                catch (Exception error) { message.Text = error.Message; }
                finally { startingDisk = launching = false; RefreshDisk(); }
            };
            BindBuilds();
        }

        private async Task StartIecRun(Request request, Action<string, string> report, RunHistoryEntry entry = null)
        {
            string copy = Launch.OptionValue(request.Arguments, "-iec-writeback");
            var exited = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            await StartPreparedProgram(request, value => report(value, null), entry: entry,
                onExit: code => exited.TrySetResult(code));
            report(copy == null ? "Emulator running · read-only disk" :
                "Close the emulator normally to save " + Path.GetFileName(copy), null);
            _ = ReportIecExit(exited.Task, copy, report);
        }

        private async Task ReportIecExit(Task<int> exited, string copy, Action<string, string> report)
        {
            int code = await exited;
            if (IsDisposed || Disposing) return;
            if (code != 0) report($"Emulator exited with code {code}. Check the run folder for any output.", null);
            else if (copy == null) report("Emulator closed · read-only disk", null);
            else if (IecRun.ImageProblem(copy) == null) report("Disk copy written to " + Path.GetFileName(copy), copy);
            else report("The emulator closed without writing a usable D64 copy.", null);
        }

        private async Task ReplayIec(RunHistoryEntry entry)
        {
            if (launching) return;
            launching = true;
            UpdateHistorySelection();
            try
            {
                var request = entry.Iec.Prepare(entry.Emulator, entry.Options, entry.Command.WorkingDirectory);
                Directory.CreateDirectory(request.WorkingDirectory);
                var report = showIecRun(request, entry);
                await StartIecRun(request, (status, copy) =>
                {
                    report(status, copy);
                    var selected = SelectedHistory;
                    if (selected != null && entry.MatchesRun(selected)) historyStatus.Text = status;
                });
            }
            catch (Exception error) { historyStatus.Text = error.Message; }
            finally { launching = false; UpdateHistorySelection(); }
        }

        private static string SavedIecCopy(RunHistoryEntry entry)
        {
            var copy = Launch.OptionValue(entry?.Command?.Arguments, "-iec-writeback");
            return entry?.Iec?.Writeback == true && copy != null && IecRun.ImageProblem(copy) == null ? copy : null;
        }
    }
}
