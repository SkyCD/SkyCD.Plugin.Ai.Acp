using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using SkyCD.Plugin.Ai.Description.Exceptions;

namespace SkyCD.Plugin.Ai.Description.AgentInstallers;

internal static class InstallerProcess
{
    internal static async Task RunAsync(ProcessStartInfo start, string installer, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var process = Process.Start(start) ?? throw new AgentInstallerStartFailureException(installer);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        deadline.CancelAfter(TimeSpan.FromMinutes(5));
        try
        {
            await process.WaitForExitAsync(deadline.Token);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
            await process.WaitForExitAsync(CancellationToken.None);
            throw;
        }
        if (process.ExitCode != 0) throw new AgentInstallerExitFailureException(installer, process.ExitCode);
    }
}
