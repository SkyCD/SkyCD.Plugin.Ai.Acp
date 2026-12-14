using System;

namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class RegistryCacheReadFailureException(Exception? innerException = null)
    : AcpRegistryException("the cached registry could not be read", innerException);
