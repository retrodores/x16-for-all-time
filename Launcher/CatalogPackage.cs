using System;
using System.Runtime.Serialization;

namespace CommanderX16
{
    [DataContract]
    internal sealed class CatalogPackage
    {
        [DataMember(Name = "format")] public string Format { get; set; }
        [DataMember(Name = "url")] public string Url { get; set; }
        [DataMember(Name = "prg")] public string Prg { get; set; }

        public bool Supported => IsWebUrl(Url) &&
            (Format == "prg" || Format == "zip");

        public static bool IsWebUrl(string url) =>
            Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp) &&
            uri.Host.Length != 0 && uri.UserInfo.Length == 0;
    }
}
