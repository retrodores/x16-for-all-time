using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace CommanderX16
{
    // All peripheral allocation checks also run for command-line generation,
    // not just the controls: old profiles, Favorites and Run once are covered.
    internal static class PeripheralOptions
    {
        internal static int Id(string value, int fallback, int max, string label)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            if (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id < 8 || id > max)
                throw new InvalidOperationException(label + " device must be 8–" + max + ".");
            return id;
        }
        internal static int HostId(Profile p) => Id(p.HostFsDevice, 8, 31, "HostFS");
        internal static void ValidateSerialAddress(string address)
        {
            if (string.IsNullOrWhiteSpace(address)) return;
            string a = address.Trim();
            if (a.StartsWith("0x", StringComparison.OrdinalIgnoreCase)) a = a.Substring(2);
            if (!int.TryParse(a, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int n) ||
                n < 0x9f60 || n > 0x9ff0 || (n & 15) != 0 || n == 0x9fb0)
                throw new InvalidOperationException("Serial address must be a free 16-byte I/O slot ($9F60–$9FF0, excluding $9FB0).");
        }
        internal static bool SupportsIec(Emulator build) => build?.UpstreamOptions == true && build.SupportsIec;
        internal static bool SupportsMeatloafNetwork(Emulator build) => SupportsIec(build) && build.SupportsMeatloafNetwork;
        internal static bool WritebackEnabled(Profile p) => p.EnableIecWriteback ?? !string.IsNullOrWhiteSpace(p.IecWriteback);
        internal static bool HostActive(Profile p) => !p.DisableHostFs &&
            (string.IsNullOrWhiteSpace(p.SdCard) || !string.IsNullOrWhiteSpace(p.HostFsDevice));

        // The transient PRG loader also reserves its HostFS unit, even with SD.
        internal static SortedDictionary<int, string> DeviceMap(Emulator build, Profile p, bool prg = false)
        {
            var devices = new SortedDictionary<int, string>();
            if (build?.UpstreamOptions != true) return devices;
            bool sd = !string.IsNullOrWhiteSpace(p.SdCard);
            bool disk = SupportsIec(build) && p.IecEnabled, meat = SupportsIec(build) && p.MeatloafEnabled;
            bool host = HostActive(p);
            if (prg && p.DisableHostFs)
                throw new InvalidOperationException("PRG autoload requires HostFS. Enable HostFS or use a BASIC bootstrap.");
            if (sd) devices.Add(8, "SD card");
            if (host)
            {
                int hostId = HostId(p);
                if (devices.ContainsKey(hostId))
                    throw new InvalidOperationException("Device 8 is occupied by the SD card. Change the HostFS device in Advanced or disable HostFS.");
                devices.Add(hostId, p.LegacySerial ? "Legacy serial HostFS" : "HostFS");
            }
            if (p.LegacySerial && (disk || meat))
                throw new InvalidOperationException("Legacy serial HostFS cannot share the IEC bus with the 1541 or Meatloaf. Disable one of the incompatible attachments.");
            Action<int,string> claim = (id, label) =>
            {
                if (devices.TryGetValue(id, out var owner))
                    throw new InvalidOperationException("Device " + id + " is occupied by " + (owner == "SD card" ? "the SD card" : owner) + ". Choose different device IDs for " + label + " and " + owner + ".");
                if (prg && id == HostId(p))
                    throw new InvalidOperationException("Device " + id + " is reserved for PRG autoload. Move " + label + " or assign HostFS another free device in Advanced.");
                devices.Add(id, label);
            };
            if (disk) claim(Id(p.IecDevice, 9, 11, "1541"), "1541");
            if (meat) claim(Id(p.MeatloafDevice, 10, 15, "Meatloaf"), "Meatloaf");
            if (meat && SupportsMeatloafNetwork(build) && p.MeatloafNetwork) claim(16, "Meatloaf network");
            return devices;
        }

        internal static string DescribeDevices(Emulator build, Profile p, bool prg = false)
        {
            var devices = DeviceMap(build, p, prg);
            return devices.Count == 0 ? "No active IEC devices." :
                string.Join("  ·  ", devices.Select(pair => pair.Key + " " + pair.Value));
        }

        internal static void AddArguments(List<string> args, Emulator build, Profile p, string extra, bool validate)
        {
            if (!build.UpstreamOptions) return;
            // Check raw bus options even when no peripheral is checked.
            foreach (string flag in new[]{"-iec","-iec-writeback","-iec-trace","-meatloaf","-meatloaf-device",
                "-meatloaf-root","-meatloaf-url","-meatloaf-readonly","-meatloaf-network","-iec-srq","-meatloaf-firmware","-hostfsdev","-nohostfs","-nohostieee","-sdcard","-serial","-fsroot"})
                if (Launch.HasExtraOption(extra,flag))
                    throw new InvalidOperationException("Move " + flag + " from Extra arguments to IEC, System or Advanced.");
            DeviceMap(build, p);
            if (p.DisableHostFs) args.Add("-nohostfs");
            else if (!string.IsNullOrWhiteSpace(p.HostFsDevice))
            {
                args.Add("-hostfsdev"); args.Add(HostId(p).ToString(CultureInfo.InvariantCulture));
            }
            bool disk=SupportsIec(build) && p.IecEnabled, meat=SupportsIec(build) && p.MeatloafEnabled;
            if (p.LegacySerial) args.Add("-serial");
            if (!disk && !meat) return;
            if (disk)
            {
                int diskId = Id(p.IecDevice,9,11,"1541");
                string model=string.IsNullOrWhiteSpace(p.IecModel)?"1541":p.IecModel;
                if (model!="1541" && model!="1541-II") throw new InvalidOperationException("Choose a 1541 model.");
                if (string.IsNullOrWhiteSpace(p.IecRom) || string.IsNullOrWhiteSpace(p.IecImage))
                    throw new InvalidOperationException("Choose a local drive ROM and D64 image.");
                string rom=Path.GetFullPath(p.IecRom), image=Path.GetFullPath(p.IecImage);
                if (validate)
                {
                    Launch.CheckPath(rom,"1541 ROM"); Launch.CheckPath(image,"D64 image");
                    if (new FileInfo(rom).Length!=16384) throw new InvalidOperationException("The drive ROM must be 16 KiB.");
                    long size = new FileInfo(image).Length;
                    if (size != 174848 && size != 196608) throw new InvalidOperationException("Choose a plain 35- or 40-track D64 image.");
                }
                args.AddRange(new[]{"-iec",diskId.ToString(CultureInfo.InvariantCulture),model,rom,image});
                if (WritebackEnabled(p))
                {
                    if (p.Mhz!="2") throw new InvalidOperationException("1541 writeback requires an explicit 2 MHz CPU clock.");
                    if (string.IsNullOrWhiteSpace(p.IecWriteback)) throw new InvalidOperationException("Choose a new D64 writeback filename in Advanced.");
                    string output = NewOutput(p.IecWriteback,"D64 writeback",validate);
                    if (string.Equals(output,image,StringComparison.OrdinalIgnoreCase) || string.Equals(output,rom,StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("D64 writeback must use a separate new file.");
                    if (!string.IsNullOrWhiteSpace(p.IecTrace) && string.Equals(output,Path.GetFullPath(p.IecTrace),StringComparison.OrdinalIgnoreCase))
                        throw new InvalidOperationException("IEC trace and D64 writeback require different filenames.");
                    args.AddRange(new[]{"-iec-writeback",output});
                }
            }
            if (meat)
            {
                int meatId = Id(p.MeatloafDevice,10,15,"Meatloaf");
                args.AddRange(new[]{"-meatloaf","-meatloaf-device",meatId.ToString(CultureInfo.InvariantCulture)});
                Launch.AddPath(args,"-meatloaf-root",p.MeatloafRoot,"Meatloaf local root",validate,true);
                if (!string.IsNullOrWhiteSpace(p.MeatloafUrl))
                {
                    string location=p.MeatloafUrl.Trim();
                    if (location.StartsWith("ML:",StringComparison.OrdinalIgnoreCase))
                    {
                        if (!SupportsMeatloafNetwork(build))
                            throw new InvalidOperationException("ML: short codes require a newer Meatloaf overlay.");
                        if (!System.Text.RegularExpressions.Regex.IsMatch(location, @"\AML:[A-Za-z0-9._~$*\-]+(?:[/?#][^\s""]*)?\z",
                            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant))
                            throw new InvalidOperationException("Enter a valid initial URL or ML: code, such as ML:X16FILES.");
                    }
                    else if (!Uri.TryCreate(location,UriKind.Absolute,out Uri url) ||
                        (url.Scheme!="http" && url.Scheme!="https") || !string.IsNullOrEmpty(url.UserInfo))
                        throw new InvalidOperationException("Enter an HTTP(S) URL without embedded credentials or a supported ML: code.");
                    args.AddRange(new[]{"-meatloaf-url",p.MeatloafUrl.Trim()});
                }
                if (p.MeatloafReadOnly) args.Add("-meatloaf-readonly");
                if (SupportsMeatloafNetwork(build) && p.MeatloafNetwork) args.Add("-meatloaf-network");
            }
            if (SupportsMeatloafNetwork(build) && p.IecSrq) args.Add("-iec-srq");
            if (!string.IsNullOrWhiteSpace(p.IecTrace))
            {
                string trace = NewOutput(p.IecTrace,"IEC trace",validate);
                if (disk && new[]{p.IecImage,p.IecRom}.Any(path => string.Equals(trace,Path.GetFullPath(path),StringComparison.OrdinalIgnoreCase)))
                    throw new InvalidOperationException("IEC trace must use a separate new file.");
                args.AddRange(new[]{"-iec-trace",trace});
            }
        }
        private static string NewOutput(string path,string label,bool validate)
        {
            string full=Path.GetFullPath(path.Trim());
            if (validate)
            {
                Launch.CheckPath(Path.GetDirectoryName(full),label+" folder",true);
                if (File.Exists(full) || Directory.Exists(full))
                    throw new InvalidOperationException(label + " requires a new filename, not an existing file.");
            }
            return full;
        }
    }
}
