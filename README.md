# Agent Description Generation

Install **Agent Description Generation** from the SkyCD Marketplace.

SkyCD supplies Node.js and npm for npm agents and Python and uv for PyPI agents. Choose the
runtime installations in **Options → Runtimes**. The plugin installs each agent into its own directory.
Installing an agent or downloading a missing runtime requires internet access.

In SkyCD, open **Options → ACP agents** and click **Login** on an installed agent.
If the agent needs sign-in, choose a supported method and click **Sign in**.
For Google Antigravity, **Continue with Google** opens the agent’s browser sign-in.
SkyCD checks that the agent can start a session. Use **Use** and **Save** to make it your active agent.

Build with .NET 10 and SkyCD `main` checked out at .host/SkyCD. Run dotnet test -c Release.
