using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;

namespace CommanderX16;

public partial class RunOnceWindow : Window
{
    private readonly Settings settings;
    private readonly List<Emulator> emulators;
    private Profile options;
    private bool filling;
    private string lastFolder;

    public RunOnceWindow() : this(null) { }

    internal RunOnceWindow(string settingsPath)
    {
        InitializeComponent();
        Cpu.ItemsSource = new[] { "Default", "65C02", "65C816" };
        Scale.ItemsSource = new[] { "Default", "1×", "2×", "3×", "4×" };

        try
        {
            settingsPath ??= Path.Combine(SettingsStore.Home, "settings.json");
            settings = File.Exists(settingsPath) ? Json.Read<Settings>(File.ReadAllBytes(settingsPath)) : new Settings();
            if (settings?.Format != 1 || settings.Emulators == null || settings.Profiles == null)
                throw new InvalidDataException("Unsupported launcher settings.");
        }
        catch (Exception error)
        {
            settings = new Settings();
            Status.Text = "Could not read existing registrations. " + error.Message;
        }

        emulators = settings.Emulators.Where(emulator => File.Exists(emulator.Exe)).ToList();
        foreach (var emulator in emulators)
            emulator.SerialOverlayVersion = OperatingSystem.IsWindows() ? SerialNetworkOverlay.Detect(emulator.Exe) : null;
        lastFolder = settings.RunOnceLocalFolder;
        var preferred = emulators.FirstOrDefault(emulator => emulator.Id == settings.RunOnceEmulatorId)
            ?? emulators.FirstOrDefault(emulator => emulator.Id == settings.StartEmulatorId)
            ?? emulators.FirstOrDefault();
        RefreshEmulators(preferred);

        foreach (var field in new[] { ProgramFile, Clock, Ram, Rom, SdCard, FsRoot, Gif, Extra })
            field.TextChanged += (_, _) => RefreshCommand();
        Cpu.SelectionChanged += (_, _) => RefreshCommand();
        Scale.SelectionChanged += (_, _) => RefreshCommand();
        Fullscreen.IsCheckedChanged += (_, _) => RefreshCommand();
        SerialCard.IsCheckedChanged += (_, _) => RefreshCommand();
        RefreshCommand();
    }

    private Emulator SelectedEmulator => Emulators.SelectedItem as Emulator;

    private void RefreshEmulators(Emulator selected)
    {
        Emulators.ItemsSource = emulators.ToArray();
        Emulators.SelectedItem = selected;
        if (selected == null)
        {
            Profiles.ItemsSource = Array.Empty<ProfileChoice>();
            Profiles.IsEnabled = false;
            SerialCard.IsEnabled = false;
        }
    }

    private void SelectEmulator(object sender, SelectionChangedEventArgs e)
    {
        var emulator = SelectedEmulator;
        if (filling || emulator == null) return;

        var defaults = settings.DefaultProfile(emulator);
        var choices = new List<ProfileChoice> { new("Default", defaults) };
        if (emulator.Id == settings.RunOnceEmulatorId && settings.RunOnceOptions != null)
            choices.Add(new("Last Run once settings", settings.RunOnceOptions));
        if (emulator.Id == settings.StartEmulatorId && settings.StartOptions != null)
            choices.Add(new("Favorites defaults", settings.StartOptions));
        choices.AddRange(settings.Profiles.Where(profile => profile.EmulatorId == emulator.Id && profile != defaults)
            .OrderBy(profile => Array.IndexOf(HardwareOptions.Cpu, profile.Cpu))
            .ThenByDescending(profile => int.TryParse(profile.Mhz, out var mhz) ? mhz : 0)
            .ThenByDescending(profile => int.TryParse(profile.Ram, out var ram) ? ram : 0)
            .Select(profile => new ProfileChoice(profile.Name, profile)));
        Profiles.ItemsSource = choices;
        Profiles.IsEnabled = true;
        Profiles.SelectedIndex = choices.Count > 1 &&
            (choices[1].Options == settings.RunOnceOptions || choices[1].Options == settings.StartOptions) ? 1 : 0;
    }

    private void SelectProfile(object sender, SelectionChangedEventArgs e)
    {
        var emulator = SelectedEmulator;
        if (emulator == null || Profiles.SelectedItem is not ProfileChoice choice) return;
        filling = true;
        try
        {
            options = Profile.CopyOptions(choice.Options, emulator, clearInactive: true);
            Cpu.SelectedIndex = Array.IndexOf(HardwareOptions.Cpu, options.Cpu) + 1;
            Scale.SelectedIndex = Array.IndexOf(HardwareOptions.Scale, options.Scale) + 1;
            Clock.Text = options.Mhz;
            Ram.Text = options.Ram;
            Fullscreen.IsChecked = options.Fullscreen;
            SerialCard.IsEnabled = emulator.SupportsSerialCard;
            SerialCard.IsChecked = emulator.SupportsSerialCard && options.EnableSerialCard != false;
            Rom.Text = options.Rom ?? emulator.DefaultRom;
            SdCard.Text = options.SdCard;
            FsRoot.Text = options.FsRoot;
            Gif.Text = options.Gif;
            Extra.Text = options.Extra ?? emulator.Extra;
        }
        finally { filling = false; }
        RefreshCommand();
    }

    private static string Value(TextBox box) => string.IsNullOrWhiteSpace(box.Text) ? null : box.Text.Trim();

