using System.Collections.Generic;

namespace SkyCD.Plugin.Ai.Acp.Models;

internal sealed record AcpConnectionCheck(bool SessionOpened, IReadOnlyList<AcpAuthenticationMethod> Methods, bool CanLogout = false, string? AuthState = null);
