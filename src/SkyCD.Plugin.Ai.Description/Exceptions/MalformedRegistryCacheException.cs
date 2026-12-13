namespace SkyCD.Plugin.Ai.Description.Exceptions;

public sealed class MalformedRegistryCacheException() : AcpRegistryException("the cached registry is not valid JSON");
