using System;
using System.IO;
using System.Runtime.Serialization;

namespace CommanderX16
{
    [DataContract]
    internal sealed class RunHistoryEntry
    {
        [DataMember] public DateTime Started;
        [DataMember] public string Name;
        [DataMember] public string Mode;
        [DataMember] public string Path;
        [DataMember] public Request Command;
        [DataMember] public Emulator Emulator;
        [DataMember] public Profile Options;
        [DataMember(EmitDefaultValue = false)] public string CatalogId;
        [DataMember(EmitDefaultValue = false)] public CatalogPackage Package;
        [DataMember(EmitDefaultValue = false)] public string EntryPoint;
        [DataMember(EmitDefaultValue = false)] public string KitPath;
        [DataMember(EmitDefaultValue = false)] public string KitRevision;
        [DataMember(EmitDefaultValue = false)] public string KitRoot;
        [DataMember(EmitDefaultValue = false)] public string LocalArchive;

        [DataMember(EmitDefaultValue = false)] public string Id;
        [DataMember(EmitDefaultValue = false)] public string RestoredPath;
        [DataMember(EmitDefaultValue = false)] public string RestoredKitRoot;
        [DataMember(EmitDefaultValue = false)] public Request RestoredCommand;

        public Request EffectiveCommand => RestoredCommand != null && (File.Exists(RestoredPath) || !File.Exists(Path))
            ? RestoredCommand : Command;
        public bool MatchesRun(RunHistoryEntry other) => Id != null ? Id == other.Id :
            Started.Ticks / TimeSpan.TicksPerMillisecond == other.Started.Ticks / TimeSpan.TicksPerMillisecond &&
            Path == other.Path && Name == other.Name && Command?.Arguments == other.Command?.Arguments;

        public string Source => CatalogId != null ? "X16 Files" : KitPath != null ? "SD Card Kit" : "Local";
        public bool CanDownload => CatalogId != null || KitPath != null;

        public RunHistoryEntry WithSettings(Emulator emulator, Profile options)
        {
            Emulator = Json.Read<Emulator>(Json.Write(emulator));
            Options = Profile.CopyOptions(options, emulator);
            return this;
        }

        public RunHistoryEntry Copy() => (RunHistoryEntry)MemberwiseClone();

        public static string RelativeEntry(string root, string path)
        {
            string directory = System.IO.Path.GetFullPath(root).TrimEnd(System.IO.Path.DirectorySeparatorChar) +
                System.IO.Path.DirectorySeparatorChar;
            string file = System.IO.Path.GetFullPath(path);
            return file.StartsWith(directory, StringComparison.OrdinalIgnoreCase)
                ? file.Substring(directory.Length).Replace('\\', '/') : null;
        }
    }
}
