namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class RegistryCacheTooLargeException() : AcpRegistryException("the cached registry exceeds the 8 MiB limit");
