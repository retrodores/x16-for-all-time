using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Windows.Forms;

namespace CommanderX16
{
    internal sealed class BundledKitsForm : Form
    {
        internal static void Show(Form owner, IPEndPoint hardwareEndpoint = null, string networkCard = null, bool sockets = false)
        {
            using (var form = new BundledKitsForm(hardwareEndpoint, networkCard, sockets))
                form.ShowDialog(owner);
        }

        private BundledKitsForm(IPEndPoint hardwareEndpoint, string networkCard, bool sockets)
        {
            Text = "Bundled programs";
            Font = new Font("Segoe UI", 10);
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(780, 360);
            StartPosition = FormStartPosition.CenterParent;

            var root = Path.Combine(Path.GetDirectoryName(typeof(BundledKitsForm).Assembly.Location), "DiagnosticKits");
            if (!Directory.Exists(root))
                throw new DirectoryNotFoundException("The bundled programs folder is missing. Repair the launcher installation.");
            var kits = Directory.EnumerateDirectories(root)
                .Where(path => File.Exists(Path.Combine(path, "launcher-kit.json")))
                .Select(path => new BundledKit(path)).OrderBy(kit => kit.Name).ToArray();
            if (kits.Length == 0)
                throw new InvalidDataException("No bundled programs were found. Repair the launcher installation.");

            var kitPicker = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            var programPicker = new ComboBox { Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList };
            var cardPicker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
            cardPicker.Items.AddRange(new object[] { "TexElec Serial", "Calypso" });
            cardPicker.SelectedIndex = networkCard == "Calypso" ? 1 : 0;
            var cardRow = MainForm.Pair("Network card", cardPicker);
            var details = new TextBox { Dock = DockStyle.Fill, Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Vertical };
            var body = MainForm.Table();
            body.AutoSize = false;
            body.Dock = DockStyle.Fill;
            body.Padding = new Padding(12);
            Controls.Add(body);
            MainForm.AddRow(body, MainForm.Pair("Kit", kitPicker));
            MainForm.AddRow(body, MainForm.Pair("Program", programPicker));
            MainForm.AddRow(body, cardRow);
            MainForm.AddRow(body, details, SizeType.Percent, 100);

            BundledKit CurrentKit() => (BundledKit)kitPicker.SelectedItem;
            var close = MainForm.Button("Close", Close);
            CancelButton = close;
            MainForm.AddRow(body, MainForm.Flow(
                MainForm.Button("Open bundled files", () => Try(() => OpenFolder(CurrentKit().DirectoryPath))),
                MainForm.Button("Copy kit to SD card or folder…", () => Try(() => CopyKit(CurrentKit(), hardwareEndpoint,
                    cardPicker.SelectedIndex == 1, (string)programPicker.SelectedItem == "GDIAG.PRG"))),
                MainForm.Button("Export both TexElec timing routes…", () => Try(() => ExportTimingPair(kits, hardwareEndpoint))),
                close));

            programPicker.SelectedIndexChanged += (sender, args) =>
            {
                if (!(programPicker.SelectedItem is string program)) return;
                var kit = CurrentKit();
                details.Text = program + Environment.NewLine + kit.Description(program) + Environment.NewLine +
                    (kit.NetworkCard == null ? "" : "Network card: " + kit.NetworkCard + Environment.NewLine) + Environment.NewLine +
                    "Companion files: " + string.Join(", ", kit.Companions) + Environment.NewLine +
                    "Emulator: " + kit.Emulator + Environment.NewLine +
                    "Fixture version: " + kit.FixtureVersion + Environment.NewLine +
                    "Source commit: " + kit.SourceCommit +
                    (kit.SourcePatch == null ? "" : Environment.NewLine + "Source patch: " + kit.SourcePatch);
            };
            kitPicker.SelectedIndexChanged += (sender, args) =>
            {
                cardRow.Visible = CurrentKit().PortableSockets;
                programPicker.Items.Clear();
                programPicker.Items.AddRange(CurrentKit().Programs.Cast<object>().ToArray());
                programPicker.SelectedIndex = 0;
            };
            kitPicker.Items.AddRange(kits.Cast<object>().ToArray());
            kitPicker.SelectedItem = kits.FirstOrDefault(kit => sockets ? kit.PortableSockets : !kit.PortableSockets && kit.NetworkCard == networkCard) ?? kits[0];
        }

        private void Try(Action action)
        {
            try { action(); }
            catch (Exception error) { LauncherDialogs.Message(this, error.Message, Text); }
        }

