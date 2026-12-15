namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class RegistryDownloadTooLargeException() : AcpRegistryException("download exceeds the 8 MiB limit");
