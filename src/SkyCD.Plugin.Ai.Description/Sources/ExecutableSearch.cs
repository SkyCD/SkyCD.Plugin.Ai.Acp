using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SkyCD.Plugin.Ai.Description.Sources;

internal static class ExecutableSearch
{
    internal static string? GetNodePathOverride(string executable) =>
        string.Equals(Path.GetFileNameWithoutExtension(executable), "node", StringComparison.OrdinalIgnoreCase) &&
        Path.GetDirectoryName(executable) is { Length: > 0 } directory
            ? directory + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH")
            : null;

    internal static string[] SystemSearchDirectories() => (System.Environment.GetEnvironmentVariable("PATH") ?? string.Empty)
        .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(Path.IsPathFullyQualified).ToArray();

    internal static string? FindExecutable(string? command, IEnumerable<string> searchDirectories)
    {
        if (command is null) return null;
        if (command.StartsWith("./", StringComparison.Ordinal) || command.StartsWith(".\\", StringComparison.Ordinal))
            command = command[2..];
        if (command.Length == 0 || command is "." or ".." || command.IndexOfAny(['/', '\\', ':']) >= 0 ||
            command.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return null;
        if (OperatingSystem.IsWindows())
        {
            if (!Path.HasExtension(command)) command += ".exe";
            if (!command.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
        }

        foreach (var directory in searchDirectories)
        {
            var candidate = Path.Combine(directory, command);
            if (File.Exists(candidate) && IsExecutable(candidate))
                return candidate;
        }

        return null;
    }

    internal static bool IsExecutable(string path)
    {
        if (OperatingSystem.IsWindows()) return path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase);
        try
        {
            return (File.GetUnixFileMode(path) &
                (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
