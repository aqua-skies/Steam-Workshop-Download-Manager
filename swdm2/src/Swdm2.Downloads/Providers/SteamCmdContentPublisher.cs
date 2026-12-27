namespace Swdm2.Downloads.Providers;

/// <summary>Publishes only the caller-computed native staged item, preserving the installed version until validation succeeds.</summary>
public static class SteamCmdContentPublisher
{
    public static void Publish(string expectedStagedItemDirectory, string destinationDirectory)
        => Publish(expectedStagedItemDirectory, destinationDirectory, Directory.Move);

    internal static void Publish(string expectedStagedItemDirectory, string destinationDirectory,
        Action<string, string> moveDirectory)
    {
        var source = Normalize(expectedStagedItemDirectory);
        var destination = Normalize(destinationDirectory);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (IsWithin(source, destination, comparison) || IsWithin(destination, source, comparison))
            throw new IOException("Staged and installed item paths must be separate and cannot contain each other.");
        if (!string.Equals(Path.GetPathRoot(source), Path.GetPathRoot(destination), comparison))
            throw new IOException("Atomic publication requires staging and destination on the same volume.");
        // A known native staging root is required; never accept an arbitrary stdout path.
        var stagingRoot = FindStagingRoot(source);
        if (stagingRoot is null || IsWithin(destination, stagingRoot, comparison))
            throw new IOException("Source must be inside isolated .swdm-staging and destination outside it.");
        RejectReparseAncestors(source);
        RejectReparseAncestors(destination);
        if (!Directory.Exists(source)) throw new DirectoryNotFoundException("Staged item directory is missing.");
        if (File.Exists(destination)) throw new IOException("The installed item destination is a file.");
        if (!HasPositiveContent(source)) throw new InvalidDataException("Staged item contains no positive-size content.");
        var parent = Path.GetDirectoryName(destination) ?? throw new IOException("Destination has no parent directory.");
        Directory.CreateDirectory(parent);
        var backup = destination + ".swdm-backup-" + Guid.NewGuid().ToString("N");
        var backedUp = false;
        if (Directory.Exists(destination))
        {
            moveDirectory(destination, backup);
            backedUp = true;
        }
        try
        {
            moveDirectory(source, destination);
        }
        catch (Exception publishError) when (publishError is IOException or UnauthorizedAccessException)
        {
            if (backedUp)
            {
                try { moveDirectory(backup, destination); }
                catch (Exception rollbackError) when (rollbackError is IOException or UnauthorizedAccessException)
                {
                    throw new IOException("Publication and rollback failed; the previous version is retained in its backup directory.",
                        new AggregateException(publishError, rollbackError));
                }
            }
            throw;
        }
        if (backedUp)
        {
            // Publication has committed. A locked backup is recoverable debris, not a failed install.
            try { Directory.Delete(backup, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }

    private static string Normalize(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path)) throw new IOException("Publication paths must be absolute.");
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        if (full == Path.GetPathRoot(full)) throw new IOException("A volume root cannot be an item directory.");
        return full;
    }

    private static bool IsWithin(string path, string root, StringComparison comparison)
        => string.Equals(path, root, comparison) || path.StartsWith(root + Path.DirectorySeparatorChar, comparison);

    private static string? FindStagingRoot(string source)
    {
        for (var directory = Directory.GetParent(source); directory is not null; directory = directory.Parent)
            if (string.Equals(directory.Name, ".swdm-staging", StringComparison.OrdinalIgnoreCase)) return directory.FullName;
        return null;
    }

    private static void RejectReparseAncestors(string path)
    {
        for (DirectoryInfo? directory = new DirectoryInfo(path); directory is not null; directory = directory.Parent)
            if (directory.Exists && (directory.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Publication paths cannot traverse a symbolic link or junction.");
    }

    private static bool HasPositiveContent(string source)
    {
        var pending = new Stack<string>();
        pending.Push(source);
        var hasContent = false;
        while (pending.TryPop(out var directory))
        {
            foreach (var entry in Directory.EnumerateFileSystemEntries(directory))
            {
                var attributes = File.GetAttributes(entry);
                if ((attributes & FileAttributes.ReparsePoint) != 0)
                    throw new IOException("Staged content cannot escape through symbolic links or junctions.");
                if ((attributes & FileAttributes.Directory) != 0) pending.Push(entry);
                else if (Path.GetFileName(entry) != Swdm2.Core.Domain.InstalledModBaseline.FileName
                    && new FileInfo(entry).Length > 0) hasContent = true;
            }
        }
        return hasContent;
    }
}
