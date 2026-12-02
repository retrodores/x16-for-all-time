using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace CommanderX16
{
    internal sealed partial class MainForm
    {
        private string RunFoldersRoot => store.Data.RunFoldersRoot ??
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Program.Title, "Runs");

        private void ChooseRunFolders()
        {
            using (var dialog = new FolderBrowserDialog
            {
                Description = "Choose a folder for downloaded and extracted runs. Run folders are kept after the emulator closes.",
                SelectedPath = RunFoldersRoot,
                ShowNewFolderButton = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                var root = Directory.CreateDirectory(dialog.SelectedPath).FullName;
                store.Save(settings => settings.RunFoldersRoot = root);
                UpdateKitSelection();
            }
        }

        private void OpenRunFolders()
        {
            Directory.CreateDirectory(RunFoldersRoot);
            OpenRunDirectory(RunFoldersRoot);
        }

        private static void OpenRunDirectory(string path)
        {
            if (!Directory.Exists(path))
                throw new DirectoryNotFoundException("This folder is no longer available." + Environment.NewLine + path);

            Process.Start(new ProcessStartInfo(Path.GetFullPath(path)) { UseShellExecute = true });
        }

        internal static string NewRunDirectory(string parent, string programName)
        {
            var invalid = Path.GetInvalidFileNameChars();
            var name = new string((programName ?? "").Select(c => invalid.Contains(c) ? '_' : c).Take(45).ToArray())
                .Trim(' ', '.');
            // Prefix the name so even a Windows device name from an archive is a valid folder.
            var folder = $"Run {name} {DateTime.Now:yyyy-MM-dd_HHmmss}-{Guid.NewGuid():N}";
            return Path.Combine(parent, folder);
        }
    }
}
