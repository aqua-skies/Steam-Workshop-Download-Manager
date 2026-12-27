using System.Collections.Concurrent;

namespace Swdm2.Downloads.Providers;

internal static class ContentPublicationLocks
{
    private static readonly ConcurrentDictionary<string, SemaphoreSlim> Locks = new(
        OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
    public static SemaphoreSlim ForDestination(string path)
        => Locks.GetOrAdd(Path.TrimEndingDirectorySeparator(Path.GetFullPath(path)), _ => new SemaphoreSlim(1, 1));
}
