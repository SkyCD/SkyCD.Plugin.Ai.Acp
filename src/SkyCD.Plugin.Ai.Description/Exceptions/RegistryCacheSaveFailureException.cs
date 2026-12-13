using System;

namespace SkyCD.Plugin.Ai.Description.Exceptions;

public sealed class RegistryCacheSaveFailureException(Exception innerException)
    : AcpRegistryException("the registry could not be saved to the application database", innerException);
