using SkyCD.Runtime.Environments.Providers.Python;
using SkyCD.Runtime.Environments.Providers.NodeJs;
using SkyCD.SDK.Attributes;

[assembly: PluginId("skycd.ai-description")]
[assembly: MinHostVersion("3.0.0")]
[assembly: SkyCD.Runtime.Environments.Attributes.RequiresRuntimeAttribute(typeof(NodeJsRuntimeProvider), "22.0")]
[assembly: SkyCD.Runtime.Environments.Attributes.RequiresRuntimeAttribute(typeof(PythonRuntimeProvider), "3.10")]
