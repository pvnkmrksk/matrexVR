using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace ConfigurationUI
{
    /// <summary>Operator-selected references to experiment files in this configuration profile.</summary>
    public static class ExperimentPresetLibrary
    {
        private const string Index = "Presets/experiments.metadata.json";
        public static readonly StringComparer Comparer = Path.DirectorySeparatorChar == '\\'
            ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;

        public static string Reference(string root, string file)
        {
            if (string.IsNullOrWhiteSpace(file)) throw new ArgumentException("Choose an experiment file.");
            string full = Path.GetFullPath(Path.Combine(root, file));
            string relative = Path.GetRelativePath(Path.GetFullPath(root), full).Replace('\\', '/');
            return relative == ".." || relative.StartsWith("../", StringComparison.Ordinal) || Path.IsPathRooted(relative)
                ? full : relative;
        }

        public static HashSet<string> Read(string root)
        {
            var entries = new HashSet<string>(Comparer);
            string path = Path.Combine(root, Index);
            if (!File.Exists(path)) return entries;
            foreach (var item in JArray.Parse(File.ReadAllText(path)))
            {
                if (item.Type != JTokenType.String || string.IsNullOrWhiteSpace((string)item))
                    throw new InvalidDataException("Invalid experiment reference in " + path);
                entries.Add(Reference(root, (string)item));
            }
            return entries;
        }

        public static void SetSaved(string root, string file, bool saved)
        {
            string reference = Reference(root, file);
            if (saved)
            {
                var preset = ExperimentBlocks.Read(reference, Path.Combine(root, reference));
                if (preset.Schema == "system" || preset.Schema == "sequence")
                    throw new ArgumentException("Choose an individual experiment config.");
            }
            string path = Path.Combine(root, Index);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            // Different workbench instances can share a profile. Merge the change with the latest list.
            using (new FileStream(path + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None))
            {
                var entries = Read(root);
                if (!(saved ? entries.Add(reference) : entries.Remove(reference))) return;
                string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, new JArray(entries.OrderBy(x => x, Comparer)).ToString(Formatting.Indented) + "\n", new UTF8Encoding(false));
                    if (File.Exists(path)) File.Replace(temporary, path, null);
                    else File.Move(temporary, path);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
        }
    }
}
