using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CommanderX16
{
    internal sealed partial class MainForm
    {
        private void BuildIecPage(TabPage page)
        {
            var body = PageBody(page);
            ComboBox Picker(params object[] items)
            {
                var picker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
                picker.Items.AddRange(items);
                if (items.Length != 0) picker.SelectedIndex = 0;
                return picker;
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
            var map = new Label { AutoSize = true };
            var notice = new Label { AutoSize = true, Text = "2 MHz is the verified read/write preset. Wait for the drive to finish starting before loading." };
            var serial = new CheckBox { AutoSize = true, Text = "TexElec Serial" };
            var calypso = new CheckBox { AutoSize = true, Text = "Calypso" };
            var writeback = new CheckBox { AutoSize = true, Text = "Save changes to a new D64 on normal exit" };
            var trace = new CheckBox { AutoSize = true, Text = "IEC trace" };
            var launch = Button("Start with disk");
            var open = Button("Open last run folder");
            var register = Button("Register IEC draft…");
            var download = Button("Windows IEC draft…", () => Attempt(() =>
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    "https://github.com/oodler577/x16-emulator/actions/runs/47760197797/artifacts/16033677634")
                    { UseShellExecute = true })));
            var message = new Label { AutoSize = true };
            bool updating = false;
            string lastFolder = null;
            string plannedFolder = null;
            void PlanFolder()
            {
                plannedFolder = image.Text.Length == 0 ? null :
                    NewRunDirectory(RunFoldersRoot, Path.GetFileNameWithoutExtension(image.Text));
                destination.Text = plannedFolder ?? "";
            }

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
                DriveRom = rom.Text, Image = image.Text, Writeback = writeback.Checked, Trace = trace.Checked
            };

            void RefreshMap()
            {
                if (updating) return;
                rom.Text = (OriginalModel() ? Saved()?.Drive1541Rom : Saved()?.Drive1541IIRom) ?? "";
                launch.Enabled = !launching && Build() != null && Saved() != null && rom.Text.Length != 0 && image.Text.Length != 0;
                map.Text = "Register the unpacked IEC draft with its matching R49 rom.bin.";
                if (Build() == null) return;
                try { map.Text = Disk().DescribeDevices(Launch.OptionArguments(Build(), Options())); }
                catch (Exception error) { map.Text = error.Message; launch.Enabled = false; }
            }

            void LoadCards()
            {
                var selected = Saved();
                var extra = selected?.Extra ?? Build()?.Extra;
                updating = true;
                serial.Checked = Build() != null && selected?.EnableSerialCard != false;
                calypso.Checked = Build() != null && (selected?.EnableCalypsoCard ?? Launch.HasExtraOption(extra, "-calypsocard"));
                updating = false;
                RefreshMap();
            }

            void BindProfiles(string preferred = null)
            {
                var build = Build();
                var available = store.Data.Profiles.Where(p => build != null && p.EmulatorId == build.Id).ToArray();
                updating = true;
                profiles.Items.Clear();
                profiles.Items.AddRange(available);
                profiles.SelectedItem = available.FirstOrDefault(p => p.Id == (preferred ?? build?.DefaultProfileId)) ??
                    available.FirstOrDefault();
                updating = false;
                LoadCards();
            }

            void BindBuilds()
            {
                string previous = Build()?.Id;
                string profile = Saved()?.Id;
                var available = store.Data.Emulators.Where(e => e.SupportsIec && e.UpstreamOptions && File.Exists(e.Exe)).ToArray();
                updating = true;
                builds.Items.Clear();
                builds.Items.AddRange(available);
                builds.SelectedItem = available.FirstOrDefault(e => e.Id == previous) ?? available.FirstOrDefault();
                updating = false;
                BindProfiles(profile);
            }

            string Browse(string filter)
            {
                using (var dialog = new OpenFileDialog { Filter = filter })
                    return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
            }

            var browseRom = Button("Browse…", () => Attempt(() =>
            {
                string id = Saved()?.Id;
                if (id == null) throw new InvalidOperationException("Choose an IEC emulator profile first.");
                string path = Browse("Drive ROM (*.rom;*.bin)|*.rom;*.bin|All files (*.*)|*.*");
                if (path == null) return;
                if (new FileInfo(path).Length != 16384) throw new InvalidOperationException("Choose a 16 KiB drive ROM.");
                store.Save(data =>
                {
                    var profile = data.Profiles.Single(p => p.Id == id);
                    if (OriginalModel()) profile.Drive1541Rom = path;
                    else profile.Drive1541IIRom = path;
                });
                BindBuilds();
            }));
            AddRow(body, Pair("Emulator", builds, register, download));
            AddRow(body, Pair("Profile", profiles));
            AddRow(body, Pair("Drive model", model));
            AddRow(body, Pair("Device number", unit));
            AddRow(body, Pair("Clock (MHz)", clock));
            AddRow(body, Pair("Drive ROM", rom, browseRom));
            AddRow(body, Pair("D64 image", image, Button("Browse…", () =>
            {
                string path = Browse("D64 images (*.d64)|*.d64");
                if (path != null) image.Text = path;
            })));
            AddRow(body, Flow(serial, calypso, writeback, trace));
            AddRow(body, map);
            AddRow(body, notice);
            AddRow(body, Pair("Output folder", destination));
            AddRow(body, Flow(launch, open));
            AddRow(body, message);
            WrapText(notice, body);
            WrapText(map, body);
            WrapText(message, body);

            register.Click += (sender, args) => { EditEmulator(null); BindBuilds(); };
            builds.SelectedIndexChanged += (sender, args) => { if (!updating) BindProfiles(); };
            profiles.SelectedIndexChanged += (sender, args) => { if (!updating) LoadCards(); };
            foreach (var picker in new[] { model, unit, clock })
                picker.SelectedIndexChanged += (sender, args) => RefreshMap();
            image.TextChanged += (sender, args) => { PlanFolder(); RefreshMap(); };
            serial.CheckedChanged += (sender, args) => RefreshMap();
            calypso.CheckedChanged += (sender, args) => RefreshMap();
            pages.SelectedIndexChanged += (sender, args) => { if (pages.SelectedTab == page) { BindBuilds(); PlanFolder(); } };
            open.Enabled = false;
            open.Click += (sender, args) => Attempt(() => OpenRunDirectory(lastFolder));
            launch.Click += async (sender, args) =>
            {
                if (launching) return;
                var disk = Disk();
                var build = Build();
                var options = Options();
                string folder = plannedFolder;
                launching = true;
                RefreshMap();
                try
                {
                    var request = disk.Prepare(build, options, folder);
                    Directory.CreateDirectory(folder);
                    lastFolder = folder;
                    PlanFolder();
                    open.Enabled = true;
                    var entry = new RunHistoryEntry { Name = Path.GetFileName(disk.Image), Path = disk.Image,
                        Mode = "Disk", Iec = disk }.WithSettings(build, options);
                    await StartIecRun(request, value => message.Text = value, entry);
                }
                catch (Exception error) { message.Text = error.Message; }
                finally { launching = false; RefreshMap(); }
            };
            BindBuilds();
        }

        private Task StartIecRun(Request request, Action<string> report, RunHistoryEntry entry = null)
        {
            string copy = Launch.OptionValue(request.Arguments, "-iec-writeback");
            var status = new Progress<string>(text => { if (!IsDisposed && !Disposing) report(text); });
            return StartPreparedProgram(request, report, copy == null ? (Action)null : () =>
                ((IProgress<string>)status).Report(File.Exists(copy)
                    ? "Saved " + Path.GetFileName(copy) : "The emulator exited without writing a D64 copy."), entry);
        }

        private async Task ReplayIec(RunHistoryEntry entry, string savedCopy = null)
        {
            if (launching) return;
            launching = true;
            UpdateHistorySelection();
            try
            {
                var disk = savedCopy == null ? entry.Iec : new IecRun
                {
                    Model = entry.Iec.Model, Unit = entry.Iec.Unit, DriveRom = entry.Iec.DriveRom,
                    Image = savedCopy, Trace = entry.Iec.Trace
                };
                string folder = entry.Command.WorkingDirectory;
                var request = disk.Prepare(entry.Emulator, entry.Options, folder);
                Directory.CreateDirectory(folder);
                await StartIecRun(request, value => historyStatus.Text = value);
            }
            catch (Exception error) { historyStatus.Text = error.Message; }
            finally { launching = false; UpdateHistorySelection(); }
        }

        private static string SavedIecCopy(RunHistoryEntry entry)
        {
            string folder = entry?.Command?.WorkingDirectory;
            if (entry?.Iec?.Writeback != true || !Directory.Exists(folder)) return null;
            try
            {
                return new DirectoryInfo(folder).EnumerateFiles("iec-edited-*.d64").OrderByDescending(file => file.LastWriteTimeUtc)
                    .FirstOrDefault(file => file.Length == 174848 || file.Length == 196608)?.FullName;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }
}
