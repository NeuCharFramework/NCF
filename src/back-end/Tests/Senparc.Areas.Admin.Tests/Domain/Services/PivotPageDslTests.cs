using Senparc.Ncf.Shared.Abstractions.Pivot;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class PivotPageDslTests
{
    [TestMethod]
    public void Validator_AcceptsTenantScopedAllowedFunctionAndDeclaredParameter()
    {
        var definition = PivotPageDefinition.Create(
            pageKey: "orders",
            title: "Orders",
            tenantId: 11,
            ownerId: 42,
            parameters: new[] { "orderId" },
            nodes: new[]
            {
                PivotPageNode.Container(
                    "root",
                    PivotPageNodeType.Stack,
                    new[]
                    {
                        PivotPageNode.TextNode("title", "Orders"),
                        PivotPageNode.FunctionNode(
                            "detail",
                            "module.orders",
                            "orders.detail",
                            PivotPageScope.Tenant | PivotPageScope.Owner,
                            new Dictionary<string, PivotPageValueBinding>
                            {
                                ["id"] = PivotPageValueBinding.PageParameter("orderId")
                            })
                    })
            });

        var result = PivotPageDefinitionValidator.Validate(
            definition,
            currentTenantId: 11,
            currentOwnerId: 42,
            allowedFunctions: new[] { "module.orders|orders.detail" });

        Assert.IsTrue(result.IsValid);
    }

    [TestMethod]
    public void Validator_RejectsTenantOwnerMismatchUnknownFunctionAndMarkup()
    {
        var definition = PivotPageDefinition.Create(
            pageKey: "unsafe",
            title: "Unsafe",
            tenantId: 12,
            ownerId: 99,
            parameters: Array.Empty<string>(),
            nodes: new[]
            {
                PivotPageNode.TextNode("markup", "<script>alert(1)</script>"),
                PivotPageNode.FunctionNode(
                    "unknown",
                    "module.secret",
                    "secret.execute",
                    PivotPageScope.Owner)
            });

        var result = PivotPageDefinitionValidator.Validate(
            definition,
            currentTenantId: 11,
            currentOwnerId: 42,
            allowedFunctions: Array.Empty<string>());

        CollectionAssert.AreEquivalent(
            new[]
            {
                "page.tenant.mismatch",
                "page.owner.mismatch",
                "text.markup.denied",
                "function.not.allowed",
                "function.tenant.scope.required"
            },
            result.Errors.Select(error => error.Code).ToArray());
    }

    [TestMethod]
    public void Validator_RejectsUndeclaredPageParameter()
    {
        var definition = PivotPageDefinition.Create(
            pageKey: "orders",
            title: "Orders",
            tenantId: 11,
            ownerId: 42,
            parameters: new[] { "known" },
            nodes: new[]
            {
                PivotPageNode.FunctionNode(
                    "detail",
                    "module.orders",
                    "orders.detail",
                    PivotPageScope.Tenant,
                    new Dictionary<string, PivotPageValueBinding>
                    {
                        ["id"] = PivotPageValueBinding.PageParameter("unknown")
                    })
            });

        var result = PivotPageDefinitionValidator.Validate(
            definition,
            currentTenantId: 11,
            currentOwnerId: 42,
            allowedFunctions: new[] { "module.orders|orders.detail" });

        Assert.IsFalse(result.IsValid);
        CollectionAssert.Contains(
            result.Errors.Select(error => error.Code).ToArray(),
            "binding.parameter.denied");
    }

    [TestMethod]
    public void Validator_RequiresExplicitObjectIdBindingForObjectScope()
    {
        var definition = PivotPageDefinition.Create(
            pageKey: "orders",
            title: "Orders",
            tenantId: 11,
            ownerId: 42,
            parameters: new[] { "objectId" },
            nodes: new[]
            {
                PivotPageNode.FunctionNode(
                    "detail",
                    "module.orders",
                    "orders.detail",
                    PivotPageScope.Tenant | PivotPageScope.Object)
            });

        var result = PivotPageDefinitionValidator.Validate(
            definition,
            currentTenantId: 11,
            currentOwnerId: 42,
            allowedFunctions: new[] { "module.orders|orders.detail" });

        Assert.IsFalse(result.IsValid);
        CollectionAssert.Contains(
            result.Errors.Select(error => error.Code).ToArray(),
            "function.object.binding.required");
    }

    [TestMethod]
    public void JsonCodec_BindsServerScopeAndParsesOnlySupportedNodes()
    {
        var json = """
        {
          "pageKey": "orders",
          "title": "Orders",
          "tenantId": 11,
          "ownerId": 42,
          "parameters": ["orderId"],
          "nodes": [
            {
              "id": "detail",
              "type": "Function",
              "moduleUid": "module.orders",
              "functionKey": "orders.detail",
              "requiredScope": ["Tenant", "Owner"],
              "bindings": {
                "id": { "source": "PageParameter", "value": "orderId" }
              }
            }
          ]
        }
        """;

        var parsed = PivotPageDefinitionJsonCodec.Parse(json, tenantId: 11, ownerId: 42);

        Assert.IsTrue(parsed.IsValid);
        Assert.AreEqual(11, parsed.Definition!.TenantId);
        Assert.AreEqual(42, parsed.Definition.OwnerId);
        Assert.AreEqual(PivotPageNodeType.Function, parsed.Definition.Nodes[0].Type);
    }

    [TestMethod]
    public void JsonCodec_RejectsClientScopeMismatchAndUnknownBindingSource()
    {
        var json = """
        {
          "pageKey": "orders",
          "title": "Orders",
          "tenantId": 99,
          "ownerId": 42,
          "nodes": [
            {
              "id": "detail",
              "type": "Function",
              "moduleUid": "module.orders",
              "functionKey": "orders.detail",
              "bindings": {
                "id": { "source": "Expression", "value": "tenantId" }
              }
            }
          ]
        }
        """;

        var parsed = PivotPageDefinitionJsonCodec.Parse(json, tenantId: 11, ownerId: 42);

        Assert.IsFalse(parsed.IsValid);
        CollectionAssert.Contains(
            parsed.Errors.Select(error => error.Code).ToArray(),
            "page.scope.mismatch");
        CollectionAssert.Contains(
            parsed.Errors.Select(error => error.Code).ToArray(),
            "binding.source.denied");
    }
}
