using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace CommanderX16
{
    internal static class Program
    {
        internal const string Title = "X16 For All Time";

        private static SettingsStore LoadSettings()
        {
            SettingsStore store = null;
            Exception failure = null;
            bool complete = false;
            using (var loading = new Form
            {
                Text = Title, StartPosition = FormStartPosition.CenterScreen,
                ClientSize = new Size(410, 110), FormBorderStyle = FormBorderStyle.FixedDialog,
                MaximizeBox = false, MinimizeBox = false, ControlBox = false
            })
            {
                var label = new Label { Text = "Loading settings and verifying registered emulators…",
                    Dock = DockStyle.Top, Height = 54, TextAlign = ContentAlignment.MiddleCenter };
                var activity = new ProgressBar { Dock = DockStyle.Top, Height = 14,
                    Style = ProgressBarStyle.Marquee, MarqueeAnimationSpeed = 30 };
                loading.Padding = new Padding(16);
                loading.Controls.Add(activity);
                loading.Controls.Add(label);
                loading.FormClosing += (s,e) => { if (!complete) e.Cancel = true; };
                loading.Shown += async (s,e) =>
                {
                    try { store = await Task.Run(() => new SettingsStore(SettingsStore.Home)); }
                    catch (Exception error) { failure = error; }
                    finally { complete = true; loading.Close(); }
                };
                Application.Run(loading);
            }
            if (failure != null) throw failure;
            return store;
        }

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                using (var store = LoadSettings())
                using (var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                using (var window = new MainForm(store))
                {
                    window.Icon = icon;
                    Application.Run(window);
                }
            }
            catch (Exception error)
            {
                LauncherDialogs.Message(null, error.Message, Title);
            }
        }
    }
}
