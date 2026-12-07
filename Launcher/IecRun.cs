using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.Serialization;

namespace CommanderX16
{
    [DataContract]
    internal sealed class IecRun
    {
        [DataMember] public string Model;
        [DataMember] public int Unit;
        [DataMember] public string DriveRom;
        [DataMember] public string Image;
        [DataMember] public bool Writeback;
        [DataMember] public bool Trace;

        internal string DescribeDevices(string options)
        {
            if ((Model != "1541" && Model != "1541-II") || Unit < 8 || Unit > 11)
                throw new InvalidOperationException("Choose a 1541 or 1541-II on device 8–11.");

            var tokens = Launch.ArgumentTokens.Matches(options ?? "").Cast<System.Text.RegularExpressions.Match>()
                .Select(t => t.Value.Trim('"')).ToArray();
            bool Has(string flag) => tokens.Contains(flag, StringComparer.Ordinal);
            foreach (string flag in new[] { "-iec", "-iec-writeback", "-iec-trace", "-serial", "-prg", "-bas", "-run" })
                if (Has(flag))
                    throw new InvalidOperationException("Remove " + flag + " from Additional arguments for a disk-only IEC run.");

            bool sd = Has("-sdcard");
            int hostUnit = 8;
            bool explicitHost = false;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i] == "-hostfsdev")
                {
                    if (++i == tokens.Length || !int.TryParse(tokens[i], NumberStyles.None, CultureInfo.InvariantCulture,
                        out hostUnit) || hostUnit < 8 || hostUnit > 31)
                        throw new InvalidOperationException("HostFS requires a device number from 8 to 31.");
                    explicitHost = true;
                }
                else if (tokens[i] == "-nohostfs" || tokens[i] == "-nohostieee")
                    explicitHost = false;
            }
            if (Unit == 8 && sd)
                throw new InvalidOperationException("Device 8 is used by VERA SD. Choose IEC device 9 or higher.");
            if (Unit == hostUnit && explicitHost)
                throw new InvalidOperationException("Device " + Unit + " is used by HostFS. Choose a different IEC device.");

            bool host = explicitHost || (!sd && !Has("-nohostfs") && !Has("-nohostieee") && hostUnit != Unit);
            return Unit + " · IEC " + Model +
                (sd ? "     8 · VERA SD" : "") +
                (host ? "     " + hostUnit + " · HostFS" : "") +
                (Has("-serialcard") ? "     TexElec Serial" : "") +
                (Has("-calypsocard") ? "     Calypso" : "");
        }

        internal Request Prepare(Emulator emulator, Profile profile, string folder)
        {
            if (SerialNetworkOverlay.Detect(emulator.Exe) != SerialNetworkOverlay.IecDraft)
                throw new InvalidOperationException("Register the supported IEC draft with its matching R49 rom.bin.");
            string options = Launch.OptionArguments(emulator, profile, folder, true);
            DescribeDevices(options);
            if (!File.Exists(DriveRom) || new FileInfo(DriveRom).Length != 16384)
                throw new InvalidOperationException("Choose a locally supplied 16 KiB drive ROM.");
            if (!File.Exists(Image) || !string.Equals(Path.GetExtension(Image), ".d64", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Choose an existing D64 image.");
            long size = new FileInfo(Image).Length;
            if (size != 174848 && size != 196608)
                throw new InvalidOperationException("Choose a standard 35- or 40-track D64 without an error table.");

            string rom = Path.GetFullPath(DriveRom);
            string disk = Path.GetFullPath(Image);
            string suffix = Guid.NewGuid().ToString("N");
            string args = options + " -iec " + Unit + " " + Model + " " + Launch.Quote(rom) + " " + Launch.Quote(disk);
            if (Writeback) args += " -iec-writeback " + Launch.Quote(Path.Combine(folder, "iec-edited-" + suffix + ".d64"));
            if (Trace) args += " -iec-trace " + Launch.Quote(Path.Combine(folder, "iec-bus-" + suffix + ".csv"));
            return new Request { Action = "Launch", Exe = Path.GetFullPath(emulator.Exe), Arguments = args.Trim(), WorkingDirectory = folder };
        }
    }
}
