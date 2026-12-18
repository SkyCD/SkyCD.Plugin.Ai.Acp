[![License](https://img.shields.io/github/license/SkyCD/SkyCD.Plugin.Ai.Acp?style=flat-square)](LICENSE)
[![Latest release](https://img.shields.io/github/v/release/SkyCD/SkyCD.Plugin.Ai.Acp?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Ai.Acp/releases)
[![Build status](https://img.shields.io/github/actions/workflow/status/SkyCD/SkyCD.Plugin.Ai.Acp/plugin-tests.yml?branch=main&style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Ai.Acp/actions/workflows/plugin-tests.yml?branch=main)
[![Downloads](https://img.shields.io/github/downloads/SkyCD/SkyCD.Plugin.Ai.Acp/total?style=flat-square)](https://github.com/SkyCD/SkyCD.Plugin.Ai.Acp/releases)
[![SkyCD v3.0+](https://img.shields.io/badge/SkyCD-v3.0%2B-blue?style=flat-square)](https://github.com/SkyCD/SkyCD/releases)

# ACP AI Provider

Lets SkyCD use an AI coding agent that you choose as the brain behind its AI features. Once an
agent is installed and signed in, SkyCD asks it for automatic media descriptions, translations and
content filtering instead of a built-in cloud service. You pick the agent from a list of popular
command-line agents, and SkyCD handles installing it, signing it in and keeping it up to date.

![The SkyCD Options page listing available AI agents with Install and Locate buttons](.github/images/SkyCD.Plugin.Ai.Acp-options.png)

## Installation

### From the SkyCD marketplace (recommended)

1. Open SkyCD and go to **Options → Plugins**.
2. Search for "ACP AI Provider" in the marketplace and choose **Install**.
3. SkyCD activates the plugin; restart is not required.

### Manual installation

1. Download `SkyCD.Plugin.Ai.Acp.<version>.nupkg` from the
   [releases page](https://github.com/SkyCD/SkyCD.Plugin.Ai.Acp/releases).
2. The package is a ZIP file: extract it and copy the plugin files from `lib/net10.0` into a new
   folder under your SkyCD plugin folder (set under **Options → Plugins → Plugin folder**).
3. In **Options → Plugins**, rescan the plugin folder if SkyCD does not pick the plugin up.

Versions are also published to the SkyCD GitHub Packages feed; the marketplace and the releases page
stay in sync.

## Usage

1. Open **Options → Runtimes** and choose the Node.js (for npm agents) or Python with uv (for PyPI
   agents) installation SkyCD should use. SkyCD supplies these runtimes; installing an agent or
   downloading a missing runtime needs internet access.
2. Open **Options → Artificial Intelligence (AI) → ACP agents**. The list shows the agents known to
   the agent registry, for example *Codex*, *Claude Agent* or *Google Antigravity*. Type in the
   search box to narrow it down.
3. Click **Install** on the agent you want. SkyCD downloads it into its own folder and the card moves
   to the installed section.
4. Click **Login** on that card, pick a sign-in method if the agent offers several, and click
   **Sign in**. The button reads **Signed in** when the agent is ready. For Google Antigravity,
   **Continue with Google** opens the agent's browser sign-in.
5. Click **Use** on the card and then **Save**. SkyCD checks that the agent can start a session, and
   from then on AI Media Descriptions, Translation and AI Content Filtering run through it.

## Configuration

The plugin adds one Options page, **ACP agents**, under **Artificial Intelligence (AI)**:

- **Search box**: filters agents by name and description as you type.
- **Installed agents**: cards for agents already on this computer, each showing the agent icon,
  name, description and version, plus **Use** (marks it as the active agent and turns generation on),
  **Login** (checks sign-in, signs in, or signs out), **Update** when a newer registry version exists
  and **Uninstall** to remove a SkyCD-managed copy.
- **Available in the registry**: cards for agents that are not installed yet, with **Install** and,
  when the registry knows the agent's executable name, **Locate** to point SkyCD at a native
  installation you already have instead of downloading another copy.
- **Save** keeps your choice; without **Use** the previously selected agent stays active and AI
  generation keeps its current setting.

There are no extra fields to fill in: language, prompts and limits stay with the SkyCD features that
ask the agent for text.

## License

[MIT](LICENSE). Bundled dependencies retain their own licenses:

- [SharpCompress](third-party-licenses/SharpCompress) (MIT)
- [ShihaoShen.Acp](third-party-licenses/ShihaoShen.Acp) (MIT)

## Contributing

- Report bugs and request features through [GitHub Issues](https://github.com/SkyCD/SkyCD.Plugin.Ai.Acp/issues).
- To fix a bug or add a feature, fork the repository and open a pull request against `main`.
- Development setup: the current .NET SDK; check out [SkyCD](https://github.com/SkyCD/SkyCD) at `main`
  under `.host/SkyCD` (or point the MSBuild property `SkyCDHostRoot` at that checkout);
  restore requires access to the SkyCD GitHub Packages feed.
- Build and test: `dotnet build SkyCD.Plugin.Ai.Acp.slnx -c Release` and `dotnet test SkyCD.Plugin.Ai.Acp.slnx -c Release --no-build`.