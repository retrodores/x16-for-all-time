using System;
using System.IO;
using System.Security.Cryptography;

namespace CommanderX16
{
    internal static class SerialNetworkOverlay
    {
        public const string Version = MeatloafNetworkVersion;
        private const string IecVersion = "0.5.0";
        public const string MeatloafNetworkVersion = "0.6.0";
        private const string MeatloafPreview3 = "0.6.0-preview.3";
        private const string MeatloafPreview2 = "0.6.0-preview.2";
        private const long BundledExeLength = 0; // populated by PrepareNativeOverlay.ps1
        private const string BundledExeHash = "__NATIVE_EXE_HASH__";
        private const string MeatloafPreview1 = "0.6.0-preview.1";
        private const string MultiSocketVersion = "0.4.0";
        private const string CalypsoVersion = "0.3.0";
        private const string CalypsoPatchVersion = "0.3.1";
        private const string SerialOnlyVersion = "0.2.1";
        private const string PreviousVersion = "0.2.0";
        private const string R49RomHash = "b81654cc8c87ed96e3ffc7c8e7c312c9f3b7b870c7bb34de61e61eac931b819a";

        public static bool IsKnownVersion(string version) => SupportsCalypso(version) || version == SerialOnlyVersion || version == PreviousVersion;

        public static bool SupportsIec(string version) => version == IecVersion || SupportsMeatloafNetwork(version);

        public static bool SupportsMeatloafNetwork(string version) => version == MeatloafNetworkVersion || version == MeatloafPreview3 || version == MeatloafPreview2 || version == MeatloafPreview1;

        public static bool SupportsCalypso(string version) => SupportsIec(version) || version == MultiSocketVersion || version == CalypsoVersion || version == CalypsoPatchVersion;

        public static bool Supports(Release release) => Environment.Is64BitOperatingSystem &&
            MainForm.Same(release?.Tag, "r49") && MainForm.Same(release?.Asset, "x16emu_win64-r49.zip");

        public static string Describe(Emulator emulator)
        {
            if (emulator == null) return "No emulator selected";
            if (!File.Exists(emulator.Exe)) return "Overlay: emulator executable missing";
            if (IsKnownVersion(emulator.SerialOverlayVersion))
                return "Serial/Network overlay " + emulator.SerialOverlayVersion + " (verified)" +
                    (emulator.SerialOverlayVersion == Version ? "" : " — update available: " + Version);
            return "Overlay: no verified Serial/Network overlay (stock or custom build)";
        }

        public static string Detect(string executable)
        {
            if (!Environment.Is64BitOperatingSystem || !File.Exists(executable)) return null;
            try
            {
                var exe = new FileInfo(executable);
                if (exe.Length == BundledExeLength && Matches(executable, BundledExeHash))
                    return MatchesR49Rom(exe) ? MeatloafNetworkVersion : null;
                if (exe.Length == 3563736 && Matches(executable, "c295c2ef6d5e075d41acd26709677b058ff2e5a45de1fce26a0ed791e8a069b7"))
                    return MatchesR49Rom(exe) ? MeatloafNetworkVersion : null;
                string version;
                string executableHash;
                switch (exe.Length)
                {
                    case 3563389:
                        // Preview builds have identical sizes but different executable hashes.
                        version = MeatloafPreview2;
                        executableHash = "0ee01a894382195c867e5d1b1c6e6943405d06aa43987f81e02002a31ec55087";
                        if (!Matches(executable, executableHash))
                        {
                            version = MeatloafPreview1;
                            executableHash = "8397b79e057a281ec6ee4523f7b8b7e1869920a01d0493047795349ed2445694";
                        }
                        break;
                    case 3547344:
                        version = IecVersion;
                        executableHash = "384f9f86965edecb26fe2ff0566a9aadc6f751a74a50aeede918419bcc190f1a";
                        break;
                    case 1028262:
                        version = MultiSocketVersion;
                        executableHash = "9f4383e01c61c03ef32a2b03da0947dba65cb68ebcb2ee667c40cb828390f853";
                        break;
                    case 1018198:
                        version = CalypsoPatchVersion;
                        executableHash = "79092a50ce99d4ee8a67cd0c6fb3596c03ffde09f36b76aad45aef45c2535d9e";
                        break;
                    case 1017649:
                        version = CalypsoVersion;
                        executableHash = "f79d3c11d517cc25b669224d1594ace9cbcfd7d2c7b1efdb0b956dba2431071f";
                        break;
                    case 1014736:
                        version = SerialOnlyVersion;
                        executableHash = "7146eeb2df7e58702984634a5b6d87ec6f08521823024e006a116d2e1fe6a84c";
                        break;
                    case 1094580:
                        version = PreviousVersion;
                        executableHash = "13e02042ddf8a2989872ec3230c3897f85028e2b9e40e6307d1de6b8ceb1ce65";
                        break;
                    default:
                        return null;
                }
                var rom = Path.Combine(exe.DirectoryName, "rom.bin");
                return File.Exists(rom) && Matches(executable, executableHash) && Matches(rom, R49RomHash)
                    ? version : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static bool MatchesR49Rom(FileInfo exe)
        {
            var rom = Path.Combine(exe.DirectoryName, "rom.bin");
            return File.Exists(rom) && Matches(rom, R49RomHash);
        }

        private static bool Matches(string path, string expected)
        {
            using (var stream = File.OpenRead(path))
            using (var sha256 = SHA256.Create())
                return MainForm.Same(BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", ""), expected);
        }
    }
}
