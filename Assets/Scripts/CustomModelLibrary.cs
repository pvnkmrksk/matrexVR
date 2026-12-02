using System;
using System.IO;
using System.Linq;

/// <summary>Named, self-contained model copies in the user's persistent Config folder.</summary>
public static class CustomModelLibrary
{
    public static string Label(string reference)
    {
        if (string.IsNullOrEmpty(reference)) return "Built-in model";
        string normalized = reference.Replace('\\', '/');
        return normalized.StartsWith("Models/Library/", StringComparison.OrdinalIgnoreCase)
            ? "Saved · " + Path.GetFileNameWithoutExtension(normalized) : reference;
    }

    public static string Save(string configRoot, string reference, string name)
    {
        name = (name ?? "").Trim();
        if (name.Length == 0 || name.Length > 80 || name == "." || name == ".." || name.EndsWith(".") ||
            name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || name.IndexOfAny("/\\:*?\"<>|".ToCharArray()) >= 0)
            throw new ArgumentException("Enter a model name of 1–80 characters without filename punctuation such as / or :.");
        if (string.IsNullOrWhiteSpace(reference)) throw new ArgumentException("Choose or import a custom model first.");
        string source = Path.IsPathRooted(reference) ? reference : Path.Combine(configRoot, reference);
        byte[] bytes = File.ReadAllBytes(source);
        ExternalModelLibrary.ValidateEmbeddedGlb(source, bytes);
        string directory = Path.Combine(configRoot, "Models", "Library");
        Directory.CreateDirectory(directory);
        string fileName = name + ".glb";
        if (Directory.EnumerateFiles(directory).Any(path => string.Equals(Path.GetFileName(path), fileName, StringComparison.OrdinalIgnoreCase)))
            throw new IOException("A saved model already has that name. Choose another name; the existing model was kept.");
        string temporary = Path.Combine(directory, ".saving-" + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, Path.Combine(directory, fileName));
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
        return "Models/Library/" + fileName;
    }
}
