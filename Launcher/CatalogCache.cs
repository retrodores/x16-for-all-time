using System;
using System.IO;
using System.Runtime.Serialization;

namespace CommanderX16
{
    [DataContract]
    internal sealed class CatalogCache<T> where T : class
    {
        [DataMember] public T Listing;
        [DataMember] public DateTime Refreshed;

        public static CatalogCache<T> Load(string name)
        {
            try { return Json.Read<CatalogCache<T>>(File.ReadAllBytes(PathFor(name))); }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
            catch (SerializationException) { return null; }
        }

        public static string Save(string name, T listing)
        {
            var path = PathFor(name);
            string temporary = path + ".tmp";
            try
            {
                var refreshed = DateTime.UtcNow;
                File.WriteAllBytes(temporary, Json.Write(new CatalogCache<T> { Listing = listing, Refreshed = refreshed }));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return "Listing refreshed " + refreshed.ToLocalTime().ToString("g");
            }
            catch (IOException) { return "Listing refreshed. Could not save it for offline use."; }
            catch (UnauthorizedAccessException) { return "Listing refreshed. Could not save it for offline use."; }
        }

        public string SavedStatus => "Saved listing from " + Refreshed.ToLocalTime().ToString("g");

        private static string PathFor(string name) => Path.Combine(SettingsStore.Home, name + "-listing.json");
    }
}
