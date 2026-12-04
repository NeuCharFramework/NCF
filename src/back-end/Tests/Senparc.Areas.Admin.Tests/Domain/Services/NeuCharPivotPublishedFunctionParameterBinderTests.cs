using System.Text.Json;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Ncf.Shared.Abstractions.Pivot;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharPivotPublishedFunctionParameterBinderTests
{
    [TestMethod]
    public void Bind_UsesOnlyDeclaredTenantUserAndPageParameterValues()
    {
        var node = PivotPageNode.FunctionNode(
            "orders",
            "module",
            "orders.list",
            PivotPageScope.Tenant,
            new Dictionary<string, PivotPageValueBinding>
            {
                ["tenantId"] = PivotPageValueBinding.CurrentTenantId(),
                ["userId"] = PivotPageValueBinding.CurrentUserId(),
                ["status"] = PivotPageValueBinding.PageParameter("status")
            });

        using var input = JsonDocument.Parse("""{"status":"open"}""");
        var result = NeuCharPivotPublishedFunctionParameterBinder.Bind(
            node, 11, 42, input.RootElement);

        Assert.IsTrue(result.Success);
        using var bound = JsonDocument.Parse(result.ParametersJson);
        Assert.AreEqual(11, bound.RootElement.GetProperty("tenantId").GetInt32());
        Assert.AreEqual(42, bound.RootElement.GetProperty("userId").GetInt32());
        Assert.AreEqual("open", bound.RootElement.GetProperty("status").GetString());
    }

    [TestMethod]
    public void Bind_RejectsUndeclaredAndOwnerBindings()
    {
        var node = PivotPageNode.FunctionNode(
            "orders",
            "module",
            "orders.list",
            PivotPageScope.Tenant,
            new Dictionary<string, PivotPageValueBinding>
            {
                ["ownerId"] = PivotPageValueBinding.CurrentOwnerId()
            });
        using var input = JsonDocument.Parse("{}");

        var result = NeuCharPivotPublishedFunctionParameterBinder.Bind(
            node, 11, 42, input.RootElement);

        Assert.IsFalse(result.Success);
        Assert.AreEqual("owner-binding-forbidden", result.Code);
    }

    [TestMethod]
    public void Bind_RejectsExtraRequestProperties()
    {
        var node = PivotPageNode.FunctionNode(
            "orders",
            "module",
            "orders.list",
            PivotPageScope.Tenant,
            new Dictionary<string, PivotPageValueBinding>
            {
                ["status"] = PivotPageValueBinding.PageParameter("status")
            });
        using var input = JsonDocument.Parse("""{"status":"open","isAdmin":true}""");

        var result = NeuCharPivotPublishedFunctionParameterBinder.Bind(
            node, 11, 42, input.RootElement);

        Assert.IsFalse(result.Success);
        Assert.AreEqual("undeclared-parameter", result.Code);
    }
}