    private Request Prepare(bool validate)
    {
        var emulator = SelectedEmulator;
        var profile = Profile.CopyOptions(options, emulator);
        profile.AutoRun = true;
        profile.Cpu = Cpu.SelectedIndex > 0 ? HardwareOptions.Cpu[Cpu.SelectedIndex - 1] : null;
        profile.Mhz = Value(Clock);
        profile.Ram = Value(Ram);
        profile.Scale = Scale.SelectedIndex > 0 ? HardwareOptions.Scale[Scale.SelectedIndex - 1] : null;
        profile.Fullscreen = Fullscreen.IsChecked == true;
        profile.EnableSerialCard = SerialCard.IsChecked == true;
        profile.Rom = Value(Rom) ?? "";
        profile.SdCard = Value(SdCard);
        profile.FsRoot = Value(FsRoot);
        profile.Gif = Value(Gif);
        profile.Extra = Extra.Text ?? "";
        return Launch.Prepare(emulator, profile, Value(ProgramFile), validate);
    }

    private void RefreshCommand()
    {
        if (filling) return;
        RunButton.IsEnabled = SelectedEmulator != null && !string.IsNullOrWhiteSpace(ProgramFile.Text);
        CommandPreview.Text = "";
        WorkingFolder.Text = "";
        if (!RunButton.IsEnabled) return;
        try
        {
            var request = Prepare(false);
            WorkingFolder.Text = request.WorkingDirectory;
            CommandPreview.Text = Launch.Quote(request.Exe) + " " + request.Arguments;
        }
        catch (Exception error) { CommandPreview.Text = error.Message; }
    }

    private async void BrowseProgram(object sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Choose a Commander X16 program",
                FileTypeFilter = new[] { new FilePickerFileType("X16 programs") { Patterns = new[] { "*.prg", "*.PRG", "*.bas", "*.BAS" } } },
                SuggestedStartLocation = Directory.Exists(lastFolder)
                    ? await StorageProvider.TryGetFolderFromPathAsync(lastFolder) : null
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is not string path) return;
            ProgramFile.Text = path;
            lastFolder = Path.GetDirectoryName(path);
            Status.Text = "";
        }
        catch (Exception error) { Status.Text = error.Message; }
    }

    private async void RegisterEmulator(object sender, RoutedEventArgs e)
    {
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "Select the x16emu executable",
                FileTypeFilter = OperatingSystem.IsWindows()
                    ? new[] { new FilePickerFileType("Executables") { Patterns = new[] { "*.exe" } } }
                    : new[] { FilePickerFileTypes.All }
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is not string path) return;
            var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
            var emulator = emulators.FirstOrDefault(existing => string.Equals(existing.Exe, path, comparison));
            if (emulator == null)
            {
                var rom = Path.Combine(Path.GetDirectoryName(path)!, "rom.bin");
                emulator = new Emulator
                {
                    Name = Path.GetFileName(Path.GetDirectoryName(path)) + " / " + Path.GetFileName(path),
                    Exe = path,
                    DefaultRom = File.Exists(rom) ? rom : null,
                    SerialOverlayVersion = OperatingSystem.IsWindows() ? SerialNetworkOverlay.Detect(path) : null,
                    UpstreamOptions = true
                };
                emulators.Add(emulator);
            }
            RefreshEmulators(emulator);
            Status.Text = "Emulator selected for this preview session.";
        }
        catch (Exception error) { Status.Text = error.Message; }
    }

    private async void Run(object sender, RoutedEventArgs e)
    {
        try { await RunSelected(); }
        catch (Exception error) { Status.Text = error.Message; }
    }

    private async Task RunSelected()
    {
        var request = Prepare(true);
        RunButton.IsEnabled = false;
        try
        {
            Status.Text = "Starting emulator…";
            await EmulatorProcess.Start(request, new Progress<string>(message => Status.Text = message));
            Status.Text = "Emulator launched.";
        }
        finally { RefreshCommand(); }
    }

    private void OpenFolder(object sender, RoutedEventArgs e)
    {
        try
        {
            var path = Path.GetDirectoryName(Path.GetFullPath(Value(ProgramFile) ?? ""));
            if (!Directory.Exists(path)) throw new IOException("Choose a program in an existing folder.");
            if (OperatingSystem.IsWindows())
                Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
            else
                Process.Start(new ProcessStartInfo(OperatingSystem.IsMacOS() ? "open" : "xdg-open")
                    { ArgumentList = { path } })?.Dispose();
        }
        catch (Exception error) { Status.Text = error.Message; }
    }

    internal async Task<int> SmokeTest(string program, string result)
    {
        try
        {
            ProgramFile.Text = program;
            Cpu.SelectedIndex = 1;
            Clock.Text = "8";
            Ram.Text = "2048";
            var request = Prepare(true);
            if (!request.Arguments.Contains("-c02 -mhz 8 -ram 2048", StringComparison.Ordinal))
                throw new InvalidOperationException("Selected hardware settings are missing from the launch.");
            if (File.Exists(result)) throw new IOException("Smoke test output already exists.");
            await RunSelected();
            for (int attempt = 0; attempt < 100; attempt++)
            {
                if (File.Exists(result) && File.ReadAllText(result).Contains("PREVIEW-OK", StringComparison.Ordinal))
                    return 0;
                await Task.Delay(200);
            }
            throw new IOException("The guest did not write the expected output. " + Status.Text);
        }
        catch (Exception error)
        {
            File.WriteAllText(result + ".error", error.ToString());
            return 1;
        }
    }

    private sealed record ProfileChoice(string Label, Profile Options)
    {
        public override string ToString() => Label;
    }
}
