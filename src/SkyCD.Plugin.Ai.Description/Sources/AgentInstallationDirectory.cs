using System;
using System.IO;
using SkyCD.Plugin.Ai.Description.Exceptions;

namespace SkyCD.Plugin.Ai.Description.Sources;

internal static class AgentInstallationDirectory
{
    internal static void TryDeleteInstallDirectory(string directory)
    {
        try
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // An existing agent process can still hold files from the retired installation.
        }
    }

    internal static string SafeChildPath(string root, string relative)
    {
        if (Path.IsPathRooted(relative) || relative.Contains(':'))
            throw new AbsoluteAgentArchivePathException();
        var path = Path.GetFullPath(relative.Replace('\\', '/'), root);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (!path.StartsWith(root + Path.DirectorySeparatorChar, comparison))
            throw new AgentArchivePathEscapesInstallFolderException();
        return path;
    }
}
