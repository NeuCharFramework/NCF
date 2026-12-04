using System.Reflection;
using Senparc.Areas.Admin.OHS.Local.AppService;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Ncf.Shared.Abstractions.Pivot;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.Authorization;
using Senparc.Xncf.AreaBase.Admin.Filters;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharPivotPageAppServiceTests
{
    [TestMethod]
    public void Preview_IsAdminOnlyAndReturnsNonExecutableFunctionPlaceholders()
    {
        var authorization = typeof(NeuCharPivotPageAppService)
            .GetCustomAttribute<AdminAuthorizeAttribute>();
        Assert.IsNotNull(authorization);
        Assert.AreEqual(NcfAuthorizationPolicyNames.AdminOnly, authorization.Policy);

        var previewNode = typeof(NeuCharPivotPagePreviewNode);
        Assert.IsNotNull(previewNode.GetProperty(nameof(
            NeuCharPivotPagePreviewNode.IsFunctionPlaceholder)));
        Assert.IsNotNull(previewNode.GetProperty(nameof(
            NeuCharPivotPagePreviewNode.Children)));
        Assert.IsNotNull(typeof(NeuCharPivotPageService).GetMethod(nameof(
            NeuCharPivotPageService.GetPublishedAsync)));
    }

    [TestMethod]
    public void PublishedStaticValidation_RejectsFunctionNodesWithoutTransferringOwnerAccess()
    {
        var definition = PivotPageDefinition.Create(
            "orders",
            "Orders",
            tenantId: 11,
            ownerId: 42,
            parameters: Array.Empty<string>(),
            nodes: new[]
            {
                PivotPageNode.FunctionNode(
                    "orders",
                    "module",
                    "orders.list",
                    PivotPageScope.Tenant)
            });

        var result = PivotPageDefinitionValidator.ValidatePublishedStatic(definition, 11);

        Assert.IsFalse(result.IsValid);
        Assert.IsTrue(result.Errors.Any(error => error.Code.Contains("function", StringComparison.OrdinalIgnoreCase)));
        Assert.IsTrue(PivotPageDefinitionValidator.ValidatePublishedStatic(definition, 12)
            .Errors.Any(error => error.Code == "page.tenant.mismatch"));
    }

    [TestMethod]
    public void PublishedPageRuntime_UsesAuthenticatedApiWithoutAdminOnlyPolicy()
    {
        var authorization = typeof(NeuCharPivotPublishedPageAppService)
            .GetCustomAttribute<ApiAuthorizeAttribute>();
        Assert.IsNotNull(authorization);
        Assert.IsTrue(string.IsNullOrWhiteSpace(authorization!.Policy));
        Assert.IsNotNull(typeof(NeuCharPivotPublishedPageAppService).GetMethod(
            nameof(NeuCharPivotPublishedPageAppService.GetPublishedAsync)));
        Assert.IsNotNull(typeof(NeuCharPivotPublishedPageAppService).GetMethod(
            nameof(NeuCharPivotPublishedPageAppService.CanExecutePublishedFunctionAsync)));
        Assert.IsNotNull(typeof(NeuCharPivotPublishedPageAppService).GetMethod(
            nameof(NeuCharPivotPublishedPageAppService.ExecutePublishedFunctionAsync)));
    }
}
