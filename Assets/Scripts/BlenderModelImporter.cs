using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

/// <summary>Authoring-only conversion. Experiments and replay still consume archived GLB bytes.</summary>
public static class BlenderModelImporter
{
    public static string FindBlender()
    {
        string name = Environment.OSVersion.Platform == PlatformID.Win32NT ? "blender.exe" : "blender";
        foreach (string folder in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(folder)) continue;
            string candidate = Path.Combine(folder.Trim('"'), name);
            if (File.Exists(candidate)) return candidate;
        }
        const string mac = "/Applications/Blender.app/Contents/MacOS/Blender";
        if (File.Exists(mac)) return mac;
        string windows = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Blender Foundation");
        if (Directory.Exists(windows))
            foreach (string folder in Directory.GetDirectories(windows).OrderByDescending(p => p, StringComparer.OrdinalIgnoreCase))
                if (File.Exists(Path.Combine(folder, name))) return Path.Combine(folder, name);
        return "";
    }

    // Same argv quoting rules as the native tracker launcher; no shell is involved.
    public static string Quote(string value)
    {
        var result = new System.Text.StringBuilder("\""); int slashes = 0;
        foreach (char c in value)
        {
            if (c == '\\') { slashes++; continue; }
            if (c == '"') { result.Append('\\', slashes * 2 + 1); result.Append(c); }
            else { result.Append('\\', slashes); result.Append(c); }
            slashes = 0;
        }
        result.Append('\\', slashes * 2); return result.Append('"').ToString();
    }

    public static async Task<string> ConvertAsync(string executable, string source, string texture, string configRoot,
        string script, CancellationToken cancellationToken, int timeoutMilliseconds = 300000)
    {
        if (!File.Exists(source) || !string.Equals(Path.GetExtension(source), ".blend", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Choose an existing .blend file.");
        if (string.IsNullOrWhiteSpace(executable) || !File.Exists(executable))
            throw new ArgumentException("Blender was not found. Install Blender, or choose its executable below.");
        if (!string.IsNullOrWhiteSpace(texture) && !File.Exists(texture)) throw new ArgumentException("The selected texture image does not exist.");
        source = Path.GetFullPath(source);
        texture = string.IsNullOrWhiteSpace(texture) ? "" : Path.GetFullPath(texture);
        string temporary = Path.Combine(Path.GetTempPath(), "matrex-blender-" + Guid.NewGuid().ToString("N"));
        string directory = Path.Combine(Path.GetFullPath(configRoot), "Models", "Imported");
        string importId = Guid.NewGuid().ToString("N");
        string output = Path.Combine(directory, Path.GetFileNameWithoutExtension(source) + "-" + importId + ".glb");
        string staged = Path.Combine(directory, ".importing-" + importId + ".tmp");
        Directory.CreateDirectory(temporary);
        try
        {
            string python = Path.Combine(temporary, "export.py"), converted = Path.Combine(temporary, "model.glb");
            File.WriteAllText(python, script);
            await Task.Run(async () =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                var args = new[] { "-noaudio", "--background", "--factory-startup", "--disable-autoexec", "--python-exit-code", "1", "--python", python, "--", source, converted, texture };
                var info = new ProcessStartInfo(executable, string.Join(" ", args.Select(Quote))) {
                    UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true,
                    CreateNoWindow = true, WorkingDirectory = Path.GetDirectoryName(source)
                };
                using (var process = new Process { StartInfo = info })
                {
                    try
                    {
                        process.Start();
                        // Drain both pipes concurrently, retaining only a bounded diagnostic tail.
                        var stdout = ReadTail(process.StandardOutput); var stderr = ReadTail(process.StandardError);
                        var timer = Stopwatch.StartNew();
                        while (!process.WaitForExit(100))
                        {
                            cancellationToken.ThrowIfCancellationRequested();
                            if (timer.ElapsedMilliseconds > timeoutMilliseconds) throw new TimeoutException("Blender conversion exceeded five minutes. Try a smaller model or export a GLB in Blender.");
                        }
                        cancellationToken.ThrowIfCancellationRequested();
                        string diagnostic = (await stdout) + "\n" + (await stderr);
                        if (process.ExitCode != 0 || !File.Exists(converted))
                            throw new InvalidOperationException("Blender could not convert the model. " + diagnostic.Trim());
                    }
                    finally
                    {
                        try { if (!process.HasExited) { process.Kill(); process.WaitForExit(5000); } } catch (InvalidOperationException) { }
                    }
                }
                ExternalModelLibrary.ValidateEmbeddedGlb(converted, File.ReadAllBytes(converted));
                cancellationToken.ThrowIfCancellationRequested();
                Directory.CreateDirectory(directory);
                using (var input = File.OpenRead(converted))
                using (var file = new FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await input.CopyToAsync(file, 81920, cancellationToken);
            }, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(staged, output);
            return output;
        }
        finally
        {
            try { File.Delete(staged); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            try { Directory.Delete(temporary, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
        }
    }

    private static async Task<string> ReadTail(StreamReader reader)
    {
        var tail = new System.Text.StringBuilder(); var buffer = new char[2048]; int count;
        while ((count = await reader.ReadAsync(buffer, 0, buffer.Length)) > 0)
        {
            tail.Append(buffer, 0, count);
            if (tail.Length > 4096) tail.Remove(0, tail.Length - 4096);
        }
        return tail.ToString();
    }
}
