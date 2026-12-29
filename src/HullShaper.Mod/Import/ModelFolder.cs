using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using BrilliantSkies.Core.Constants;
using HullShaper.Core;

namespace HullShaper.Mod;

/// <summary>Folder in the game's user folder that players put model files in.</summary>
internal static class ModelFolder
{
    public static string FullPath => Get.PermanentPaths.RootDir().Append("Models/").ToString();

    public static IReadOnlyList<string> CreateAndList()
    {
        Directory.CreateDirectory(FullPath);
        return [.. Directory.GetFiles(FullPath)
            .Where(path => ModelFile.Extensions.Contains(Path.GetExtension(path).ToLowerInvariant()))
            .Select(path => Path.GetFileName(path))
            .OrderBy(name => name, StringComparer.OrdinalIgnoreCase)];
    }

    public static Outcome<Model> Read(string file, IProgress<double> progress, CancellationToken cancel)
    {
        string folder = Path.GetFullPath(FullPath);
        // A glTF file's other files are read only from beside it.
        byte[]? Sibling(string name)
        {
            string full = Path.GetFullPath(Path.Combine(folder, name));
            return Path.GetDirectoryName(full) == Path.GetDirectoryName(Path.Combine(folder, file)) && File.Exists(full) ? File.ReadAllBytes(full) : null;
        }
        try
        {
            return ModelFile.Read(file, File.ReadAllBytes(Path.Combine(folder, file)), Sibling, progress, cancel);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return new Refusal($"Can't read the file: {e.Message}");
        }
    }
}
