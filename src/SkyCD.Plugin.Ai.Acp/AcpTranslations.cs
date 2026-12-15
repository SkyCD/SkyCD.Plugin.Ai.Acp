using SkyCD.SDK.Services;
using System;
using SkyCD.SDK.Capabilities;
using SkyCD.SDK.Localization;

namespace SkyCD.Plugin.Ai.Acp;

public sealed class AcpTranslations : IPluginCapability
{
    public AcpTranslations(ITranslationService registry)
    {
        ArgumentNullException.ThrowIfNull(registry);
        registry.RegisterCatalog(new EmbeddedTranslationCatalog(typeof(AcpTranslations).Assembly,
            "SkyCD.Plugin.Ai.Acp.Translations."));
    }
}
