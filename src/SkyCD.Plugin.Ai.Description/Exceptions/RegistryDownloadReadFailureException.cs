using System;

namespace SkyCD.Plugin.Ai.Description.Exceptions;

public sealed class RegistryDownloadReadFailureException(Exception innerException)
    : AcpRegistryException("the registry download could not be read", innerException);
