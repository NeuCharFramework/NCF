using System.Text.Json;
using Senparc.Areas.Admin.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharPivotPublishedFunctionOutputSanitizerTests
{
    [TestMethod]
    public void Sanitize_RedactsSecretNamedFieldsAndBearerText()
    {
        var result = NeuCharPivotPublishedFunctionOutputSanitizer.Sanitize(new
        {
            title = "ok",
            apiKey = "never-return",
            nested = new { authorization = "Bearer abcdefghijklmnop" },
            text = "Bearer qwertyuiopasdfgh"
        });

        Assert.IsTrue(result.Success);
        using var json = JsonDocument.Parse(result.Json);
        Assert.AreEqual("[REDACTED]", json.RootElement.GetProperty("apiKey").GetString());
        Assert.AreEqual("[REDACTED]", json.RootElement.GetProperty("nested")
            .GetProperty("authorization").GetString());
        StringAssert.Contains(json.RootElement.GetProperty("text").GetString(), "[REDACTED]");
    }
}
