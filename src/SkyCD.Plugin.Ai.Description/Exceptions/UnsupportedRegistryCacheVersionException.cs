namespace SkyCD.Plugin.Ai.Description.Exceptions;

public sealed class UnsupportedRegistryCacheVersionException() : AcpRegistryException("the cached registry has an unsupported format version");
