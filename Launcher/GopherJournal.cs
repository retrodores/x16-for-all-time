using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace CommanderX16
{
    internal enum GopherSuite { Probe, Transfer, Timing, Comparison, Browser }

    internal static class GopherJournals
    {
        private static readonly int[] TransferCases = { 18, 19, 20, 21, 24, 25, 26, 28, 57 };
        private static readonly int[] TransferModemCases = { 22, 23, 27, 29, 30, 31 };
        private static readonly int[] ComparisonBytes = { 4905, 4867, 4910, 4867 };
        private static readonly int[] ComparisonChecksums = { 41599, 33302, 2206, 33302 };

        internal static bool IsJournalSuite(GopherSuite suite) =>
            suite == GopherSuite.Transfer || suite == GopherSuite.Timing || suite == GopherSuite.Comparison;

        internal static string JournalName(GopherSuite suite, bool portable, bool calypso)
        {
            string prefix = portable ? (calypso ? "S" : "T") : (calypso ? "C" : "");
            string name = suite == GopherSuite.Timing ? "TIMING" : suite == GopherSuite.Comparison ? "COMPARE" : "GDIAG";
            return prefix + name + ".LOG";
        }

        internal static GopherJournal Read(string path, GopherSuite suite, bool nativeTexElec)
        {
            int[] shared = suite == GopherSuite.Timing ? Enumerable.Range(45, 12).ToArray() :
                suite == GopherSuite.Comparison ? Enumerable.Range(36, 4).ToArray() : TransferCases;
            int[] modem = !nativeTexElec || suite == GopherSuite.Timing ? Array.Empty<int>() :
                suite == GopherSuite.Comparison ? Enumerable.Range(40, 5).ToArray() : TransferModemCases;
            var frames = new Dictionary<int, GopherPass>();
            string transport = null;
            if (File.Exists(path))
            {
                byte[] bytes;
                using (var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new BinaryReader(stream))
                    bytes = reader.ReadBytes(checked((int)stream.Length));
                for (int offset = 0; offset + 32 <= bytes.Length;)
                {
                    if (!ValidFrame(bytes, offset)) { offset++; continue; }
                    int phase = bytes[offset + 6];
                    if (phase == 11)
                        transport = Encoding.ASCII.GetString(bytes, offset + 7, 23).TrimEnd('\0');
                    if (phase >= 1 && phase <= 6)
                        frames[bytes[offset + 5]] = new GopherPass(bytes, offset);
                    offset += 32;
                }
            }
            return new GopherJournal(shared, modem, frames, transport);
        }

        private static bool ValidFrame(byte[] bytes, int offset)
        {
            if (bytes[offset] != 'G' || bytes[offset + 1] != 'D' || bytes[offset + 2] != '1') return false;
            int a = 0, b = 0;
            for (int i = 0; i < 30; i++)
            {
                a = (a + bytes[offset + i]) & 255;
                b = (b + a) & 255;
            }
            return bytes[offset + 30] == a && bytes[offset + 31] == b;
        }

        internal sealed class GopherJournal
        {
            private readonly int[] shared;
            private readonly int[] modem;
            private readonly Dictionary<int, GopherPass> frames;
            internal string Transport { get; }
            internal bool Stopped => frames.Values.Any(pass => pass.Phase == 5 || pass.Phase == 6);
            internal bool Finished => shared.Concat(modem).All(id =>
                frames.TryGetValue(id, out var pass) && (pass.Phase == 2 || pass.Phase == 4));

            internal GopherJournal(int[] shared, int[] modem, Dictionary<int, GopherPass> frames, string transport)
            {
                this.shared = shared;
                this.modem = modem;
                this.frames = frames;
                Transport = transport;
            }

            internal string Summary()
            {
                string result = shared.Count(Passed) + "/" + shared.Length + " shared passes";
                if (modem.Length > 0)
                    result += " · " + modem.Count(Passed) + "/" + modem.Length + " TexElec modem passes";
                foreach (int id in shared)
                {
                    if (!frames.TryGetValue(id, out var frame) || frame.Phase == 1) continue;
                    if (!Passed(id)) return result + " · Case " + id + ": " + frame;
                }
                return result;
            }

            internal string FirstDifference(GopherJournal other)
            {
                foreach (int id in shared)
                {
                    frames.TryGetValue(id, out var first);
                    other.frames.TryGetValue(id, out var second);
                    if (first == null || second == null)
                        return "Case " + id + " · " + (first?.ToString() ?? "missing") + " / " + (second?.ToString() ?? "missing");
                    if (!first.Matches(second))
                        return "Case " + id + " · " + first + " / " + second;
                }
                return "Shared case results match.";
            }

            private bool Passed(int id)
            {
                if (!frames.TryGetValue(id, out var pass) || pass.Phase != 2 || pass.Prepare != 0) return false;
                if (id >= 36 && id <= 44)
                {
                    int route = id == 44 ? 2 : (id - 36) % 4;
                    return (pass.Status == 0 || id == 44 && pass.Status == 84) &&
                        pass.Bytes == ComparisonBytes[route] && pass.Checksum == ComparisonChecksums[route];
                }
                if (id == 26 || id == 27)
                    return (pass.Status == 0 || pass.Status == 69) && pass.Bytes == 4864 && pass.Checksum == 20519;
                if (id == 28 || id == 29)
                    return (pass.Status == 0 || pass.Status == 69) && pass.Bytes == 4788 && pass.Checksum == 53952;
                return pass.Status == 0 && pass.Bytes == 4867 && pass.Checksum == 33302 &&
                       (id < 45 || id >= 57 || pass.Terminator == 1 && pass.Receive == 6);
            }
        }

        internal sealed class GopherPass
        {
            internal int Phase { get; }
            internal int Prepare { get; }
            internal int Status { get; }
            internal int Receive { get; }
            internal int Terminator { get; }
            internal int Bytes { get; }
            internal int Checksum { get; }

            internal GopherPass(byte[] frame, int offset)
            {
                Phase = frame[offset + 6];
                Prepare = frame[offset + 7];
                Status = frame[offset + 8];
                Receive = frame[offset + 9];
                Terminator = frame[offset + 13];
                Bytes = frame[offset + 14] | frame[offset + 15] << 8;
                Checksum = frame[offset + 16] | frame[offset + 17] << 8;
            }

            internal bool Matches(GopherPass other) => Phase == other.Phase && Prepare == other.Prepare &&
                Status == other.Status && Receive == other.Receive && Terminator == other.Terminator &&
                Bytes == other.Bytes && Checksum == other.Checksum;

            public override string ToString() =>
                $"{Bytes} bytes, checksum {Checksum}, dot {Terminator}, receive {Receive}, result {Status} (phase {Phase})";
        }
    }
}
