using System;
using System.IO;
using System.Security.Cryptography;

namespace CommanderX16
{
    internal static class SerialNetworkOverlay
    {
        public const string Version = "0.3.0";
        public const string IecDraft = "IEC draft 1bacc27";
        private const string SerialOnlyVersion = "0.2.1";
        private const string PreviousVersion = "0.2.0";
        private const string R49RomHash = "b81654cc8c87ed96e3ffc7c8e7c312c9f3b7b870c7bb34de61e61eac931b819a";

        public static bool IsKnownVersion(string version) => SupportsCalypso(version) || version == SerialOnlyVersion || version == PreviousVersion;

        public static bool SupportsCalypso(string version) => version == Version || version == IecDraft;

        public static bool Supports(Release release) => Environment.Is64BitOperatingSystem &&
            MainForm.Same(release?.Tag, "r49") && MainForm.Same(release?.Asset, "x16emu_win64-r49.zip");

        public static string Detect(string executable)
        {
            if (!Environment.Is64BitOperatingSystem || !File.Exists(executable)) return null;
            try
            {
                var exe = new FileInfo(executable);
                string version;
                string executableHash;
                switch (exe.Length)
                {
                    case 1017649:
                        version = Version;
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
                    case 1077664:
                        version = IecDraft;
                        executableHash = "c2b3b83a916508044deabb32832e207808b5ac61eefd05beed28c1aba9f9f715";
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

        private static bool Matches(string path, string expected)
        {
            using (var stream = File.OpenRead(path))
            using (var sha256 = SHA256.Create())
                return MainForm.Same(BitConverter.ToString(sha256.ComputeHash(stream)).Replace("-", ""), expected);
        }
    }
}
