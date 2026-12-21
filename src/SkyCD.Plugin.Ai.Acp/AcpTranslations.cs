using SkyCD.SDK.Localization;
using System;
using SkyCD.SDK.Plugins;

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
