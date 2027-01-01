using System.ComponentModel;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;
using ProjectV.ModuleSdk;

namespace ProjectV.Modules.XModule;

/// <summary>
/// Each tool has the same name here and in module.json, where its risk is set.
/// The model chooses tools by their descriptions, so say what a tool does and when to use it.
/// </summary>
[McpServerToolType]
public sealed class XModuleTools
{
    [McpServerTool(Name = "xmodule_status"), Description("Tells whether the xmodule module works.")]
    public CallToolResult Status() => ToolResult.Success("The module works.");
}
