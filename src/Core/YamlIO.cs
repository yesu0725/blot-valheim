using System;
using System.IO;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Blot
{
    // All Blót data files are YAML, written atomically (temp file + replace) like the
    // sibling mods' ledgers, so a crash mid-write never leaves half a file.
    internal static class YamlIO
    {
        private static readonly ISerializer Ser = new SerializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .ConfigureDefaultValuesHandling(DefaultValuesHandling.Preserve)
            .Build();

        private static readonly IDeserializer De = new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();

        public static T Load<T>(string path) where T : class, new()
        {
            try
            {
                if (!File.Exists(path)) return new T();
                var text = File.ReadAllText(path);
                if (string.IsNullOrWhiteSpace(text)) return new T();
                return De.Deserialize<T>(text) ?? new T();
            }
            catch (Exception ex)
            {
                BlotPlugin.Log.LogError($"Could not read {path}: {ex.Message}. Keeping a copy as .broken and starting empty.");
                try { File.Copy(path, path + ".broken", true); } catch { }
                return new T();
            }
        }

        // For files people edit by hand: never replaces a good value with an empty one and
        // leaves no .broken copy. False (with the parser's message) when the file can't be read.
        public static bool TryLoad<T>(string path, out T value, out string error) where T : class, new()
        {
            value = null;
            error = null;
            try
            {
                var text = File.ReadAllText(path);
                value = string.IsNullOrWhiteSpace(text) ? new T() : (De.Deserialize<T>(text) ?? new T());
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message.Replace('\r', ' ').Replace('\n', ' ');
                return false;
            }
        }

        // Returns null when the file is missing; throws nothing.
        public static T LoadOrNull<T>(string path) where T : class, new()
        {
            return File.Exists(path) ? Load<T>(path) : null;
        }

        public static void Save<T>(string path, T value, string header = null)
        {
            SaveText(path, (header ?? "") + Ser.Serialize(value));
        }

        public static void SaveText(string path, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp = path + ".tmp";
                File.WriteAllText(tmp, text);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (Exception ex)
            {
                BlotPlugin.Log.LogError($"Could not write {path}: {ex.Message}");
            }
        }

        public static void SaveBytes(string path, byte[] data)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                var tmp = path + ".tmp";
                File.WriteAllBytes(tmp, data);
                if (File.Exists(path)) File.Replace(tmp, path, null);
                else File.Move(tmp, path);
            }
            catch (Exception ex)
            {
                BlotPlugin.Log.LogError($"Could not write {path}: {ex.Message}");
            }
        }
    }
}
