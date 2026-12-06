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
        private Action<RunHistoryEntry> restoreGopherListener;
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
            var targetPicker = new ComboBox { Name = "GopherRunTarget", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            var texElecOnly = new GopherRunTarget("TexElec");
            var calypsoOnly = new GopherRunTarget("Calypso", calypso: true);
            var compareCards = new GopherRunTarget("Compare TexElec and Calypso", compare: true);
            var compareDrivers = new GopherRunTarget("Compare native and sockets on this card", compare: true, compareDrivers: true);
            var useTexElecWithBoth = new GopherRunTarget("Both installed · use TexElec", bothInstalled: true);
            var useCalypsoWithBoth = new GopherRunTarget("Both installed · use Calypso", calypso: true, bothInstalled: true);
            var compareWithBoth = new GopherRunTarget("Both installed · test each in turn", bothInstalled: true, compare: true);
            bool preferCalypso = store.Data.GopherNetworkCard == calypso.NetworkCard;
            bool updatingPickers = false;
            var access = new ComboBox { Name = "GopherAccessMethod", DropDownStyle = ComboBoxStyle.DropDownList };
            access.Items.AddRange(new object[] { "Native driver", "Portable sockets" });
            access.SelectedIndex = 0;
            var program = new ComboBox { Name = "GopherDiagnostic", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            var emulatorPicker = new ComboBox { Name = "GopherEmulator", DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            var upgrade = Button("Install or update overlay…");
            var results = new Label { Name = "GopherGuestResults", AutoSize = true };
            bool checking = false;
            string probeOutput = null;
            string runName = null;
            string plannedRoot = null;
            GopherRunTarget CurrentTarget() => (GopherRunTarget)targetPicker.SelectedItem;
            BundledKit CurrentCard() => preferCalypso ? calypso : texElec;
            BundledKit CurrentKit() => access.SelectedIndex == 1 ? sockets : CurrentCard();
            bool BothEnabled() => CurrentTarget().BothInstalled;
            GopherSuite Suite(string file) => file == "GDIAG.PRG" ? GopherSuite.Transfer :
                file == "GTIMING.PRG" ? GopherSuite.Timing : file == "GCOMPARE.PRG" ? GopherSuite.Comparison :
                file == "GOPHER.PRG" ? GopherSuite.Browser : GopherSuite.Probe;
            string ProgramName(BundledKit kit, GopherSuite suite) => suite == GopherSuite.Probe ? kit.FixtureProbe :
                suite == GopherSuite.Transfer ? "GDIAG.PRG" : suite == GopherSuite.Timing ? "GTIMING.PRG" :
                suite == GopherSuite.Comparison ? "GCOMPARE.PRG" : "GOPHER.PRG";
            GopherSuite CurrentSuite() => Suite((string)program.SelectedItem);
            string RouteName(BundledKit kit, BundledKit selectedCard) =>
                (selectedCard == calypso ? "Calypso" : "TexElec") + (kit.PortableSockets ? "-sockets" : "-native");
            string RouteFolder(string root, BundledKit kit, BundledKit selectedCard) =>
                Path.Combine(root, RouteName(kit, selectedCard));
            program.FormattingEnabled = true;
            program.Format += (sender, args) =>
            {
                string file = (string)args.ListItem;
                string title;
                switch (Suite(file))
                {
                    case GopherSuite.Transfer: title = "Transfer diagnostics"; break;
                    case GopherSuite.Timing: title = "Timing matrix"; break;
                    case GopherSuite.Comparison: title = "Fixture comparison"; break;
                    case GopherSuite.Browser: title = "Gopher browser"; break;
                    default: title = "Quick probe"; break;
                }
                args.Value = title + " (" + Path.GetFileNameWithoutExtension(file) + ")";
            };
            Emulator[] Eligible(BundledKit kit) => store.Data.Emulators.Where(item =>
                item.UpstreamOptions && File.Exists(item.Exe) &&
                (BothEnabled() ? item.SupportsCalypsoCard && item.SupportsSerialCard :
                    kit == calypso ? item.SupportsCalypsoCard : item.SupportsSerialCard)).ToArray();
            var transcript = new TextBox { ReadOnly = true, Multiline = true, ScrollBars = ScrollBars.Both,
                WordWrap = false, Dock = DockStyle.Fill };
            var autoScroll = new CheckBox { Text = "Auto-scroll", Checked = true, AutoSize = true };
            var start = Button("Start");
            var stop = Button("Stop");
            var runDiagnostic = Button("Run");
            runDiagnostic.Name = "GopherRun";
            var retry = Button("Retry");
            var existing = Button("Use existing kit…");
            var bundled = Button("Use bundled kit");
            var copyEndpoint = Button("Copy endpoint", () => Attempt(() => Clipboard.SetText(gopher.Endpoint.ToString())));
            var output = Button("Open last output folder", () => Attempt(() => OpenRunDirectory(probeOutput ?? gopherOutput)));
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
                targetPicker.Enabled = access.Enabled = program.Enabled = emulatorPicker.Enabled = !checking;
                var target = CurrentTarget();
                bool compatible = emulators.Length > 0 &&
                    (!target.Compare || target.CompareDrivers || cards.All(kit => Eligible(kit).Length > 0));
                upgrade.Visible = !compatible;
                refreshAddresses.Enabled = address.Enabled = !listening && lan.Checked;
                port.Enabled = start.Enabled = lan.Enabled = existing.Enabled = atGetTiming.Enabled = !listening;
                bundled.Enabled = !listening && gopherKit != null;
                copyEndpoint.Enabled = config.Enabled = listening;
                stop.Enabled = listening && !checking;
                output.Enabled = Directory.Exists(probeOutput ?? gopherOutput);
                runDiagnostic.Enabled = !launching && !checking && compatible;
                string selectedCard = preferCalypso ? calypsoOnly.Label : texElecOnly.Label;
                string action = target.CompareDrivers ? "Compare drivers (2 runs)" :
                    target.Compare ? "Compare cards (2 runs)" : "Run with " + selectedCard;
                if (!listening)
                    action = target.Compare ? "Start listener and compare (2 runs)" : "Start listener and run with " + selectedCard;
                runDiagnostic.Text = action;
                config.Enabled = listening && !checking;
                endpoint.Text = listening ? gopher.Endpoint + "   ·   Fixture v" + gopher.Version : "Stopped";
                retry.Enabled = lastAction != null;
                try
                {
                    plannedRoot = Path.Combine(listening ? gopherOutput : ResolveGopherOutput(), runName);
                    paths.Text = checking && probeOutput != null ? probeOutput :
                        target.Compare ? plannedRoot : RouteFolder(plannedRoot, CurrentKit(), CurrentCard());
                    kitStatus.Text = CurrentKit() != texElec || CurrentSuite() == GopherSuite.Probe ?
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

            void StartListener(IPEndPoint saved = null, string savedTranscript = null, bool savedTrace = false)
            {
                if (gopher != null)
                {
                    if (saved != null && (!gopher.Endpoint.Equals(saved) || gopher.TraceAtGetTiming != savedTrace))
                        throw new InvalidOperationException("Stop the current listener before replaying the saved fixture at " + saved + ".");
                    return;
                }
                var bind = saved?.Address ?? (lan.Checked ? SelectedLanAddress() : IPAddress.Loopback);
                if (saved == null && lan.Checked && !IsGopherLanAddress(bind))
                    throw new InvalidOperationException("Choose a LAN adapter or enter its IPv4 address. LAN mode needs an address other devices can reach.");

                gopherOutput = PrepareGopherOutput();
                if (saved == null) probeOutput = null;
                string fixture = Path.Combine(BundledGopher, "fixture.json");
                gopherTranscript = savedTranscript ?? Path.Combine(gopherOutput,
                    "Gopher-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N") + ".log");
                using (File.Open(gopherTranscript, FileMode.Append, FileAccess.Write)) { }
                try
                {
                    gopher = new GopherFixtureServer(fixture, bind, saved?.Port ?? (int)port.Value, ReportFromListener, saved == null ? atGetTiming.Checked : savedTrace);
                }
                catch (SocketException error) when (error.SocketErrorCode == SocketError.AddressNotAvailable)
                {
                    throw new InvalidOperationException("The PC cannot bind to " + bind +
                        ". Refresh adapters and choose one of the listed addresses.", error);
                }
                RefreshServerControls();
                Log("Listening on " + gopher.Endpoint + ". " + (gopher.TraceAtGetTiming ? "AT&G timing profile. " : "") + "Transcript " + gopherTranscript);
            }

            restoreGopherListener = entry =>
            {
                if (string.IsNullOrEmpty(entry.GopherAddress) || entry.GopherPort == 0) return;
                StartListener(new IPEndPoint(IPAddress.Parse(entry.GopherAddress), entry.GopherPort), entry.GopherTranscript, entry.GopherTraceAtGetTiming);
            };

            void WriteConfig()
            {
                var folder = probeOutput ?? gopherOutput;
                BundledKit.WriteDiagnosticConfig(folder, gopher.Endpoint, CurrentSuite());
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
            async Task<GopherJournals.GopherJournal> LaunchDiagnostic(BundledKit kit, BundledKit selectedCard,
                GopherSuite suite, Emulator emulator, string root)
            {
                string programName = ProgramName(kit, suite);
                bool probe = suite == GopherSuite.Probe;
                bool journalSuite = GopherJournals.IsJournalSuite(suite);
                string folder = RouteFolder(root, kit, selectedCard);
                var files = kit.ReadExportFiles();
                if (kit == texElec && gopherKit != null && !probe)
                {
                    foreach (string name in kit.Companions.Concat(new[] { programName }))
                        files[name] = File.ReadAllBytes(Path.Combine(gopherKit, name));
                }
                if (kit.PortableSockets) files.Add("CARD.CFG", BundledKit.CardConfig(selectedCard == calypso));
                BundledKit.CopyTo(folder, files);
                probeOutput = folder;
                paths.Text = folder;
                BundledKit.WriteDiagnosticConfig(folder, gopher.Endpoint, suite);
                string path = Path.Combine(folder, programName);
                var settings = new Profile { AutoRun = true, EnableSerialCard = BothEnabled() || selectedCard == texElec,
                    EnableCalypsoCard = BothEnabled() || selectedCard == calypso, Extra = "", Cpu = "-c02", Mhz = "8", Scale = "2", FsRoot = folder };
                var request = Launch.Prepare(emulator, settings, path, true);
                string cardDescription = selectedCard.NetworkCard + (BothEnabled() ? " · Both cards installed" : " only");
                string method = kit.PortableSockets ? "Portable sockets" : "Native driver";
                Log("Launching " + programName + " · " + cardDescription + " · " + method + " · " + emulator.Name + " · " + folder);
                var entry = new RunHistoryEntry { Name = Path.GetFileNameWithoutExtension(path), Path = path,
                    Mode = "Servers", NetworkCard = selectedCard.NetworkCard, NetworkAccess = method,
                    GopherAddress = gopher.Endpoint.Address.ToString(), GopherPort = gopher.Endpoint.Port,
                    GopherTranscript = gopherTranscript, GopherTraceAtGetTiming = gopher.TraceAtGetTiming };
                var ended = new TaskCompletionSource<bool>();
                launching = true;
                try
                {
                    await StartPreparedProgram(request, message => status.Text = message,
                        cleanup: journalSuite ? (Action)(() => ended.TrySetResult(true)) : null,
                        entry: entry.WithSettings(emulator, settings));
                }
                finally { launching = false; RefreshPreview(); }
                if (journalSuite)
                {
                    string journalPath = Path.Combine(folder, GopherJournals.JournalName(suite, kit.PortableSockets, selectedCard == calypso));
                    if (suite == GopherSuite.Timing)
                        status.Text = "Press Enter at both endpoint prompts in the emulator.";
                    GopherJournals.GopherJournal journal = null;
                    for (int seconds = 0; seconds < 180 && !IsDisposed; seconds++)
                    {
                        try { journal = GopherJournals.Read(journalPath, suite, kit == texElec); }
                        catch (IOException) { } // The journal is appended by the guest.
                        if (journal?.Finished == true || journal?.Stopped == true || ended.Task.IsCompleted) break;
                        await Task.Delay(1000);
                    }
                    if (IsDisposed) return null;
                    string summary = cardDescription + " · " + method + " · " + (journal?.Summary() ?? "No journal") +
                        (journal?.Transport == null ? "" : " · Guest " + journal.Transport) +
                        (journal?.Finished == true ? "" : " · Incomplete. Resume from History.");
                    results.Text += (results.Text.Length == 0 ? "" : Environment.NewLine) + summary;
                    Log(summary + " · " + journalPath);
                    return journal;
                }
                if (!probe) return null;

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
                                string result = cardDescription + " · Guest " + summary;
                                results.Text += (results.Text.Length == 0 ? "" : Environment.NewLine) + result;
                                Log(result);
                                return null;
                            }
                        }
                    }
                    catch (IOException) { } // The guest may still be closing the file.
                    await Task.Delay(1000);
                }
                if (IsDisposed) return null;
                string missing = cardDescription + " · No guest result. Check the emulator and " + folder;
                results.Text += (results.Text.Length == 0 ? "" : Environment.NewLine) + missing;
                Log(missing);
                return null;
            }

            Task RunDiagnostics() => Execute(async () =>
            {
                if (launching || checking) return;
                var kit = CurrentKit();
                var emulator = (Emulator)emulatorPicker.SelectedItem;
                if (emulator == null) throw new InvalidOperationException("Choose a compatible emulator.");
                var suite = CurrentSuite();
                var target = CurrentTarget();
                var firstCard = CurrentCard();
                string root = plannedRoot;
                checking = true;
                probeOutput = null;
                results.Text = "";
                RefreshServerControls();
                try
                {
                    StartListener();
                    if (target.Compare)
                    {
                        var secondCard = target.CompareDrivers ? firstCard : firstCard == texElec ? calypso : texElec;
                        var secondKit = target.CompareDrivers ? kit.PortableSockets ? firstCard : sockets :
                            kit.PortableSockets ? kit : secondCard;
                        var secondEmulator = Eligible(secondCard).FirstOrDefault(item => item.Id == emulator.Id) ??
                            Eligible(secondCard).FirstOrDefault();
                        if (secondEmulator == null)
                            throw new InvalidOperationException("Register an emulator for " + secondCard.NetworkCard + ".");
                        var first = await LaunchDiagnostic(kit, firstCard, suite, emulator, root);
                        if (IsDisposed) return;
                        var second = await LaunchDiagnostic(secondKit, secondCard, suite, secondEmulator, root);
                        if (IsDisposed) return;
                        if (first != null && second != null)
                        {
                            string comparison = first.FirstDifference(second);
                            results.Text += Environment.NewLine + comparison;
                            Log(comparison);
                        }
                        probeOutput = root;
                    }
                    else await LaunchDiagnostic(kit, firstCard, suite, emulator, root);
                }
                finally
                {
                    checking = false;
                    runName = "Run " + Guid.NewGuid().ToString("N").Substring(0, 8);
                }
            }, "Launching the diagnostic");

            runDiagnostic.Click += async (sender, args) => await RunDiagnostics();
            upgrade.Click += (sender, args) =>
            {
                ShowInstall();
                RefreshServerControls();
            };

            void PopulateTargets()
            {
                var previous = CurrentTarget();
                var kit = CurrentKit();
                targetPicker.Items.Clear();
                targetPicker.Items.AddRange(new object[] { texElecOnly, calypsoOnly });
                if (CurrentSuite() != GopherSuite.Browser)
                    targetPicker.Items.AddRange(new object[] { compareCards, compareDrivers });
                if (kit.PortableSockets)
                {
                    targetPicker.Items.AddRange(new object[] { useTexElecWithBoth, useCalypsoWithBoth });
                    if (CurrentSuite() != GopherSuite.Browser) targetPicker.Items.Add(compareWithBoth);
                }
                targetPicker.SelectedItem = previous != null && targetPicker.Items.Contains(previous)
                    ? previous : preferCalypso ? calypsoOnly : texElecOnly;
            }

            void UpdatePickers(bool populatePrograms)
            {
                updatingPickers = true;
                try
                {
                    var kit = CurrentKit();
                    if (populatePrograms)
                    {
                        var previousProgram = (string)program.SelectedItem;
                        bool wasProbe = cards.Any(item => item.FixtureProbe == previousProgram) || sockets.FixtureProbe == previousProgram;
                        program.Items.Clear();
                        program.Items.AddRange(kit.Programs.Cast<object>().ToArray());
                        if (wasProbe) program.SelectedItem = kit.FixtureProbe;
                        else if (previousProgram != null && program.Items.Contains(previousProgram))
                            program.SelectedItem = previousProgram;
                        else program.SelectedIndex = 0;
                    }
                    PopulateTargets();
                }
                finally { updatingPickers = false; }

                probeOutput = null;
                runName = "Run " + Guid.NewGuid().ToString("N").Substring(0, 8);
                comparisonMode.Text = CurrentSuite() == GopherSuite.Timing
                    ? "Timing matrix: accept the fixture host and port in each emulator."
                    : GopherJournals.IsJournalSuite(CurrentSuite()) && CurrentKit() == texElec
                        ? "Native TexElec includes modem results and raw UART measurements." : "";
                RefreshServerControls();
            }

            targetPicker.SelectedIndexChanged += (sender, args) =>
            {
                if (updatingPickers || CurrentTarget() == null) return;
                var target = CurrentTarget();
                bool cardChanged = !target.Compare && preferCalypso != target.Calypso;
                if (cardChanged)
                {
                    preferCalypso = target.Calypso;
                    store.Save(data => data.GopherNetworkCard = CurrentCard().NetworkCard);
                }
                UpdatePickers(cardChanged && !CurrentKit().PortableSockets);
            };
            access.SelectedIndexChanged += (sender, args) => UpdatePickers(true);
            program.SelectedIndexChanged += (sender, args) =>
            {
                if (!updatingPickers && program.SelectedItem != null) UpdatePickers(false);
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
            AddRow(body, Pair("Access method", access));
            AddRow(body, Pair("Program", program));
            AddRow(body, Pair("Run target", targetPicker));
            AddRow(body, Pair("Emulator", emulatorPicker, upgrade));
            AddRow(body, runDiagnostic);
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
            UpdatePickers(true);
        }

        private sealed class GopherRunTarget
        {
            public string Label { get; }
            public bool Calypso { get; }
            public bool BothInstalled { get; }
            public bool Compare { get; }
            public bool CompareDrivers { get; }

            public GopherRunTarget(string label, bool calypso = false, bool bothInstalled = false, bool compare = false, bool compareDrivers = false)
            {
                Label = label;
                Calypso = calypso;
                BothInstalled = bothInstalled;
                Compare = compare;
                CompareDrivers = compareDrivers;
            }

            public override string ToString() => Label;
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
            if (!files.ContainsKey("fixture.json"))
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
