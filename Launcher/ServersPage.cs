using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace CommanderX16
{
    internal sealed partial class MainForm
    {
        private GopherFixtureServer gopher;
        private string gopherOutput;
        private string gopherKit;
        private string gopherTranscript;
        private static string BundledGopher => Path.Combine(Path.GetDirectoryName(typeof(MainForm).Assembly.Location), "DiagnosticKits", "Gopher");

        private void BuildServersPage(TabPage page)
        {
            var body = PageBody(page);
            var address = new ComboBox
            {
                Name = "GopherLanAddress", AccessibleName = "LAN adapter or IPv4 address",
                Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDown
            };
            var refreshAddresses = Button("Refresh adapters");
            var lan = new CheckBox { Text = "Allow physical X16 on LAN", AutoSize = true };
            var atGetTiming = new CheckBox { Text = "Trace AT&G response timing", AutoSize = true };
            var port = new NumericUpDown { Maximum = 65535 };
            var endpoint = new Label { Text = "Stopped", AutoSize = true };
            endpoint.AccessibleName = "Gopher endpoint";
            var status = new Label { AutoSize = true, Name = "GopherStatus" };
            var paths = new TextBox { ReadOnly = true, Dock = DockStyle.Fill, Name = "GopherOutputPath" };
            var comparisonMode = new Label { AutoSize = true };
            var kitStatus = new Label { AutoSize = true, Name = "GopherKitStatus" };
            var program = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            program.Items.AddRange(new object[] { "GTIMING.PRG", "GDIAG.PRG", "GCOMPARE.PRG", "GOPHER.PRG" });
            program.SelectedIndexChanged += (sender, args) =>
                comparisonMode.Text = (string)program.SelectedItem == "GDIAG.PRG" ||
                    (string)program.SelectedItem == "GCOMPARE.PRG" ? "Local fixture comparison" : "";
            program.SelectedIndex = 0;
            var transcript = new TextBox { ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, Dock = DockStyle.Fill };
            var autoScroll = new CheckBox { Text = "Auto-scroll", Checked = true, AutoSize = true };
            var start = Button("Start");
            var stop = Button("Stop");
            var runDiagnostic = Button("Start and run");
            var retry = Button("Retry");
            var existing = Button("Use existing kit…");
            var bundled = Button("Use bundled kit");
            var copyEndpoint = Button("Copy endpoint", () => Attempt(() => Clipboard.SetText(gopher.Endpoint.ToString())));
            var output = Button("Open output folder", () => Attempt(() => OpenRunDirectory(gopherOutput)));
            var config = Button("Write FIXTURE.CFG…");
            Action lastAction = null;

            void RefreshServerControls()
            {
                bool listening = gopher != null;
                refreshAddresses.Enabled = address.Enabled = !listening && lan.Checked;
                port.Enabled = start.Enabled = lan.Enabled = existing.Enabled = atGetTiming.Enabled = !listening;
                bundled.Enabled = !listening && gopherKit != null;
                stop.Enabled = copyEndpoint.Enabled = config.Enabled = listening;
                output.Enabled = gopherOutput != null && Directory.Exists(gopherOutput);
                runDiagnostic.Enabled = !launching;
                runDiagnostic.Text = listening ? "Run diagnostic" : "Start and run";
                endpoint.Text = listening ? gopher.Endpoint + "   ·   Fixture v" + gopher.Version : "Stopped";
                retry.Enabled = lastAction != null;
                try
                {
                    paths.Text = listening ? gopherOutput : ResolveGopherOutput();
                    kitStatus.Text = gopherKit == null ? "Bundled kit · Gopher fixture v1" : DescribeExternalGopherKit();
                }
                catch (Exception error)
                {
                    paths.Text = gopherKit ?? "";
                    kitStatus.Text = error.Message;
                }
            }

            void Log(string line)
            {
                string entry = "[" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz") + "] " + line + Environment.NewLine;
                if (gopherTranscript != null)
                {
                    try { File.AppendAllText(gopherTranscript, entry); }
                    catch (IOException error) { status.Text = "Could not write transcript. " + error.Message; }
                    catch (UnauthorizedAccessException error) { status.Text = "Could not write transcript. " + error.Message; }
                }
                int selection = transcript.SelectionStart;
                int length = transcript.SelectionLength;
                transcript.AppendText(entry);
                if (autoScroll.Checked) transcript.ScrollToCaret();
                else transcript.Select(selection, length);
            }

            void ReportFromListener(string line)
            {
                if (IsDisposed || !IsHandleCreated) return;
                try { BeginInvoke(new Action(() => Log(line))); }
                catch (InvalidOperationException) { }
            }

            IPAddress SelectedLanAddress()
            {
                if (address.SelectedItem is GopherLanAddress selection && address.Text == selection.ToString())
                    return selection.Address;
                return IPAddress.TryParse(address.Text.Trim(), out var typed) ? typed : null;
            }

            void RefreshLanAddresses()
            {
                var previous = SelectedLanAddress();
                address.BeginUpdate();
                try
                {
                    var addresses = GopherLanAddresses();
                    address.Items.Clear();
                    address.Items.AddRange(addresses);
                    address.Text = "";
                    if (addresses.Length == 0)
                    {
                        status.Text = "No active LAN IPv4 address was found. Check the PC's connection and refresh adapters.";
                        return;
                    }

                    address.SelectedItem = addresses.FirstOrDefault(item => item.Address.Equals(previous)) ?? addresses[0];
                    status.Text = "";
                }
                catch (NetworkInformationException error)
                {
                    status.Text = "Could not list network adapters. Enter the PC's LAN IPv4 address. " + error.Message;
                }
                finally { address.EndUpdate(); }
            }

            void StartListener()
            {
                if (gopher != null) return;
                var bind = lan.Checked ? SelectedLanAddress() : IPAddress.Loopback;
                if (lan.Checked && !IsGopherLanAddress(bind))
                    throw new InvalidOperationException("Choose a LAN adapter or enter its IPv4 address. LAN mode needs an address other devices can reach.");

                gopherOutput = PrepareGopherOutput();
                string fixture = Path.Combine(BundledGopher, "fixture.json");
                gopherTranscript = Path.Combine(gopherOutput,
                    "Gopher-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N") + ".log");
                using (File.Open(gopherTranscript, FileMode.CreateNew, FileAccess.Write)) { }
                try
                {
                    gopher = new GopherFixtureServer(fixture, bind, (int)port.Value, ReportFromListener, atGetTiming.Checked);
                }
                catch (SocketException error) when (error.SocketErrorCode == SocketError.AddressNotAvailable)
                {
                    throw new InvalidOperationException("The PC cannot bind to " + bind +
                        ". Refresh adapters and choose one of the listed addresses.", error);
                }
                RefreshServerControls();
                Log("Listening on " + gopher.Endpoint + ". " + (atGetTiming.Checked ? "AT&G timing profile. " : "") + "Transcript " + gopherTranscript);
            }

            void WriteConfig()
            {
                BundledKit.WriteFixtureConfig(gopherOutput, gopher.Endpoint);
                status.Text = "Wrote " + Path.Combine(gopherOutput, "FIXTURE.CFG");
            }

            async Task Execute(Func<Task> action, string operation)
            {
                status.Text = "";
                lastAction = null;
                try { await action(); }
                catch (Exception error)
                {
                    status.Text = operation + " failed. " + error.Message;
                    lastAction = () => _ = Execute(action, operation);
                }
                finally { RefreshServerControls(); }
            }

            start.Click += async (sender, args) => await Execute(() =>
            {
                StartListener();
                return Task.CompletedTask;
            }, "Starting the Gopher fixture");
            runDiagnostic.Click += async (sender, args) => await Execute(async () =>
            {
                if (launching) return;
                var emulator = store.Data.Emulators.FirstOrDefault(item =>
                    item.UpstreamOptions && item.SupportsSerialCard && File.Exists(item.Exe));
                if (emulator == null)
                    throw new InvalidOperationException("Install or register an R49 Serial/Network overlay on the Emulators tab.");
                StartListener();
                WriteConfig();
                string path = Path.Combine(gopherOutput, (string)program.SelectedItem);
                var settings = new Profile { AutoRun = true, EnableSerialCard = true, Extra = "",
                    Cpu = "-c02", Mhz = "8", Scale = "2", FsRoot = gopherOutput };
                var request = Launch.Prepare(emulator, settings, path, true);
                launching = true;
                RefreshServerControls();
                try
                {
                    var entry = new RunHistoryEntry { Name = Path.GetFileNameWithoutExtension(path), Path = path, Mode = "Servers" };
                    await StartPreparedProgram(request, message => status.Text = message,
                        entry: entry.WithSettings(emulator, settings));
                }
                finally { launching = false; RefreshPreview(); }
            }, "Launching the diagnostic");
            stop.Click += (sender, args) =>
            {
                StopGopherListener();
                Log("Stopped");
                RefreshServerControls();
            };
            config.Click += async (sender, args) => await Execute(() =>
            {
                WriteConfig();
                return Task.CompletedTask;
            }, "Writing FIXTURE.CFG");
            retry.Click += (sender, args) => lastAction?.Invoke();
            lan.CheckedChanged += (sender, args) =>
            {
                if (lan.Checked) RefreshLanAddresses();
                else status.Text = "";
                RefreshServerControls();
            };
            refreshAddresses.Click += (sender, args) => RefreshLanAddresses();
            existing.Click += (sender, args) =>
            {
                using (var picker = new FolderBrowserDialog { Description = "Choose an existing Gopher diagnostic kit" })
                {
                    if (picker.ShowDialog(this) != DialogResult.OK) return;
                    gopherOutput = gopherKit = picker.SelectedPath;
                }
                RefreshServerControls();
            };
            bundled.Click += (sender, args) =>
            {
                gopherKit = gopherOutput = null;
                RefreshServerControls();
            };
            transcript.KeyDown += (sender, args) =>
            {
                if (args.KeyData != (Keys.Control | Keys.V)) return;
                args.SuppressKeyPress = true;
                Attempt(() => { if (Clipboard.ContainsText()) Log("Note: " + Clipboard.GetText()); });
            };
            FormClosed += (sender, args) => StopGopherListener();

            AddRow(body, new Label { Text = "Gopher diagnostics", AutoSize = true });
            AddRow(body, Flow(lan, new Label { Text = "Port (0 = automatic)", AutoSize = true }, port, start, stop));
            AddRow(body, Pair("LAN adapter or IPv4", address, refreshAddresses));
            AddRow(body, Flow(endpoint, copyEndpoint, atGetTiming));
            AddRow(body, Pair("Diagnostic", program, runDiagnostic));
            AddRow(body, Pair("Output folder", paths));
            AddRow(body, kitStatus);
            WrapText(kitStatus, body);
            AddRow(body, comparisonMode);
            AddRow(body, Flow(output, existing, bundled, config));
            AddRow(body, Flow(Button("Bundled programs…", () => Attempt(() => BundledKitsForm.Show(this,
                    gopher != null && !IPAddress.IsLoopback(gopher.Endpoint.Address) ? gopher.Endpoint : null))),
                Button("Copy all", () => Attempt(() => { if (transcript.TextLength > 0) Clipboard.SetText(transcript.Text); })), autoScroll));
            AddRow(body, transcript, SizeType.Percent, 100);
            AddRow(body, Flow(status, retry));
            RefreshServerControls();
        }

        private static bool IsGopherLanAddress(IPAddress address) =>
            address != null && address.AddressFamily == AddressFamily.InterNetwork &&
            !IPAddress.IsLoopback(address) && address.GetAddressBytes()[0] > 0 && address.GetAddressBytes()[0] < 224;

        private static GopherLanAddress[] GopherLanAddresses()
        {
            return NetworkInterface.GetAllNetworkInterfaces()
                .Where(adapter => adapter.OperationalStatus == OperationalStatus.Up &&
                    adapter.NetworkInterfaceType != NetworkInterfaceType.Loopback)
                .SelectMany(adapter =>
                {
                    var properties = adapter.GetIPProperties();
                    bool hasGateway = properties.GatewayAddresses.Any(gateway => IsGopherLanAddress(gateway.Address));
                    return properties.UnicastAddresses.Where(item => IsGopherLanAddress(item.Address))
                        .Select(item => new GopherLanAddress(adapter.Name, item.Address, hasGateway));
                })
                .OrderByDescending(item => item.HasGateway)
                .ThenBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToArray();
        }

        private sealed class GopherLanAddress
        {
            public string Name { get; }
            public IPAddress Address { get; }
            public bool HasGateway { get; }

            public GopherLanAddress(string name, IPAddress address, bool hasGateway)
            {
                Name = name;
                Address = address;
                HasGateway = hasGateway;
            }

            public override string ToString() => Name + " · " + Address;
        }

        private void StopGopherListener()
        {
            gopher?.Dispose();
            gopher = null;
        }

        private string DescribeExternalGopherKit()
        {
            var kit = new BundledKit(BundledGopher);
            var files = kit.ReadVerifiedFiles(kit.Programs.Concat(kit.Companions).Concat(new[] { "fixture.json" }));
            var differences = files.Where(file =>
            {
                var path = Path.Combine(gopherKit, file.Key);
                if (!File.Exists(path)) return file.Key != "fixture.json";
                return !File.ReadAllBytes(path).SequenceEqual(file.Value);
            }).Select(file => file.Key).ToArray();
            if (differences.Length == 0) return "External kit · Matches bundled programs";
            return "External kit differs from bundled files (" + string.Join(", ", differences) +
                "). Stop the server and choose Use bundled kit to run the updated diagnostics.";
        }

        private string ResolveGopherOutput(bool prepare = false)
        {
            if (gopherKit != null) return gopherKit;
            var kit = new BundledKit(BundledGopher);
            var files = kit.ReadExportFiles();
            files.Add("fixture.json", kit.ReadVerifiedFiles(new[] { "fixture.json" })["fixture.json"]);
            var path = Path.Combine(RunFoldersRoot, "Gopher diagnostics");
            if (BundledKit.Conflicts(path, files).Length != 0)
            {
                var revised = path + " " + kit.KitRevision;
                path = revised;
                for (int suffix = 2; BundledKit.Conflicts(path, files).Length != 0; suffix++)
                    path = revised + "-" + suffix;
            }
            if (prepare) BundledKit.CopyTo(path, files);
            return path;
        }

        private string PrepareGopherOutput() => ResolveGopherOutput(prepare: true);
    }
}
