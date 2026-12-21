# X16 For All Time

A Windows launcher for running a library of Commander X16 programs with your choice of X16Emu build.

[Download the Windows installer](https://github.com/retrodores/x16-for-all-time/releases/latest)

## Favorites

Drag a program above or below another program to reorder Favorites. The right-click menu also offers **Move up**, **Move down**, **Send to top**, and **Send to bottom**. X16 For All Time saves the order across restarts. Favorites names are unique. Add a version or another detail when renaming or adding a program with a name already in use.

Choose **Browse X16 Files** to find a program or **Add a local program** to use one you have. On first run, the launcher opens **Emulators** and prompts you to install X16Emu or register an existing copy. Registering the first emulator unlocks **Favorites**, **X16 Files**, and **SD Card Kit**.

**Run once…** opens a PRG, BAS, or ZIP without adding a Favorites entry. The launch dialog remembers the emulator and settings from your last successful Run once launch, including after updates. It uses Favorites defaults when there are no remembered settings or the remembered emulator is unavailable. You can pick another emulator, prefill from a profile, or adjust the settings before running. Loose programs run in their original folder. ZIPs keep their companion files together in the run folder after the emulator exits.

**Emu only…** (next to Run once) starts the emulator without a program. Choose an emulator, prefill from a named profile or adjust System, Network, IEC and Advanced settings, and select the working folder. The default is a persistent `Emulator sessions` directory under Run folders; choose a separate existing folder if desired. Emu only remembers its last successful settings and folder independently of Run once and Favorites. History can replay the recorded emulator session without a local PRG.

Fresh launch configurations enable native Meatloaf on device 10 when a verified overlay supports it. Existing saved On/Off choices are preserved, including old profiles with an unchecked device. Enable Meatloaf explicitly in those profiles if desired. The IEC tab has a full-width initial URL, live device allocation and a Find free ID action. Disabled controls stay visible and retain their values. Advanced contains legacy serial, HostFS device overrides, custom clock/RAM, serial port B, D64 writeback and IEC tracing. Conflicting device IDs or raw managed IEC arguments block launch until resolved.

To start a Meatloaf application automatically, enable the native Meatloaf device on the IEC tab, enter its exact initial HTTP(S) URL (or choose a PETSGI preset), then set **On startup** to **Load and run** for a PRG/application or **List directory** for a virtual disk. **Mount only** is the default and boots BASIC without any launcher startup script. The preview shows the LOAD command for the selected unit and **Copy BASIC** copies it (or the selected automatic startup script). Use LIST for a directory or RUN for a program. For example, enter `http://89.40.31.51/cgi-bin/x16/meatloaf/conference.cgi/HELLO.PRG` and choose Load and run. The launcher generates the equivalent of `LOAD"$",10` followed by `RUN`, with the URL mounted unchanged and the actual selected device ID. Generated bootstraps are retained in the run folders for History replay, separately from your working folder. Automatic startup is explicitly opt-in for Emu only; it never changes program launches.

Double-click an entry or select **Run** to launch it. The entry's saved configuration takes priority. **Favorites defaults** supplies an emulator and settings for entries without a configuration. The preview identifies the settings in use and **Copy PowerShell** copies the same command. The working directory is always the PRG's containing folder.

Use **Edit program** below the Favorites list or right-click and choose **Edit** to change the selected program’s name, path, and launch settings. **Duplicate entry** copies the entry so you can save another setup for the same PRG. **Remove from Favorites** removes the listing and keeps its files. **Undo removal** restores the last removed selection and its launch settings during the current launcher session. **Delete files** removes the selected entries and deletes their PRG or BAS files after confirmation. Press **Delete** with the Favorites list focused to open the same confirmation. Use Shift to select a range or Ctrl to select individual rows. Select every entry that shares a file before deleting it.

Selecting an emulator fills the form from that build's default profile or emulator defaults. Select a different profile to prefill its values. Save a copy of the resulting configuration or choose **Use Favorites defaults** to let the entry follow the Favorites list's defaults. If there is no working program assignment, the launcher checks **Favorites defaults**. If those are unavailable or unset, it uses the default profile of the earliest registered emulator whose executable still exists.

Use **Add a local program** or **Edit program** to set the name, path, and launch settings in one dialog. Browse for a PRG, a plain-text BASIC program, or a ZIP. The launcher keeps ZIP contents together and asks which PRG or BAS to use when there are several. **Duplicate entry** copies those fields into a new entry. Companion files and folders stay on disk when you delete a program. A relative GIF output path is resolved against the program’s folder. For a ZIP opened with **Run once…**, the GIF picker opens beside the ZIP and relative GIF paths are resolved there. Recording to an existing GIF replaces it, including when you use **Run once…**. On Favorites, **Save GIF** overrides the recording filename for launches while checked. Use **Browse** to choose the destination. The picker opens on the Desktop when the field is blank. Each Favorites entry remembers its own destination. Leaving the field blank uses a filename based on the entry ID in the program’s folder. The PRG’s saved settings stay intact.

## Finding run files and logs

Right-click a Favorite and choose **Open program folder**. In History, right-click a launch and choose **Open run folder**, **Copy launch command**, or **Run again**. **Open host filesystem folder** appears when the emulator used a different host filesystem root. If the launch used an SD image, History shows the image path. Files written to the emulated card live inside that image.

Use **Run folders → Choose location…** to set where downloaded and extracted runs are kept. The default is **Documents → X16 For All Time → Runs**. The launcher keeps the full contents of each ZIP and gives each local ZIP or X16 Files one-off launch its own folder. An SD Card Kit revision has one shared tree. Run once shows the working folder before launch, and completed runs keep their files after exit. Loose PRG and BAS files run in place. The **Run once…** file picker remembers the last folder you selected a loose program from, including across launcher restarts. To run several programs from one diagnostic ZIP in the same folder, run the ZIP once, then right-click the run in **History** and choose **Run another program from this folder…**. The launcher prefills the recorded emulator settings and adds a History entry for the new run. Use **Open run folder** from either entry to collect the output. History replay uses the existing files when available. If a ZIP program is missing and its package folder still exists, replay restores missing files there and preserves existing files, including logs. If the folder is gone, History remembers the new location after a successful restore. Changing the setting applies to future preparations.

## X16 Files

Expand a category to see its programs. Use **Downloadable only** to show entries with a ZIP or PRG link in the catalog. Use **Clear** to reset the search while keeping that filter active, or **Expand all** and **Collapse all** to change how much of the current tree is open.

Browse the X16 Files catalog, open a project page, or choose **Install to Favorites** to download a ZIP or PRG from the catalog and register its PRG in Favorites. **Reinstall to Favorites** updates the existing entry while preserving its launch settings. The Favorites program menu offers **Open previous folder** and **Revert to previous install**, so you can recover saves from the previous folder. **Program information** shows available source and creator details. Double-click a downloadable program or use **Download and run once** to run it immediately. The launcher keeps ZIP contents together and uses the catalog’s startup PRG when specified. With no startup hint, it uses the only PRG or asks you to choose among several. After choosing the startup program, choose an emulator, profile, or individual settings in the **Run once…** dialog. It recalls the last successful one-off launch when that emulator is available and otherwise starts with the program’s Favorites configuration or the Favorites defaults. A one-off launch leaves Favorites entries and their settings as saved. This also applies to SD Card Kit programs.

## SD Card Kit

Browse the Commander X16 SD Card Starter Kit as a folder tree. Search by program or folder path and use **Clear** to reset the search. **Expand all** and **Collapse all** include nested folders. Use **Refresh from SD Card Kit** to fetch the current listing. The tree shows PRGs, BAS files, ZIP packages, and the folders that contain them. Both catalog tabs keep their last refreshed listing for offline browsing. Use **Cancel** during a refresh, download, or extraction to return to the selected item. Use **Install to Favorites**, **Reinstall to Favorites**, or **Download and run once**. Double-click a runnable program to run it once. The first import downloads the kit for that revision so that programs can access companion files. Later imports reuse the local copy. ZIPs offer a startup picker when they contain multiple PRG or BAS files.

## Emulators and profiles

Use **Register existing** for an unpacked folder or executable, including renamed builds. **Install or update** installs official Windows releases side by side. **Edit emulator** updates the build name, executable path, and whether standard X16Emu options are supported. ROM and extra arguments are set in the build’s profile.

For automatic setup, select **R49 Win64** and check **Install Serial/Network + Meatloaf / SRQ 0.6.0**. The launcher verifies and applies its bundled native overlay ZIP to a clean R49 install in a separate folder by default. To upgrade an existing managed overlay, select its existing install location and choose **Overwrite existing installation** to retain the emulator registration and saved profiles.

For manual setup, extract the full overlay ZIP over a copy of a clean R49 Win64 install. Retain the stock R49 `rom.bin` and all DLLs supplied in the overlay. Then use **Register existing** or **Edit emulator** to select the overlaid executable. X16 For All Time recognizes 0.6.0 (including the byte-identical tested 0.6.0-preview.3 executable), 0.6.0-preview.2, 0.6.0-preview.1, 0.5.0, 0.4.0, 0.3.1, 0.3.0 and known 0.2.1 and 0.2.0 installs. **Enable serial card** starts checked for a new overlay configuration and can be turned off per profile or program. Overlays 0.3.0 and later also provide **Enable Calypso card**. You can enable either card or both in a launch profile. Stock R49 leaves both controls disabled. [Download the native overlay packaged with this release](https://github.com/retrodores/x16-for-all-time/releases/download/v1.0.21/x16emu-serial-network-windows-x86_64.zip)

To try the bundled Gopher demo, use **Run once…** to open `x16net-gopher.prg` in the overlaid emulator's folder. Keep the supplied `x16net.bin` alongside it, choose the overlaid emulator, and enable the serial card.


Each build starts with a **Default** profile and can have additional named profiles with **New profile**, **Edit**, **Duplicate**, **Delete**, and **Set as default**. Profiles prefill PRG settings and Favorites defaults. Saving either makes an independent copy, including the effective ROM and extra arguments. Each X16Emu install creates 24 presets that cover 65C02 and 65C816, 2, 4, and 8 MHz, and 512, 1024, 1536, and 2048 KiB of banked RAM. Every new preset and the new **Default** profile use 2× display scale. Reinstalling preserves edits to those profiles. Use **Advanced hardware** to enter custom clock and RAM values.

**Open folder** opens the selected emulator’s directory in File Explorer. **Remove emulator** offers **Remove from list** to keep the folder on disk or **Delete emulator files** to permanently delete the folder after confirmation. PRGs referring to the build keep their saved options and use the Favorites fallback when available. The launch settings picker shows each distinct settings combination once, with profiles from removed builds listed after the current emulator’s profiles.

## Linux and macOS ports

The port specification describes the launcher, X16 Files JSON feed, ZIP handling, and X16Emu command line. [SPECIFICATION.md](SPECIFICATION.md)

## Build on Windows

Use a Visual Studio Developer PowerShell with the .NET Framework 4.8 targeting pack and Inno Setup 6. Stage the hash-verified NativeOverlay and FirmwareRuntime packages as documented in the release workflow, then run .\Build.ps1 to compile the application and create `dist\X16ForAllTime-1.0.21-Setup.exe`. Use -ISCC if Inno Setup is installed elsewhere. Windows PowerShell 5.1 handles emulator release discovery and installation.

## Installing and removing emulators

The installer shows progress while checking releases, downloading, verifying, extracting and installing. **Overwrite existing installation** retains the previous emulator folder as a backup after the replacement is installed and registered. If replacement or registration fails, the launcher attempts to restore the original folder. Existing registrations keep their profiles and PRG assignments. PRG entries and their settings can be edited before an emulator is available.

## Contributing

AI agent-led contributions are preferred. Read the project guidance before starting work. [CONTRIBUTORS.md](CONTRIBUTORS.md)

## Diagnostic kits

The Gopher diagnostic kit pairs the PRGs, the x16net library, and fixture v1. Register R49 with the Serial/Network overlay, open **Servers**, choose a diagnostic, and click **Start and run**. The launcher writes the listening endpoint to `FIXTURE.CFG` and stores the transcript beside the guest journals. Use **Open output folder** or right-click the launch in **History** to reach those files. [Gopher diagnostic kit](DiagnosticKits/Gopher/README.md)

To copy the paired PRGs and library onto an SD card, open **Bundled programs…** from **Servers** or **SD Card Kit**. When a LAN listener is running, export from **Servers** to write the listener's endpoint to the copy's `FIXTURE.CFG`. [Diagnostic instructions](DiagnosticKits/Gopher/START-HERE.md)

### IEC and PETSGI

Launch settings are organized into **System**, **Network**, and **IEC** tabs.
Network retains the independent serial and Calypso cards, adds the optional
hexadecimal serial address and port B TCP or host COM/tty control. IEC
supports the compatible ROM-backed Commodore 1541/1541-II and native
Meatloaf. Older overlays still work, with unavailable controls disabled.

Use device 8 for SD/HostFS, 9 for a 1541 and 10 for Meatloaf by default.
The preview rejects duplicate IDs, SD/HostFS conflicts, legacy serial bus
conflicts and PRG autoload without a valid HostFS device. 1541 writeback
requires a new D64 filename and an explicit 2 MHz CPU clock; writes at
stock R49 8 MHz were unreliable. Native Meatloaf read/write tests passed
at both 2 and 8 MHz. The local root is opt-in, the initial HTTP(S) URL
optional and read-only mode prevents local and HTTP POST/PUT writes.

Use the PETSGI presets or download the BASIC bootstraps from
[the Meatloaf connection guide](http://89.40.31.51/x16/meatloaf/).
For a preset, enable Meatloaf and set the initial URL, then LOAD"$",10
and RUN (LIST instead for the conference directory). For direct app
bootstraps, use **Run once** with the BASIC script and device 10.
The overlay does not execute ESP32 firmware images; actual hardware
and alternate firmware remain experimental. User-provided drive ROMs
and D64s are required only for the 1541.

[Full IEC compatibility documentation](https://github.com/oodler577/x16-emulator/blob/serial-network/IEC.md).

### Native Meatloaf short codes and IEC networking

With the 0.6.0 overlay, enable Meatloaf in IEC and enter
a full HTTP(S) URL or a short code such as `ML:X16FILES` in the wide mount field.
The separate Network device (16) option enables TCP, basic Telnet and connected UDP IEC networking.
Enable SRQ to receive data-ready interrupts, or leave it off for polling.

In Emu only, **X16 terminal preset** enables the network device and SRQ and
starts the bundled PTERM-X16.PRG. It leaves the initial directory and other
device settings unchanged. Device 16 must not be occupied by HostFS. The
terminal can also run with SRQ turned off. Older overlays retain these
preferences and gray the unavailable options.

## Actual Meatloaf firmware (experimental)

The separate **Meatloaf firmware** tab starts the original ESP32-S3 firmware in an integrated Windows experimental runtime. The normal Emu only/Favorites workflow uses the native overlay. Actual firmware requires the exact official R49 ROM and at 2 MHz an explicitly approved temporary IEC timing calibration; the original ROM is not modified. A compatible guest driver can negotiate SRQ/DATA fast bytes, while stock BASIC LOAD uses ordinary IEC. The session flash is not persistent; relaunch the runtime on reset. Full 1571-style U0 block burst and near-real-time speed are not claimed, and physical hardware validation is outstanding.

The main launcher and native overlay are full releases; inclusion of this opt-in firmware feature does not make it a stable replacement for native Meatloaf.

Emulator and profile settings show the verified native overlay version, include verification and copyable diagnostics, and resize their profile tabs to fit the window. The arguments preview is collapsed by default. The status bar shows the current operation while settings or data are loading.
