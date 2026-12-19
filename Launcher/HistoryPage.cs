using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CommanderX16
{
    [DataContract]
    internal sealed class RunHistoryEntry
    {
        [DataMember] public DateTime Started;
        [DataMember] public string Name;
        [DataMember] public string Mode;
        [DataMember(EmitDefaultValue = false)] public bool BareEmulator;
        [DataMember(EmitDefaultValue = false)] public string MeatloafStartup;
        [DataMember(EmitDefaultValue = false)] public string EmulatorBootstrap;
        [DataMember(EmitDefaultValue = false)] public string NetworkCard;
        [DataMember(EmitDefaultValue = false)] public string NetworkAccess;
        [DataMember(EmitDefaultValue = false)] public string GopherAddress;
        [DataMember(EmitDefaultValue = false)] public int GopherPort;
        [DataMember(EmitDefaultValue = false)] public bool GopherTraceAtGetTiming;
        [DataMember(EmitDefaultValue = false)] public string GopherTranscript;
        [DataMember] public string Path;
        [DataMember] public Request Command;
        [DataMember] public Emulator Emulator;
        [DataMember] public Profile Options;
        [DataMember(EmitDefaultValue = false)] public string CatalogId;
        [DataMember(EmitDefaultValue = false)] public CatalogPackage Package;
        [DataMember(EmitDefaultValue = false)] public string EntryPoint;
        [DataMember(EmitDefaultValue = false)] public string KitPath;
        [DataMember(EmitDefaultValue = false)] public string KitRevision;
        [DataMember(EmitDefaultValue = false)] public string KitRoot;
        [DataMember(EmitDefaultValue = false)] public string LocalArchive;

        [DataMember(EmitDefaultValue = false)] public string Id;
        [DataMember(EmitDefaultValue = false)] public string RestoredPath;
        [DataMember(EmitDefaultValue = false)] public string RestoredKitRoot;
        [DataMember(EmitDefaultValue = false)] public Request RestoredCommand;

        public Request EffectiveCommand => RestoredCommand != null && (File.Exists(RestoredPath) || !File.Exists(Path))
            ? RestoredCommand : Command;
        public bool MatchesRun(RunHistoryEntry other) => Id != null ? Id == other.Id :
            Started.Ticks / TimeSpan.TicksPerMillisecond == other.Started.Ticks / TimeSpan.TicksPerMillisecond &&
            Path == other.Path && Name == other.Name && Command?.Arguments == other.Command?.Arguments;

        public string Source => BareEmulator ? "Emulator" : NetworkCard != null ? "Servers · " + NetworkCard : CatalogId != null ? "X16 Files" : KitPath != null ? "SD Card Kit" : "Local";
        public bool CanDownload => CatalogId != null || KitPath != null;

        public RunHistoryEntry WithSettings(Emulator emulator, Profile options)
        {
            Emulator = Json.Read<Emulator>(Json.Write(emulator));
            Options = Profile.CopyOptions(options, emulator);
            return this;
        }

        public RunHistoryEntry Copy() => (RunHistoryEntry)MemberwiseClone();

        public static string RelativeEntry(string root, string path)
        {
            string directory = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar) +
                System.IO.Path.DirectorySeparatorChar;
            string file = System.IO.Path.GetFullPath(path);
            return file.StartsWith(directory, StringComparison.OrdinalIgnoreCase)
                ? file.Substring(directory.Length).Replace('\\', '/') : null;
        }
    }

    internal sealed partial class MainForm
    {
        private readonly ListView historyList = new ListView
        {
            Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, MultiSelect = false,
            HideSelection = false, AccessibleName = "Launch history"
        };
        private readonly TextBox historyDetails = new TextBox
        {
            Dock = DockStyle.Fill, Multiline = true, ReadOnly = true,
            WordWrap = false, ScrollBars = ScrollBars.Horizontal, AccessibleName = "Recorded launch command"
        };
        private readonly Button replayHistory = Button("Run again");
        private readonly Label historyStatus = new Label { AutoSize = true };

        private RunHistoryEntry SelectedHistory => historyList.SelectedItems.Count == 1
            ? historyList.SelectedItems[0].Tag as RunHistoryEntry : null;

        private void BuildHistoryPage(TabPage page)
        {
            var body = PageBody(page);
            historyList.Columns.Add("Program", 160);
            historyList.Columns.Add("Run time", 150);
            historyList.Columns.Add("Source", 140);
            historyList.Columns.Add("Emulator", 125);
            historyList.Columns.Add("MHz", 60);
            historyList.Columns.Add("RAM", 75);
            historyList.Columns.Add("CPU", 65);
            AddRow(body, historyList, SizeType.Percent, 100);
            AddRow(body, historyDetails, SizeType.Absolute, 83);
            AddRow(body, Flow(replayHistory, historyStatus));
            historyList.SelectedIndexChanged += (sender, args) => UpdateHistorySelection();
            historyList.ItemActivate += async (sender, args) => await ReplayHistory(SelectedHistory);
            replayHistory.Click += async (sender, args) => await ReplayHistory(SelectedHistory);
            pages.SelectedIndexChanged += (sender, args) => { if (pages.SelectedTab == page) RefreshHistory(); };
            BuildHistoryContextMenu();
            UpdateHistorySelection();
        }

        private void BuildHistoryContextMenu()
        {
            var menu = new ContextMenuStrip();
            var replay = menu.Items.Add("Run again", null, async (sender, args) => await ReplayHistory(SelectedHistory));
            var runAnother = menu.Items.Add("Run another program from this folder…", null,
                async (sender, args) => await RunAnotherFromHistory(SelectedHistory));
            var openRun = menu.Items.Add("Open run folder", null, (sender, args) =>
                Attempt(() => OpenRunDirectory(SelectedHistory.EffectiveCommand.WorkingDirectory)));
            var openTranscript = menu.Items.Add("Open server transcript", null, (sender, args) =>
                Attempt(() => System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(SelectedHistory.GopherTranscript)
                { UseShellExecute = true })));
            var openHost = menu.Items.Add("Open host filesystem folder", null, (sender, args) =>
                Attempt(() => OpenRunDirectory(HistoryHostFolder(SelectedHistory.EffectiveCommand))));
            var copyCommand = menu.Items.Add("Copy launch command", null, (sender, args) =>
                Attempt(() => CopyLaunchCommand(SelectedHistory.EffectiveCommand)));
            menu.Opening += (sender, args) =>
            {
                var entry = SelectedHistory;
                args.Cancel = entry == null;
                replay.Enabled = replayHistory.Enabled;
                runAnother.Enabled = !launching && Directory.Exists(entry?.EffectiveCommand?.WorkingDirectory);
                openRun.Enabled = Directory.Exists(entry?.EffectiveCommand?.WorkingDirectory);
                copyCommand.Enabled = !string.IsNullOrWhiteSpace(entry?.EffectiveCommand?.Exe);
                openTranscript.Visible = File.Exists(entry?.GopherTranscript);
                openHost.Visible = HistoryHostFolder(entry?.EffectiveCommand) != null;
            };
            historyList.MouseDown += (sender, args) =>
            {
                if (args.Button != MouseButtons.Right) return;
                var row = historyList.GetItemAt(args.X, args.Y);
                if (row == null) historyList.SelectedItems.Clear();
                else { row.Selected = true; row.Focused = true; }
            };
            historyList.ContextMenuStrip = menu;
            historyList.Disposed += (sender, args) => menu.Dispose();
        }

        private static string HistoryHostFolder(Request command)
        {
            var path = Launch.OptionValue(command?.Arguments, "-fsroot");
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(command?.WorkingDirectory)) return null;
            try
            {
                string folder = System.IO.Path.GetFullPath(System.IO.Path.Combine(command.WorkingDirectory, path));
                return Same(folder.TrimEnd('\\', '/'), command.WorkingDirectory.TrimEnd('\\', '/')) ? null : folder;
            }
            catch (ArgumentException) { return null; }
            catch (NotSupportedException) { return null; }
            catch (PathTooLongException) { return null; }
        }

        private void RefreshHistory(RunHistoryEntry selected = null)
        {
            historyList.BeginUpdate();
            try
            {
                historyList.Items.Clear();
                foreach (var entry in (store.Data.History ?? new List<RunHistoryEntry>()).AsEnumerable().Reverse())
                {
                    string args = entry.EffectiveCommand?.Arguments;
                    var row = new ListViewItem(new[]
                    {
                        entry.Name, entry.Started.ToLocalTime().ToString("g"), entry.Mode + " · " + entry.Source,
                        entry.Emulator?.Name ?? "Unknown", Launch.OptionValue(args, "-mhz") ?? "Default",
                        Launch.OptionValue(args, "-ram", " KiB") ?? "Default",
                        Launch.HasExtraOption(args, "-c816") ? "65C816" :
                            Launch.HasExtraOption(args, "-c02") ? "65C02" : "Default"
                    }) { Tag = entry };
                    historyList.Items.Add(row);
                }
                if (historyList.Items.Count > 0)
                {
                    var selection = selected == null ? null : historyList.Items.Cast<ListViewItem>()
                        .FirstOrDefault(row => ((RunHistoryEntry)row.Tag).MatchesRun(selected));
                    var rowToSelect = selection ?? historyList.Items[0];
                    rowToSelect.Selected = true;
                    rowToSelect.EnsureVisible();
                }
            }
            finally { historyList.EndUpdate(); }
            UpdateHistorySelection();
        }

        private void UpdateHistorySelection()
        {
            var entry = SelectedHistory;
            replayHistory.Enabled = !launching && entry?.Emulator != null && entry.Options != null;
            var command = entry?.EffectiveCommand;
            if (command == null)
            {
                historyDetails.Text = historyList.Items.Count == 0 ? "New launches will appear here." : "";
                return;
            }

            var sdImage = Launch.OptionValue(command.Arguments, "-sdcard");
            historyDetails.Text = string.IsNullOrWhiteSpace(command.Exe)
                ? "Working directory: " + command.WorkingDirectory
                : CommandPreview(command);
            if (entry.NetworkAccess != null)
            {
                bool bothInstalled = Launch.HasExtraOption(command.Arguments, "-serialcard") &&
                    Launch.HasExtraOption(command.Arguments, "-calypsocard");
                historyDetails.AppendText(Environment.NewLine + entry.NetworkAccess + " · Requested " + entry.NetworkCard +
                    (bothInstalled ? " · Both cards installed" : " · One card installed"));
                if (entry.NetworkAccess == "Portable sockets" && !string.IsNullOrEmpty(command.WorkingDirectory))
                {
                    try
                    {
                        var journal = Path.Combine(command.WorkingDirectory, "GOPHER.LOG");
                        if (File.Exists(journal))
                        {
                            string backend = File.ReadLines(journal).FirstOrDefault(line => line.StartsWith("ACTIVE BACKEND ", StringComparison.Ordinal));
                            if (backend != null) historyDetails.AppendText(Environment.NewLine + "Guest · " + backend);
                        }
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
            }
            if (!string.IsNullOrWhiteSpace(sdImage))
                historyDetails.AppendText(Environment.NewLine + "SD card image: " + sdImage);
        }

        private void RecordHistory(RunHistoryEntry entry, Request request)
        {
            entry.Id = Guid.NewGuid().ToString("N");
            entry.Started = DateTime.UtcNow;
            entry.Command = request;
            try
            {
                store.Save(data => (data.History ?? (data.History = new List<RunHistoryEntry>())).Add(entry));
                if (pages.SelectedTab?.Text == "History") RefreshHistory();
            }
            catch (Exception error)
            {
                LauncherDialogs.Message(this, error.Message, "Could not save launch history");
            }
        }

        private async Task RunAnotherFromHistory(RunHistoryEntry entry)
        {
            var command = entry?.EffectiveCommand;
            var folder = command?.WorkingDirectory;
            if (launching || !Directory.Exists(folder)) return;

            var path = LauncherDialogs.PickProgram(this, folder, includeZip: false);
            if (path == null) return;
            if (!Launch.IsProgramFile(path) || !Same(Path.GetDirectoryName(path), folder))
            {
                LauncherDialogs.Message(this, "Choose a PRG or BAS file in this run folder." +
                    Environment.NewLine + folder, "Run from History");
                return;
            }

            launching = true;
            RefreshPreview();
            UpdateHistorySelection();
            try
            {
                var kitRoot = ReferenceEquals(command, entry.RestoredCommand) ? entry.RestoredKitRoot : entry.KitRoot;
                var request = PrepareRunOnce(path, null, out var emulator, out var options, kitRoot, history: entry);
                if (request == null) return;

                historyStatus.Text = "Starting emulator…";
                var run = new RunHistoryEntry
                {
                    Name = Path.GetFileNameWithoutExtension(path), Path = path, Mode = "Run once", KitRoot = kitRoot
                };
                await StartPreparedProgram(request, message => historyStatus.Text = message,
                    entry: run.WithSettings(emulator, options));
            }
            catch (Exception error)
            {
                historyStatus.Text = replay.BareEmulator ? "Could not run emulator" : "Could not run program";
                LauncherDialogs.Message(this, error.Message, "Run from History");
            }
            finally
            {
                launching = false;
                RefreshPreview();
                UpdateHistorySelection();
            }
        }

        private async Task ReplayHistory(RunHistoryEntry entry)
        {
            if (launching || entry?.Emulator == null || entry.Options == null) return;
            var replay = entry.Copy();
            if (entry.RestoredPath != null && (File.Exists(entry.RestoredPath) ||
                !File.Exists(entry.Path) && Directory.Exists(Path.GetDirectoryName(entry.RestoredPath))))
            {
                replay.Path = entry.RestoredPath;
                replay.KitRoot = entry.RestoredKitRoot;
            }
            string extraction = null;
            launching = true;
            RefreshPreview();
            UpdateHistorySelection();
            try
            {
                if (replay.BareEmulator)
                {
                    var boot = Launch.PrepareEmulator(replay.Emulator, replay.Options, replay.EffectiveCommand?.WorkingDirectory,
                        replay.MeatloafStartup, replay.EmulatorBootstrap, true);
                    Launch.WriteMeatloafStartup(replay.Emulator, replay.Options, replay.MeatloafStartup, replay.EmulatorBootstrap);
                    historyStatus.Text = "Starting emulator…";
                    await StartPreparedProgram(boot, message => historyStatus.Text = message);
                    return;
                }
                if (!File.Exists(replay.Path))
                {
                    if (File.Exists(replay.LocalArchive))
                    {
                        var repairRoot = ExistingPackageFolder(replay);
                        var parent = repairRoot == null ? RunFoldersRoot : Path.GetDirectoryName(repairRoot);
                        extraction = NewRunDirectory(parent, Path.GetFileNameWithoutExtension(replay.LocalArchive));
                        historyStatus.Text = repairRoot == null ? "Extracting ZIP…" : "Restoring missing package files…";
                        var files = await Task.Run(() => Catalog.ExtractCandidates(replay.LocalArchive, extraction,
                            replay.EntryPoint, includeBasic: true));
                        if (repairRoot != null)
                        {
                            await Task.Run(() => Catalog.RestoreMissingFiles(extraction, repairRoot, files[0]));
                            Catalog.DiscardExtraction(extraction);
                            extraction = null;
                        }
                        else replay.Path = Path.Combine(extraction, files[0]);
                    }
                    else if (replay.CanDownload)
                    {
                        if (!LauncherDialogs.Confirm(this, "The local program file is missing. Download it again from " +
                            replay.Source + "?", "Run from History")) return;
                        await RestoreHistoryProgram(replay);
                        if (replay.Path == null)
                        {
                            historyStatus.Text = "Download canceled";
                            return;
                        }
                    }
                    else
                    {
                        LauncherDialogs.Message(this, "The local program file is missing." + Environment.NewLine +
                            (replay.LocalArchive ?? replay.Path), "Run from History");
                        return;
                    }
                }

                var gifDirectory = replay.LocalArchive == null ? null : Path.GetDirectoryName(replay.LocalArchive);
                var request = Launch.Prepare(replay.Emulator, replay.Options, replay.Path, true, replay.KitRoot, gifDirectory);
                restoreGopherListener?.Invoke(entry);
                historyStatus.Text = "Starting emulator…";
                extraction = null; // The emulator can write here as soon as it starts.
                await StartPreparedProgram(request, message => historyStatus.Text = message);
                if (replay.Path != entry.Path && replay.Path != entry.RestoredPath)
                {
                    RememberRestoredRun(entry, replay, request);
                    historyStatus.Text = "Program restored to " + Path.GetDirectoryName(replay.Path);
                }
            }
            catch (DownloadForbiddenException error)
            {
                ShowForbiddenDownload(error, historyStatus);
            }
            catch (Exception error)
            {
                historyStatus.Text = replay.BareEmulator ? "Could not run emulator" : "Could not run program";
                LauncherDialogs.Message(this, error.Message, "Run from History");
            }
            finally
            {
                Catalog.DiscardExtraction(extraction);
                launching = false;
                RefreshPreview();
                UpdateHistorySelection();
            }
        }

        private void RememberRestoredRun(RunHistoryEntry original, RunHistoryEntry replay, Request command)
        {
            try
            {
                store.Save(data =>
                {
                    var row = data.History?.FirstOrDefault(entry => entry.MatchesRun(original));
                    if (row == null) return;
                    row.RestoredPath = replay.Path;
                    row.RestoredKitRoot = replay.KitRoot;
                    row.RestoredCommand = command;
                    row.Package = replay.Package;
                    row.EntryPoint = replay.EntryPoint;
                });
                RefreshHistory(original);
            }
            catch (Exception error)
            {
                LauncherDialogs.Message(this, error.Message, "Could not remember the restored run folder");
            }
        }

        private static string ExistingPackageFolder(RunHistoryEntry entry)
        {
            if (string.IsNullOrEmpty(entry.Path) || string.IsNullOrEmpty(entry.EntryPoint))
                return null;

            var relative = entry.EntryPoint.Replace('/', Path.DirectorySeparatorChar);
            var path = Path.GetFullPath(entry.Path);
            if (!path.EndsWith(Path.DirectorySeparatorChar + relative, StringComparison.OrdinalIgnoreCase))
                return null;
            var root = path.Substring(0, path.Length - relative.Length);
            return Directory.Exists(root) ? new DirectoryInfo(root).FullName.TrimEnd(Path.DirectorySeparatorChar) : null;
        }

        private async Task RestoreHistoryProgram(RunHistoryEntry entry)
        {
            historyStatus.Text = "Preparing download…";
            if (entry.KitPath != null)
            {
                if (!Regex.IsMatch(entry.KitRevision ?? "", @"\A[0-9a-f]{40}\z"))
                    throw new IOException("The SD Card Kit revision for this run is unavailable.");
                var item = new KitItem { Path = entry.KitPath, Type = "blob" };
                (entry.Path, entry.KitRoot) = await GetKitProgram(item, entry.KitRevision, entry.EntryPoint, historyStatus,
                    repairRoot: item.IsZip ? ExistingPackageFolder(entry) : null);
                return;
            }

            var program = new CatalogProgram { Id = entry.CatalogId, Name = entry.Name };
            var package = entry.Package;
            if (package == null)
            {
                program = (await Catalog.Fetch()).FirstOrDefault(item => item.Id == entry.CatalogId);
                if (program == null || program.Downloads.Length == 0)
                    throw new IOException("This program no longer has a download in X16 Files.");
                package = SelectCatalogDownload(program);
                if (package == null) { entry.Path = null; return; }
            }
            if (package.Format == "zip" && entry.EntryPoint != null)
                package = new CatalogPackage { Format = package.Format, Url = package.Url, Prg = entry.EntryPoint };
            string previousFile = Path.GetFileName(entry.Path);
            string ChooseStartup(string[] choices)
            {
                var matches = choices.Where(path => Same(Path.GetFileName(path), previousFile)).ToArray();
                return matches.Length == 1 ? matches[0] : SelectCatalogPrg(choices);
            }
            entry.Package = package;
            entry.Path = await Catalog.Download(program, package, new Progress<string>(message => historyStatus.Text = message),
                ChooseStartup, value => entry.EntryPoint = value, runRoot: RunFoldersRoot,
                repairRoot: package.Format == "zip" ? ExistingPackageFolder(entry) : null);
        }
    }
}
