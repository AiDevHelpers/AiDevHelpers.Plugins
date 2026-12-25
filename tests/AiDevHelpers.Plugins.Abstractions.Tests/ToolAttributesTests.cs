using System.Reflection;
using Xunit;

namespace AiDevHelpers.Plugins.Tests;

public class ToolAttributesTests
{
    [Fact]
    public void DangerLevelNumbersAreFixed()
    {
        Assert.Equal(0, (int)DangerLevel.None);
        Assert.Equal(1, (int)DangerLevel.Low);
        Assert.Equal(2, (int)DangerLevel.High);
        Assert.Equal(3, (int)DangerLevel.Critical);
    }

    [Fact]
    public void DangerousToolDefaultsToHigh()
    {
        Assert.Equal(DangerLevel.High, new DangerousToolAttribute().Level);
        Assert.Equal(DangerLevel.Critical, new DangerousToolAttribute(DangerLevel.Critical).Level);
    }

    [Fact]
    public void ToolCategoryKeepsItsName() => Assert.Equal("files", new ToolCategoryAttribute("files").Name);

    [Fact]
    public void AbstractionsReferenceNothingOfOurs()
    {
        var assembly = typeof(SafeToolAttribute).Assembly;
        var ours = assembly.GetReferencedAssemblies()
            .Select(a => a.Name!)
            .Where(n => n.StartsWith("AiDevHelpers", StringComparison.Ordinal) && n != assembly.GetName().Name);
        Assert.Empty(ours);
    }
}