        private static void OpenFolder(string path) =>
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });

        private void CopyKit(BundledKit kit, IPEndPoint hardwareEndpoint, bool useCalypso, bool transferDiagnostics)
        {
            using (var picker = new FolderBrowserDialog { Description = "Choose an SD card or a folder for the kit" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                var destination = Path.Combine(picker.SelectedPath, kit.ExportFolder);
                var files = kit.ReadExportFiles();
                if (kit.PortableSockets)
                    files.Add("CARD.CFG", BundledKit.CardConfig(useCalypso));
                var conflicts = BundledKit.Conflicts(destination, files);
                if (conflicts.Length != 0)
                {
                    var original = destination;
                    int suffix = 2;
                    while (Directory.Exists(destination) || File.Exists(destination))
                        destination = Path.Combine(picker.SelectedPath, kit.ExportFolder + "-" + suffix++);
                    if (!LauncherDialogs.Confirm(this, "These paths in " + original + " already contain different files:" +
                        Environment.NewLine + string.Join(", ", conflicts) + Environment.NewLine + Environment.NewLine +
                        "Copy the complete kit to " + destination + "?", "Keep existing files"))
                        return;
                }
                else if (!LauncherDialogs.Confirm(this, "Copy the kit to " + destination + "?" + Environment.NewLine +
                    string.Join(", ", files.Keys), "Copy bundled kit"))
                    return;

                BundledKit.CopyTo(destination, files);
                if (hardwareEndpoint != null && (kit.NetworkCard != null || kit.PortableSockets) &&
                    LauncherDialogs.Confirm(this, "Write " + (transferDiagnostics ? "!" : "@") + hardwareEndpoint + " to FIXTURE.CFG in " +
                        destination + "? This replaces any existing FIXTURE.CFG there.", "Configure the physical X16"))
                    BundledKit.WriteDiagnosticConfig(destination, hardwareEndpoint,
                        transferDiagnostics ? GopherSuite.Transfer : GopherSuite.Comparison);
                if (LauncherDialogs.Confirm(this, "Kit ready in " + destination + ". Open destination?", "Copy complete"))
                    OpenFolder(destination);
            }
        }

        private void ExportTimingPair(BundledKit[] kits, IPEndPoint endpoint)
        {
            if (endpoint == null)
                throw new InvalidOperationException("Start the Gopher listener on a LAN address before exporting the physical comparison.");
            using (var picker = new FolderBrowserDialog { Description = "Choose an SD card or a folder for the TexElec timing kits" })
            {
                if (picker.ShowDialog(this) != DialogResult.OK) return;
                var texElec = kits.Single(kit => kit.NetworkCard == "TexElec Serial");
                var sockets = kits.Single(kit => kit.PortableSockets);
                var destination = BundledKit.ExportTexElecTimingPair(picker.SelectedPath, endpoint, texElec, sockets);
                if (LauncherDialogs.Confirm(this, "Both timing kits are ready in " + destination + ". Open destination?", "Export complete"))
                    OpenFolder(destination);
            }
        }
    }

    internal sealed class BundledKit
    {
        private readonly KitManifest manifest;
        private readonly KitSource source;
        public string DirectoryPath { get; }
        public string Name => manifest.Name;
        public string ExportFolder => manifest.ExportFolder;
        public string Emulator => manifest.Emulator;
        public bool PortableSockets => manifest.PortableSockets;
        public string NetworkCard => manifest.NetworkCard;
        public string FixtureProbe => manifest.FixtureProbe;
        public IEnumerable<string> Programs => manifest.Programs.Keys;
        public string[] Companions => manifest.Companions;
        public string SourceCommit => source.Commit;
        public int FixtureVersion => source.FixtureVersion;
        internal string KitRevision => source.Hashes[Companions[0]].Substring(0, 12);
        internal string SourcePatch => source.SourcePatch;
        public string Description(string program) => manifest.Programs[program];

        public BundledKit(string directory)
        {
            DirectoryPath = directory;
            manifest = Read<KitManifest>(Path.Combine(directory, "launcher-kit.json"));
            source = Read<KitSource>(Path.Combine(directory, "source.json"));
            if (manifest.Programs == null || manifest.Programs.Count == 0 || manifest.Companions == null ||
                manifest.Documentation == null || source.Hashes == null)
                throw new InvalidDataException("Incomplete bundled kit metadata in " + directory);
            CheckFileName(manifest.ExportFolder);
        }

        public override string ToString() => Name;

        internal Dictionary<string, byte[]> ReadExportFiles() => ReadVerifiedFiles(Programs.Concat(Companions).Concat(manifest.Documentation));

        internal Dictionary<string, byte[]> ReadVerifiedFiles(IEnumerable<string> names)
        {
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            using (var sha = SHA256.Create())
            {
                foreach (var name in names)
                {
                    CheckFileName(name);
                    var bytes = File.ReadAllBytes(Path.Combine(DirectoryPath, name));
                    var hash = BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "");
                    if (!source.Hashes.TryGetValue(name, out var expected) ||
                        !string.Equals(hash, expected, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Installed kit file failed verification: " + name +
                            ". Repair the launcher installation.");
                    files.Add(name, bytes);
                }
            }
            return files;
        }

        internal static string[] Conflicts(string folder, Dictionary<string, byte[]> files)
        {
            if (File.Exists(folder)) return new[] { Path.GetFileName(folder) };
            return files.Where(file =>
            {
                var path = Path.Combine(folder, file.Key);
                return Directory.Exists(path) || (File.Exists(path) && !File.ReadAllBytes(path).SequenceEqual(file.Value));
            }).Select(file => file.Key).ToArray();
        }

        internal static void CopyTo(string folder, Dictionary<string, byte[]> files)
        {
            if (Conflicts(folder, files).Length != 0)
                throw new IOException("The destination changed. Choose a folder and try again.");
            Directory.CreateDirectory(folder);
            foreach (var file in files)
            {
                var path = Path.Combine(folder, file.Key);
                if (File.Exists(path)) continue;
                var temporary = Path.Combine(folder, Guid.NewGuid().ToString("N") + ".tmp");
                try
                {
                    using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write))
                        stream.Write(file.Value, 0, file.Value.Length);
                    File.Move(temporary, path);
                }
                finally { File.Delete(temporary); }
            }
        }

        internal static string ExportTexElecTimingPair(string parent, IPEndPoint endpoint, BundledKit native, BundledKit sockets)
        {
            var first = native.ReadExportFiles();
            var second = sockets.ReadExportFiles();
            var config = Encoding.ASCII.GetBytes("@" + endpoint + "\r\n");
            first.Add("FIXTURE.CFG", config);
            second.Add("FIXTURE.CFG", config);
            second.Add("CARD.CFG", CardConfig(false));

            string basePath = Path.Combine(parent, "GOPHER-TIMING-TEXELEC");
            string destination = basePath;
            for (int suffix = 2; Directory.Exists(destination) || File.Exists(destination); suffix++)
                destination = basePath + "-" + suffix;
            CopyTo(Path.Combine(destination, "NATIVE"), first);
            CopyTo(Path.Combine(destination, "SOCKETS"), second);
            return destination;
        }

        internal static byte[] CardConfig(bool useCalypso) => Encoding.ASCII.GetBytes(useCalypso ? "C" : "T");

        internal static void WriteFixtureConfig(string folder, IPEndPoint endpoint) =>
            WriteDiagnosticConfig(folder, endpoint, GopherSuite.Comparison);

        internal static void WriteDiagnosticConfig(string folder, IPEndPoint endpoint, GopherSuite suite)
        {
            var path = Path.Combine(folder, "FIXTURE.CFG");
            var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, (suite == GopherSuite.Transfer ? "!" : "@") + endpoint + "\r\n", Encoding.ASCII);
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
            }
            finally { File.Delete(temporary); }
        }

        private static void CheckFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name) || name == "." || name == ".." ||
                name.IndexOfAny(Path.GetInvalidFileNameChars()) != -1 || Path.GetFileName(name) != name)
                throw new InvalidDataException("Invalid bundled kit filename: " + name);
        }

        private static T Read<T>(string path)
        {
            using (var stream = File.OpenRead(path))
                return (T)new DataContractJsonSerializer(typeof(T),
                    new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true }).ReadObject(stream);
        }

        [DataContract]
        private sealed class KitManifest
        {
            [DataMember(Name = "name")] public string Name { get; set; }
            [DataMember(Name = "export_folder")] public string ExportFolder { get; set; }
            [DataMember(Name = "portable_sockets")] public bool PortableSockets { get; set; }
            [DataMember(Name = "network_card")] public string NetworkCard { get; set; }
            [DataMember(Name = "fixture_probe")] public string FixtureProbe { get; set; }
            [DataMember(Name = "emulator")] public string Emulator { get; set; }
            [DataMember(Name = "programs")] public Dictionary<string, string> Programs { get; set; }
            [DataMember(Name = "companions")] public string[] Companions { get; set; }
            [DataMember(Name = "documentation")] public string[] Documentation { get; set; }
        }

        [DataContract]
        private sealed class KitSource
        {
            [DataMember(Name = "commit")] public string Commit { get; set; }
            [DataMember(Name = "source_patch")] public string SourcePatch { get; set; }
            [DataMember(Name = "fixture_version")] public int FixtureVersion { get; set; }
            [DataMember(Name = "sha256")] public Dictionary<string, string> Hashes { get; set; }
        }
    }
}
