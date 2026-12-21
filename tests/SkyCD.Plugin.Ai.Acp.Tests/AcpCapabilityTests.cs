using SkyCD.SDK.Database.PluginData;
using SkyCD.SDK.Localization;
using SkyCD.SDK.Networking;
using SkyCD.SDK.UI;
using SkyCD.Plugin.Ai.Acp.Models;
using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using SkyCD.Plugin.Ai.Acp.Exceptions;
using SkyCD.TestSupport;
using SkyCD.SDK.UI.Menu;
using SkyCD.UI.Localization;
using Xunit;

namespace SkyCD.Plugin.Ai.Acp.Tests;

public sealed class AcpCapabilityTests
{
    [Fact]
    public void ConstructorRequiresHttpClientAndSettingsStorage()
    {
        var storage = new FakeSettingsStorage();

        Assert.Throws<System.ArgumentNullException>("httpClient",
            () => new AcpPlugin(".", null!, storage));
        Assert.Throws<System.ArgumentNullException>("settingsStorage",
            () => new AcpPlugin(".", AcpPluginFixture.DefaultHttpClient, null!));
    }

    [Fact]
    public void DiscoverySeesOnePublicConstructor()
    {
        var constructor = Assert.Single(typeof(AcpPlugin).GetConstructors());
        Assert.Collection(constructor.GetParameters(),
            parameter => Assert.Equal(typeof(SkyCD.SDK.Database.PluginData.IPluginDatabaseService), parameter.ParameterType),
            parameter => Assert.Equal(typeof(Microsoft.Extensions.Logging.ILogger), parameter.ParameterType),
            parameter => Assert.Equal(typeof(IHttpClientService), parameter.ParameterType),
            parameter => Assert.Equal(typeof(SkyCD.Runtime.Environments.Management.IRuntimeManager), parameter.ParameterType),
            parameter => Assert.Equal(typeof(ITranslationService), parameter.ParameterType),
            parameter => Assert.Equal(typeof(IUserInterfaceService), parameter.ParameterType));
    }

    [Fact]
    public void RegistryFailureUsesTheLocalizedMessageAndKeepsItsCause()
    {
        using var workspace = new TestWorkspace();
        var directory = workspace.Root;
        var plugin = new AcpPlugin(directory,
            AcpPluginFixture.DefaultHttpClient, new FakeSettingsStorage(), translations: new LithuanianTranslations());
        var underlying = new IOException("Private I/O diagnostic.");
        var failure = new RegistryDownloadReadFailureException(underlying);

        Assert.Same(underlying, failure.InnerException);
        Assert.Equal("Nepavyko perskaityti atsisiunčiamo ACP registro.", plugin.DescribeFailure(failure));
        Assert.DoesNotContain(underlying.Message, plugin.DescribeFailure(failure));
    }

    [Theory]
    [InlineData("en")]
    [InlineData("lt")]
    public void RegistersCatalogsForAllConcreteAcpExceptions(string culture)
    {
        Assert.Single(typeof(AcpTranslations).GetConstructors());
        var registry = new RecordingRegistry();
        _ = new AcpTranslations(registry);

        var catalog = Assert.IsType<EmbeddedTranslationCatalog>(registry.Catalog);
        var yaml = Assert.IsType<string>(catalog.GetCatalog(culture));
        var exceptions = typeof(DescriptionAgentException).Assembly.GetTypes()
            .Where(type => !type.IsAbstract && (typeof(DescriptionAgentException).IsAssignableFrom(type) ||
                typeof(AcpRegistryException).IsAssignableFrom(type)));
        Assert.All(exceptions, type =>
        {
            var key = ExceptionTranslationKey.FromType(type);
            Assert.Contains($"{key[(key.LastIndexOf('.') + 1)..]}: ", yaml, StringComparison.Ordinal);
        });
    }

