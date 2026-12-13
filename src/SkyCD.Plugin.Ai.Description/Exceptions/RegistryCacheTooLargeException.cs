namespace SkyCD.Plugin.Ai.Description.Exceptions;

public sealed class RegistryCacheTooLargeException() : AcpRegistryException("the cached registry exceeds the 8 MiB limit");
