using ModelContextProtocol.Protocol;

namespace ProjectV.Modules.XModule.Tests;

public class XModuleToolsTests
{
    [Fact]
    public void Status_says_that_the_module_works()
    {
        var result = new XModuleTools().Status();
        Assert.Contains("works", ((TextContentBlock)result.Content[0]).Text);
    }
}
