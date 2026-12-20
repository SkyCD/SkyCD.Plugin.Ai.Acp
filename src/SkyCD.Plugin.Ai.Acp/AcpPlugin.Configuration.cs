using SkyCD.Plugin.Ai.Acp.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Controls;
using SkyCD.Plugin.Ai.Acp.Views;
using SkyCD.SDK.Capabilities.Configuration;
using SkyCD.UI.Localization;
using SkyCD.SDK.Services;

namespace SkyCD.Plugin.Ai.Acp;

public sealed partial class AcpPlugin
{
    /// <summary>Configuration page that selects and manages the ACP agent.</summary>
    public const string AgentsConfigurationId = "acp";

    internal async Task<AcpConnectionCheck> CheckAgentConnectionAsync(
        AcpAgentChoice agent, string? methodId, CancellationToken cancellationToken)
    {
        var options = CreateConnectionOptions(agent, methodId);
        var check = await service.CheckConnectionAsync(
            await WithPreferredNodeAsync(options, cancellationToken), cancellationToken);
        if (discoverVariants && check.SessionOpened && ReadConfiguredOptions() is { } configured
            && SameExecutable(configured.Executable, options.Executable) && configured.Arguments.SequenceEqual(options.Arguments))
        {
            QueueVariantDiscovery(configured);
        }

        return check;
    }

    internal async Task<bool> LogoutAgentAsync(Models.AcpAgentChoice agent, CancellationToken cancellationToken)
        => await service.LogoutAsync(
            await WithPreferredNodeAsync(CreateConnectionOptions(agent, null), cancellationToken), cancellationToken);

    internal bool CanOpenLoginTerminal(Models.AcpAgentChoice agent)
        => agent.Executable is { } executable && Sources.AcpLoginTerminal.IsAvailable(executable);

    internal async Task<bool> OpenLoginTerminalAsync(Models.AcpAgentChoice agent, Models.AcpAuthenticationMethod method,
        CancellationToken cancellationToken)
        => await Sources.AcpLoginTerminal.RunAsync(
            await WithPreferredNodeAsync(CreateConnectionOptions(agent, null), cancellationToken), method, cancellationToken);

    private Models.DescriptionAgentOptions CreateConnectionOptions(Models.AcpAgentChoice agent, string? methodId)
    {
        var executable = agent.Executable ?? throw new Exceptions.AcpExecutableNotSelectedException();
        var configured = ReadAgentSettings();
        var options = SameExecutable(executable, configured.Executable) && agent.Arguments.SequenceEqual(configured.Arguments)
            ? configured
            : new Models.DescriptionAgentOptions { Executable = executable, Arguments = agent.Arguments };
        return options with
        {
            Enabled = true,
            AuthMethodId = methodId,
            TimeoutSeconds = methodId is null ? options.TimeoutSeconds : 300
        };
    }

    internal string LoginText(string key, string fallback)
    {
        var text = translations?.Get(key);
        return string.IsNullOrWhiteSpace(text) || text == key ? fallback : text;
    }

    public IReadOnlyDictionary<string, IPluginConfigurationPage> ConfigurationPages { get; }

    private sealed class OptionsPage(AcpPlugin plugin, IUserInterfaceService? userInterface) : IPluginConfigurationPage
    {
        public string Title => LocalizationService.Current.Get(HostTextKeys.AcpAgents);
        public string Group => LocalizationService.Current.Get(HostTextKeys.AiGroup);
        public int Order => -20;
        public Task OpenAsync(CancellationToken cancellationToken = default) =>
            userInterface?.AvailableConfigurationPages.TryGetValue($"plugin:skycd.ai-description/{AgentsConfigurationId}", out var page) == true
                ? page.OpenAsync(cancellationToken) : Task.CompletedTask;
        public Task<IPluginConfigurationPageInstance> CreatePageAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult<IPluginConfigurationPageInstance>(new Instance(new AcpAgentsPageViewModel(plugin)));
        }
    }

    private sealed class Instance(AcpAgentsPageViewModel viewModel) : IPluginConfigurationPageInstance
    {
        private AcpAgentsView? view;
        public object Content => view ??= new AcpAgentsView(viewModel);
        public bool IsChanged => viewModel.IsChanged;
        public Task<bool> ValidateAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.FromResult(viewModel.Validate());
        }
        public Task CommitAsync(CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            viewModel.Commit();
            return Task.CompletedTask;
        }
        public void Dispose() => viewModel.Dispose();
    }
}
