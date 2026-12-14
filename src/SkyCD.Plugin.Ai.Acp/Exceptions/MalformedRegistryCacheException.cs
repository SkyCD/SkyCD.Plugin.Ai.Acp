namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class MalformedRegistryCacheException() : AcpRegistryException("the cached registry is not valid JSON");
