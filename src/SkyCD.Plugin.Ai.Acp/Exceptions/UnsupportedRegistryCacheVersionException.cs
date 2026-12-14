namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class UnsupportedRegistryCacheVersionException() : AcpRegistryException("the cached registry has an unsupported format version");
