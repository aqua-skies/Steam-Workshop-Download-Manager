using System.IO;

namespace Swdm2.UiTests;

internal static class TestProjectPaths
{
    // Output paths may omit the target-framework subfolder during an isolated build.
    internal static string AppSource { get; } = FindAppSource();

    private static string FindAppSource()
    {
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        for (var directory = new DirectoryInfo(start); directory is not null; directory = directory.Parent)
        foreach (var relative in new[] { Path.Combine("src", "Swdm2.App"), Path.Combine("swdm2", "src", "Swdm2.App") })
        {
            var candidate = Path.Combine(directory.FullName, relative);
            if (File.Exists(Path.Combine(candidate, "Swdm2.App.csproj"))) return candidate;
        }
        throw new DirectoryNotFoundException("Cannot locate Swdm2.App production sources for validation.");
    }
}
