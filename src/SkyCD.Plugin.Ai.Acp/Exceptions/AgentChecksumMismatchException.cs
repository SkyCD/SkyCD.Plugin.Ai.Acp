namespace SkyCD.Plugin.Ai.Acp.Exceptions;

public sealed class AgentChecksumMismatchException() : DescriptionAgentException("the downloaded agent checksum did not match the expected SHA-256 digest");
