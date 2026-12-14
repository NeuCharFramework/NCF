using Senparc.Xncf.MCP.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class McpEndpointUrlPolicyTests
{
    [TestMethod]
    public async Task ProductionPolicy_RejectsLoopbackPrivateAndMetadataAddresses()
    {
        var policy = new McpEndpointUrlPolicy();

        Assert.IsFalse((await policy.ValidateAsync("http://localhost:5080/mcp")).Allowed);
        Assert.IsFalse((await policy.ValidateAsync("http://127.0.0.1:5080/mcp")).Allowed);
        Assert.IsFalse((await policy.ValidateAsync("http://169.254.169.254/latest/meta-data")).Allowed);
        Assert.IsFalse((await policy.ValidateAsync("http://10.0.0.1/mcp")).Allowed);
    }

    [TestMethod]
    public void SyntaxPolicy_RejectsEmbeddedCredentials()
    {
        var policy = new McpEndpointUrlPolicy();

        var result = policy.ValidateSyntax("https://user:password@example.com/mcp");

        Assert.IsFalse(result.Allowed);
        StringAssert.Contains(result.ErrorMessage, "MCP");
    }

    [TestMethod]
    public void DevelopmentPolicy_CanExplicitlyAllowLoopback()
    {
        var policy = new McpEndpointUrlPolicy(new McpEndpointUrlPolicyOptions
        {
            AllowLoopback = true
        });

        var result = policy.ValidateSyntax("http://127.0.0.1:5080/mcp");

        Assert.IsTrue(result.Allowed);
    }
}
