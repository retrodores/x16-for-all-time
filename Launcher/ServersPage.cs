using System;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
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
            var address = Entry();
            address.Text = IPAddress.Loopback.ToString();
            var lan = new CheckBox { Text = "Allow physical X16 on LAN", AutoSize = true };
            var port = new NumericUpDown { Maximum = 65535 };
            var endpoint = new Label { Text = "Stopped", AutoSize = true };
            endpoint.AccessibleName = "Gopher endpoint";
            var status = new Label { AutoSize = true, Name = "GopherStatus" };
            var paths = new TextBox { ReadOnly = true, Dock = DockStyle.Fill };
            var program = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            program.Items.AddRange(new object[] { "GTIMING.PRG", "GDIAG.PRG", "GCOMPARE.PRG", "GOPHER.PRG" });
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
                address.Enabled = !listening && lan.Checked;
                port.Enabled = start.Enabled = lan.Enabled = existing.Enabled = !listening;
                bundled.Enabled = !listening && gopherKit != null;
                stop.Enabled = copyEndpoint.Enabled = config.Enabled = listening;
                output.Enabled = gopherOutput != null && Directory.Exists(gopherOutput);
                runDiagnostic.Enabled = !launching;
                runDiagnostic.Text = listening ? "Run" : "Start and run";
                endpoint.Text = listening ? gopher.Endpoint + "   ·   Fixture v" + gopher.Version : "Stopped";
                paths.Text = gopherOutput ?? gopherKit ?? BundledGopher;
                retry.Enabled = lastAction != null;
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

            void StartListener()
            {
                if (gopher != null) return;
                var bind = IPAddress.Loopback;
                if (lan.Checked && (!IPAddress.TryParse(address.Text.Trim(), out bind) ||
                    bind.AddressFamily != AddressFamily.InterNetwork || bind.Equals(IPAddress.Any)))
                    throw new InvalidOperationException("Enter the PC's LAN IPv4 address.");
                gopherOutput = PrepareGopherOutput();
                string fixture = Path.Combine(gopherOutput, "fixture.json");
                if (!File.Exists(fixture)) fixture = Path.Combine(BundledGopher, "fixture.json");
                gopherTranscript = Path.Combine(gopherOutput,
                    "Gopher-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N") + ".log");
                using (File.Open(gopherTranscript, FileMode.CreateNew, FileAccess.Write)) { }
                gopher = new GopherFixtureServer(fixture, bind, (int)port.Value, ReportFromListener);
                RefreshServerControls();
                Log("Listening on " + gopher.Endpoint + ". Transcript " + gopherTranscript);
            }

            void WriteConfig()
            {
                var path = Path.Combine(gopherOutput, "FIXTURE.CFG");
                var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, "@" + gopher.Endpoint + "\r\n", Encoding.ASCII);
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                }
                finally { File.Delete(temporary); }
                status.Text = "Wrote " + path;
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
            lan.CheckedChanged += (sender, args) => RefreshServerControls();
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
            AddRow(body, Pair("LAN IPv4", address));
            AddRow(body, Flow(endpoint, copyEndpoint));
            AddRow(body, Pair("Diagnostic", program, runDiagnostic));
            AddRow(body, Pair("Kit / output folder", paths));
            AddRow(body, Flow(output, existing, bundled, config));
            AddRow(body, Flow(Button("Bundled programs…", () => Attempt(() => BundledKitsForm.Show(this))),
                Button("Copy all", () => Attempt(() => { if (transcript.TextLength > 0) Clipboard.SetText(transcript.Text); })), autoScroll));
            AddRow(body, transcript, SizeType.Percent, 100);
            AddRow(body, Flow(status, retry));
            RefreshServerControls();
        }

        private void StopGopherListener()
        {
            gopher?.Dispose();
            gopher = null;
        }

        private string PrepareGopherOutput()
        {
            if (gopherKit != null) return gopherKit;
            var kit = new BundledKit(BundledGopher);
            var files = kit.ReadExportFiles();
            files.Add("fixture.json", File.ReadAllBytes(Path.Combine(BundledGopher, "fixture.json")));
            var path = Path.Combine(RunFoldersRoot, "Gopher diagnostics");
            if (BundledKit.Conflicts(path, files).Length != 0)
                path = NewRunDirectory(RunFoldersRoot, "Gopher diagnostics");
            if (gopherOutput != null && BundledKit.Conflicts(gopherOutput, files).Length == 0)
                path = gopherOutput;
            BundledKit.CopyTo(path, files);
            return path;
        }
    }
}
