using System;

namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public abstract class AcpRegistryException(string reason, Exception? innerException)
    : InvalidOperationException($"ACP registry unavailable: {reason}", innerException)
{
    protected AcpRegistryException(string reason) : this(reason, null)
    {
    }
}
