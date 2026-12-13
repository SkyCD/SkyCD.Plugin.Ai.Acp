using System;

namespace SkyCD.Plugin.Ai.Description.Exceptions;

public sealed class RegistryCacheReadFailureException(Exception? innerException = null)
    : AcpRegistryException("the cached registry could not be read", innerException);
