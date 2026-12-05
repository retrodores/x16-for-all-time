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
            var texElec = new BundledKit(BundledGopher);
            var calypso = new BundledKit(Path.Combine(Path.GetDirectoryName(BundledGopher), "GopherCalypso"));
            var sockets = new BundledKit(Path.Combine(Path.GetDirectoryName(BundledGopher), "GopherSockets"));
            var cards = new[] { texElec, calypso };
            var card = new ComboBox { Name = "GopherNetworkCard", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            card.Items.AddRange(cards.Select(kit => (object)kit.NetworkCard).ToArray());
            var access = new ComboBox { Name = "GopherAccessMethod", DropDownStyle = ComboBoxStyle.DropDownList };
            access.Items.AddRange(new object[] { "Native driver", "Portable sockets" });
            access.SelectedIndex = 0;
            var enableBothCards = new CheckBox { Name = "GopherEnableBothCards", Text = "Enable both emulator cards", AutoSize = true };
            var program = new ComboBox { Name = "GopherDiagnostic", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            var emulatorPicker = new ComboBox { Name = "GopherEmulator", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            var both = Button("Run on both cards");
            var upgrade = Button("Install or update overlay…");
            var results = new Label { Name = "GopherGuestResults", AutoSize = true };
            bool checking = false;
            string probeOutput = null;
            BundledKit CurrentCard() => cards[card.SelectedIndex];
            BundledKit CurrentKit() => access.SelectedIndex == 1 ? sockets : CurrentCard();
            bool BothEnabled() => CurrentKit().PortableSockets && enableBothCards.Checked;
            bool IsProbe() => (string)program.SelectedItem == CurrentKit().FixtureProbe;
            Emulator[] Eligible(BundledKit kit) => store.Data.Emulators.Where(item =>
                item.UpstreamOptions && File.Exists(item.Exe) &&
                (BothEnabled() ? item.SupportsCalypsoCard && item.SupportsSerialCard :
                    kit == calypso ? item.SupportsCalypsoCard : item.SupportsSerialCard)).ToArray();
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
            var output = Button("Open output folder", () => Attempt(() => OpenRunDirectory(probeOutput ?? gopherOutput)));
            var config = Button("Write FIXTURE.CFG…");
            Action lastAction = null;

            void RefreshServerControls()
            {
                bool listening = gopher != null;
                var selectedEmulator = (Emulator)emulatorPicker.SelectedItem;
                var emulators = Eligible(CurrentCard());
                if (!emulatorPicker.Items.Cast<Emulator>().SequenceEqual(emulators))
                {
                    emulatorPicker.Items.Clear();
                    emulatorPicker.Items.AddRange(emulators);
                    if (emulators.Length > 0)
                        emulatorPicker.SelectedItem = emulators.FirstOrDefault(item => item.Id == selectedEmulator?.Id) ?? emulators[0];
                }
                card.Enabled = access.Enabled = program.Enabled = emulatorPicker.Enabled = enableBothCards.Enabled = !checking;
                enableBothCards.Visible = CurrentKit().PortableSockets;
                upgrade.Visible = emulators.Length == 0;
                both.Visible = IsProbe();
                both.Enabled = !checking && !launching && cards.All(kit => Eligible(kit).Length > 0);
                refreshAddresses.Enabled = address.Enabled = !listening && lan.Checked;
                port.Enabled = start.Enabled = lan.Enabled = existing.Enabled = atGetTiming.Enabled = !listening;
                bundled.Enabled = !listening && gopherKit != null;
                copyEndpoint.Enabled = config.Enabled = listening;
                stop.Enabled = listening && !checking;
                output.Enabled = Directory.Exists(probeOutput ?? gopherOutput);
                runDiagnostic.Enabled = !launching && !checking && emulators.Length > 0;
                runDiagnostic.Text = listening ? "Run diagnostic" : "Start and run";
                endpoint.Text = listening ? gopher.Endpoint + "   ·   Fixture v" + gopher.Version : "Stopped";
                retry.Enabled = lastAction != null;
                try
                {
                    paths.Text = probeOutput ?? (listening ? gopherOutput : ResolveGopherOutput());
                    kitStatus.Text = CurrentKit() != texElec || IsProbe() ?
                        CurrentKit().Name + " · Gopher fixture v1" :
                        gopherKit == null ? "Bundled kit · Gopher fixture v1" : DescribeExternalGopherKit();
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
                var folder = probeOutput ?? gopherOutput;
                BundledKit.WriteFixtureConfig(folder, gopher.Endpoint);
                status.Text = "Wrote " + Path.Combine(folder, "FIXTURE.CFG");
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
            async Task LaunchDiagnostic(BundledKit kit, BundledKit selectedCard, string programName, Emulator emulator)
            {
                bool probe = programName == kit.FixtureProbe;
                StartListener();
                string folder = gopherOutput;
                if (probe || kit != texElec)
                {
                    folder = Path.Combine(gopherOutput, kit.ExportFolder + "-" + Guid.NewGuid().ToString("N").Substring(0, 8));
                    var files = kit.ReadExportFiles();
                    if (kit.PortableSockets) files.Add("CARD.CFG", BundledKit.CardConfig(selectedCard == calypso));
                    BundledKit.CopyTo(folder, files);
                    probeOutput = folder;
                }
                else probeOutput = null;
                BundledKit.WriteFixtureConfig(folder, gopher.Endpoint);
                string path = Path.Combine(folder, programName);
                var settings = new Profile { AutoRun = true, EnableSerialCard = BothEnabled() || selectedCard == texElec,
                    EnableCalypsoCard = BothEnabled() || selectedCard == calypso, Extra = "", Cpu = "-c02", Mhz = "8", Scale = "2", FsRoot = folder };
                var request = Launch.Prepare(emulator, settings, path, true);
                Log("Launching " + programName + " · " + selectedCard.NetworkCard + " · " + access.Text + " · " + emulator.Name + " · " + folder);
                var entry = new RunHistoryEntry { Name = Path.GetFileNameWithoutExtension(path), Path = path,
                    Mode = "Servers", NetworkCard = selectedCard.NetworkCard, NetworkAccess = access.Text };
                launching = true;
                try
                {
                    await StartPreparedProgram(request, message => status.Text = message,
                        entry: entry.WithSettings(emulator, settings));
                }
                finally { launching = false; RefreshPreview(); }
                if (!probe) return;

                string logPath = Path.Combine(folder, kit.PortableSockets ? "GOPHER.LOG" : "FIXTURE.LOG");
                for (int seconds = 0; seconds < 25 && !IsDisposed; seconds++)
                {
                    try
                    {
                        if (File.Exists(logPath))
                        {
                            string line = File.ReadAllText(logPath).Trim();
                            string summary = line;
                            if (kit.PortableSockets)
                            {
                                var records = line.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                                string backend = records.FirstOrDefault(record => record.Contains("ACTIVE BACKEND "));
                                string verdict = records.LastOrDefault(record => record.Contains("RECONNECT PASS") || record.Contains("FAIL "));
                                if (backend == null || (verdict == null && backend.Contains(" INIT STATUS 0"))) summary = null;
                                else summary = backend + (verdict == null ? "" : " · " + verdict);

                            }
                            if (summary != null && (kit.PortableSockets || line.Contains("PASS 40 BYTES CHECKSUM 52824") ||
                                line.StartsWith("FAIL:", StringComparison.Ordinal)))
                            {
                                string result = selectedCard.NetworkCard + " · Guest " + summary;
                                results.Text += (results.Text.Length == 0 ? "" : Environment.NewLine) + result;
                                Log(result);
                                return;
                            }
                        }
                    }
                    catch (IOException) { } // The guest may still be closing the file.
                    await Task.Delay(1000);
                }
                if (IsDisposed) return;
                string missing = selectedCard.NetworkCard + " · No guest result. Check the emulator and " + folder;
                results.Text += (results.Text.Length == 0 ? "" : Environment.NewLine) + missing;
                Log(missing);
            }

            Task RunDiagnostics(bool compare) => Execute(async () =>
            {
                if (launching || checking) return;
                var kit = CurrentKit();
                var emulator = (Emulator)emulatorPicker.SelectedItem;
                if (emulator == null) throw new InvalidOperationException("Choose a compatible emulator.");
                checking = true;
                results.Text = "";
                RefreshServerControls();
                try
                {
                    if (compare)
                    {
                        var other = CurrentCard() == texElec ? calypso : texElec;
                        var otherKit = kit.PortableSockets ? kit : other;
                        var otherEmulator = Eligible(other).FirstOrDefault(item => item.Id == emulator.Id) ??
                            Eligible(other).FirstOrDefault();
                        if (otherEmulator == null) throw new InvalidOperationException("Register an emulator for " + other.NetworkCard + ".");
                        await LaunchDiagnostic(kit, CurrentCard(), kit.FixtureProbe, emulator);
                        if (!IsDisposed) await LaunchDiagnostic(otherKit, other, otherKit.FixtureProbe, otherEmulator);
                    }
                    else await LaunchDiagnostic(kit, CurrentCard(), (string)program.SelectedItem, emulator);
                }
                finally { checking = false; }
            }, "Launching the diagnostic");

            runDiagnostic.Click += async (sender, args) => await RunDiagnostics(false);
            both.Click += async (sender, args) => await RunDiagnostics(true);
            upgrade.Click += (sender, args) =>
            {
                ShowInstall();
                RefreshServerControls();
            };

            void PopulatePrograms()
            {
                var kit = CurrentKit();
                probeOutput = null;
                program.Items.Clear();
                program.Items.AddRange(kit.Programs.Cast<object>().ToArray());
                program.SelectedIndex = 0;
            }
            card.SelectedIndex = store.Data.GopherNetworkCard == calypso.NetworkCard ? 1 : 0;
            PopulatePrograms();
            card.SelectedIndexChanged += (sender, args) =>
            {
                store.Save(data => data.GopherNetworkCard = CurrentCard().NetworkCard);
                PopulatePrograms();
            };
            access.SelectedIndexChanged += (sender, args) => PopulatePrograms();
            enableBothCards.CheckedChanged += (sender, args) => RefreshServerControls();
            program.SelectedIndexChanged += (sender, args) =>
            {
                if (program.SelectedItem == null) return;
                probeOutput = null;
                comparisonMode.Text = (string)program.SelectedItem == "GDIAG.PRG" ||
                    (string)program.SelectedItem == "GCOMPARE.PRG" ? "Local fixture comparison · ZiModem" : "";
                RefreshServerControls();
            };
            pages.SelectedIndexChanged += (sender, args) =>
            {
                if (pages.SelectedTab == page) RefreshServerControls();
            };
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
            AddRow(body, Pair("Network card", card));
            AddRow(body, Pair("Access method", access, enableBothCards));
            AddRow(body, Pair("Emulator", emulatorPicker, upgrade));
            AddRow(body, Pair("Program", program, runDiagnostic, both));
            AddRow(body, results);
            WrapText(results, body);
            AddRow(body, Pair("Output folder", paths));
            AddRow(body, kitStatus);
            WrapText(kitStatus, body);
            AddRow(body, comparisonMode);
            AddRow(body, Flow(output, existing, bundled, config));
            AddRow(body, Flow(Button("Bundled programs…", () => Attempt(() => BundledKitsForm.Show(this,
                    gopher != null && !IPAddress.IsLoopback(gopher.Endpoint.Address) ? gopher.Endpoint : null, CurrentCard().NetworkCard, CurrentKit().PortableSockets))),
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
