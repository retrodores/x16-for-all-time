using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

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
        internal static void AddArguments(List<string> args, Emulator build, Profile p, string extra, bool validate)
        {
            if (!build.UpstreamOptions) return;
            if (p.DisableHostFs && !string.IsNullOrWhiteSpace(p.HostFsDevice))
                throw new InvalidOperationException("Disable HostFS or assign a HostFS device, not both.");
            if (p.DisableHostFs) args.Add("-nohostfs");
            else if (!string.IsNullOrWhiteSpace(p.HostFsDevice))
            {
                args.Add("-hostfsdev"); args.Add(HostId(p).ToString(CultureInfo.InvariantCulture));
            }
            bool disk=build.SupportsIec && p.IecEnabled, meat=build.SupportsIec && p.MeatloafEnabled;
            bool legacy = p.LegacySerial || Launch.HasExtraOption(extra,"-serial");
            if (legacy && (disk || meat))
                throw new InvalidOperationException("Legacy serial HostFS cannot share the IEC bus with the 1541 or Meatloaf.");
            if (p.LegacySerial) args.Add("-serial");
            if (!disk && !meat) return;
            // Additional flags must not bypass the structured drive allocator.
            foreach (string flag in new[]{"-iec","-iec-writeback","-iec-trace","-meatloaf","-meatloaf-device",
                "-meatloaf-root","-meatloaf-url","-meatloaf-readonly","-hostfsdev","-nohostfs","-nohostieee","-sdcard"})
                if (Launch.HasExtraOption(extra,flag))
                    throw new InvalidOperationException("Move " + flag + " from Extra arguments to the IEC or System tab.");
            int diskId=Id(p.IecDevice,9,11,"1541"), meatId=Id(p.MeatloafDevice,10,15,"Meatloaf");
            if (disk && meat && diskId==meatId) throw new InvalidOperationException("Choose different device IDs for the 1541 and Meatloaf.");
            bool sd=!string.IsNullOrWhiteSpace(p.SdCard);
            bool host=!p.DisableHostFs && (!sd || !string.IsNullOrWhiteSpace(p.HostFsDevice));
            int hostId=HostId(p);
            Action<int> check = id => {
                if (sd && id==8) throw new InvalidOperationException("Device 8 is occupied by the SD card.");
                if (host && id==hostId) throw new InvalidOperationException("Device " + id + " is occupied by HostFS. Move or disable HostFS.");
            };
            if (disk)
            {
                check(diskId);
                string model=string.IsNullOrWhiteSpace(p.IecModel)?"1541":p.IecModel;
                if (model!="1541" && model!="1541-II") throw new InvalidOperationException("Choose a 1541 model.");
                if (string.IsNullOrWhiteSpace(p.IecRom) || string.IsNullOrWhiteSpace(p.IecImage))
                    throw new InvalidOperationException("Choose a local drive ROM and D64 image.");
                string rom=Path.GetFullPath(p.IecRom), image=Path.GetFullPath(p.IecImage);
                if (validate)
                {
                    Launch.CheckPath(rom,"1541 ROM"); Launch.CheckPath(image,"D64 image");
                    if (new FileInfo(rom).Length!=16384) throw new InvalidOperationException("The drive ROM must be 16 KiB.");
                }
                args.AddRange(new[]{"-iec",diskId.ToString(CultureInfo.InvariantCulture),model,rom,image});
                if (!string.IsNullOrWhiteSpace(p.IecWriteback))
                {
                    if (p.Mhz!="2") throw new InvalidOperationException("1541 writeback requires an explicit 2 MHz CPU clock.");
                    args.AddRange(new[]{"-iec-writeback",NewOutput(p.IecWriteback,"D64 writeback",validate)});
                }
            }
            if (meat)
            {
                check(meatId);
                args.AddRange(new[]{"-meatloaf","-meatloaf-device",meatId.ToString(CultureInfo.InvariantCulture)});
                Launch.AddPath(args,"-meatloaf-root",p.MeatloafRoot,"Meatloaf local root",validate,true);
                if (!string.IsNullOrWhiteSpace(p.MeatloafUrl))
                {
                    if (!Uri.TryCreate(p.MeatloafUrl.Trim(),UriKind.Absolute,out Uri url) ||
                        (url.Scheme!="http" && url.Scheme!="https") || !string.IsNullOrEmpty(url.UserInfo))
                        throw new InvalidOperationException("Enter an HTTP(S) URL without embedded credentials.");
                    args.AddRange(new[]{"-meatloaf-url",p.MeatloafUrl.Trim()});
                }
                if (p.MeatloafReadOnly) args.Add("-meatloaf-readonly");
            }
            if (!string.IsNullOrWhiteSpace(p.IecTrace))
                args.AddRange(new[]{"-iec-trace",NewOutput(p.IecTrace,"IEC trace",validate)});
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