    [Fact]
    public void InstallerFailureUsesItsLocalLabelAndExitCode()
    {
        using var workspace = new TestWorkspace();
        var plugin = new AcpPlugin(workspace.Root,
            AcpPluginFixture.DefaultHttpClient, new FakeSettingsStorage(), translations: new LithuanianTranslations());
        var failure = new AgentInstallerExitFailureException("npm", 42);

        Assert.Equal("Diegimo programa „npm“ baigė darbą su kodu 42.", plugin.DescribeFailure(failure));
        Assert.Contains("npm exited with code 42", failure.Message, StringComparison.Ordinal);
        Assert.Equal(-32600,
            Assert.IsType<int>(Assert.Single(ExceptionTranslationKey.GetArguments(new AcpRequestFailureException("initialize", -32600)))));
    }

    [Fact]
    public void MissingConfigurationHasLocalizedSetupFailure()
    {
        using var workspace = new TestWorkspace();
        var plugin = new AcpPlugin(workspace.Root,
            AcpPluginFixture.DefaultHttpClient, new FakeSettingsStorage(), translations: new LithuanianTranslations());

        Assert.Equal("Prieš generuodami aprašus sukonfigūruokite ACP agentą.", plugin.DescribeFailure(new MissingDescriptionConfigurationException()));
    }

    private sealed class RecordingRegistry : ITranslationService
    {
        public System.Collections.Generic.IReadOnlyList<SkyCD.SDK.Localization.AutomaticTranslation.ConfiguredAutomaticTranslator>
            ConfiguredAutomaticTranslators => [];

        public System.Threading.Tasks.Task<string> DoAutomaticTranslatationAsync(string serviceId, string text,
            string? langFrom, string langTo, System.Threading.CancellationToken cancellationToken = default) =>
            throw new System.NotSupportedException();

        public EmbeddedTranslationCatalog? Catalog { get; private set; }

        public void RegisterCatalog(EmbeddedTranslationCatalog catalog) => Catalog = catalog;
    }

    private sealed class LithuanianTranslations : ITranslationService
    {
        public void RegisterCatalog(EmbeddedTranslationCatalog catalog) { }

        public System.Collections.Generic.IReadOnlyList<SkyCD.SDK.Localization.AutomaticTranslation.ConfiguredAutomaticTranslator>
            ConfiguredAutomaticTranslators => [];

        public System.Threading.Tasks.Task<string> DoAutomaticTranslatationAsync(string serviceId, string text,
            string? langFrom, string langTo, System.Threading.CancellationToken cancellationToken = default) =>
            throw new System.NotSupportedException();

        public IReadOnlyDictionary<string, string> GetTranslations() => new Dictionary<string, string>();

        public string Format(string key, params object[] arguments) => key switch
        {
            "exceptions.sky_cd.plugin.ai.acp.exceptions.registry_download_read_failure_exception" =>
                "Nepavyko perskaityti atsisiunčiamo ACP registro.",
            "exceptions.sky_cd.plugin.ai.acp.exceptions.agent_installer_exit_failure_exception" =>
                string.Format(CultureInfo.InvariantCulture, "Diegimo programa „{0}“ baigė darbą su kodu {1}.", arguments),
            "exceptions.sky_cd.plugin.ai.acp.exceptions.missing_description_configuration_exception" =>
                "Prieš generuodami aprašus sukonfigūruokite ACP agentą.",
            _ => key
        };
    }

    [Fact]
    public void ConfigurationPluginDoesNotContributeMenuItems()
    {
        Assert.False(typeof(IMenuPluginCapability).IsAssignableFrom(typeof(AcpPlugin)));
    }

    [Fact]
    public void ConfigurationPageJoinsTheArtificialIntelligenceGroup()
    {
        var descriptor = Assert.Single(AcpPluginFixture.Create(".").ConfigurationPages);

        Assert.Equal(LocalizationService.Current.Get(HostTextKeys.AiGroup), descriptor.Value.Group);
    }
}
