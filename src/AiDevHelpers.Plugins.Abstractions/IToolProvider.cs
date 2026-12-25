namespace AiDevHelpers.Plugins;

/// <summary>The required companion to <see cref="IMcpPlugin"/>: one <see cref="ToolDescriptor"/> per registered tool, possibly none.</summary>
public interface IToolProvider
{
    /// <summary>The descriptors; the host refuses a plugin whose registered tools and descriptors differ.</summary>
    IReadOnlyList<ToolDescriptor> GetTools();
}
