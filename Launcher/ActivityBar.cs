using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;

namespace CommanderX16
{
    internal sealed class ActivityBar : StatusStrip
    {
        private readonly ToolStripStatusLabel message = new ToolStripStatusLabel("Ready") { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly ToolStripProgressBar indicator = new ToolStripProgressBar { Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30, Visible = false };
        private readonly Timer delay = new Timer { Interval = 180 };
        private bool busy;
        internal ActivityBar()
        {
            Dock = DockStyle.Fill;
            SizingGrip = false;
            AccessibleName = "Application activity";
            Items.Add(message);
            Items.Add(indicator);
            delay.Tick += (s,e) => { delay.Stop(); if (busy) indicator.Visible = true; };
            Disposed += (s,e) => delay.Dispose();
        }
        internal string ActivityText => message.Text;
        internal bool IsBusy => busy;
        internal void Set(string text)
        {
            bool next = !string.IsNullOrWhiteSpace(text);
            message.Text = next ? text : "Ready";
            if (next && !busy) delay.Start();
            if (!next) { delay.Stop(); indicator.Visible = false; }
            busy = next;
        }
    }

    internal sealed partial class MainForm
    {
        private readonly ActivityBar globalActivity = new ActivityBar();
        private bool firmwareBooting, screenLoading, verifyingOverlay;
        private string screenActivity;
        private void HookActivity()
        {
            launchStatus.TextChanged += (s,e) => RefreshGlobalActivity();
            catalogStatus.TextChanged += (s,e) => RefreshGlobalActivity();
            kitStatus.TextChanged += (s,e) => RefreshGlobalActivity();
            historyStatus.TextChanged += (s,e) => RefreshGlobalActivity();
            pages.SelectedIndexChanged += (s,e) => RefreshGlobalActivity();
        }
        private void RefreshGlobalActivity()
        {
            if (IsDisposed) return;
            string text = screenLoading ? screenActivity : verifyingOverlay ? "Verifying emulator overlay…" :
                firmwareBooting ? "Booting Meatloaf firmware…" : catalogBusy ? "X16 Files — " + catalogStatus.Text :
                loadingKit ? "SD Card Kit — " + kitStatus.Text :
                launching ? (pages.SelectedTab?.Text == "History" ? "History — " + historyStatus.Text :
                    string.IsNullOrWhiteSpace(launchStatus.Text) ? "Preparing emulator…" : launchStatus.Text) : null;
            globalActivity.Set(text);
        }
        private void SetFirmwareBooting(bool value) { firmwareBooting = value; RefreshGlobalActivity(); }
        private async Task WithScreenLoading(string message, Action open)
        {
            if (screenLoading) return;
            screenLoading = true;
            UseWaitCursor = true;
            screenActivity = message;
            RefreshGlobalActivity();
            try { await Task.Delay(40); if (!IsDisposed) Attempt(open); }
            finally { EndScreenLoading(); }
        }
        private void EndScreenLoading() { screenLoading = false; UseWaitCursor = false; RefreshGlobalActivity(); }
        private async Task VerifySelectedOverlay()
        {
            if (verifyingOverlay || SelectedEmulator == null) return;
            string id = SelectedEmulator.Id, path = SelectedEmulator.Exe;
            verifyingOverlay = true;
            RefreshGlobalActivity();
            try
            {
                string version = await Task.Run(() => SerialNetworkOverlay.Detect(path));
                var build = store.Data.FindEmulator(id);
                if (build != null && Same(build.Exe,path))
                {
                    store.Save(data => data.FindEmulator(id).SerialOverlayVersion = version);
                    BindEmulators(SelectedEmulator?.Id, SelectedProfile?.Id);
                    RefreshPrograms();
                }
            }
            catch (Exception error) { ShowError(error); }
            finally { verifyingOverlay = false; RefreshGlobalActivity(); }
        }
        private void CopyOverlayDiagnostics()
        {
            Attempt(() =>
            {
                var emulator = SelectedEmulator;
                Clipboard.SetText("X16 For All Time " + typeof(MainForm).Assembly.GetName().Version.ToString(3) + Environment.NewLine +
                    SerialNetworkOverlay.Describe(emulator) + Environment.NewLine + "Executable: " + (emulator?.Exe ?? "(none)") + Environment.NewLine +
                    "Emulator release: " + (emulator?.Release ?? "(unregistered release)") + Environment.NewLine +
                    "Profile: " + (SelectedProfile?.Name ?? "(none)"));
                status.Text = "Emulator diagnostics copied";
            });
        }
    }
}
