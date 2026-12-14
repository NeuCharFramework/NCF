using System.Reflection;
using Senparc.Ncf.Core.Authorization;
using Senparc.Xncf.AreaBase.Admin.Filters;
using Senparc.Xncf.SystemManager.OHS.Local.AppService;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class LoopingChangeSetAppServiceTests
{
    [TestMethod]
    public void AppService_IsAdminOnlyAndDoesNotAcceptClientTenantOrOwner()
    {
        var serviceType = typeof(LoopingChangeSetAppService);
        var authorization = serviceType.GetCustomAttribute<ApiAuthorizeAttribute>();

        Assert.IsNotNull(authorization);
        Assert.AreEqual(NcfAuthorizationPolicyNames.AdminOnly, authorization.Policy);
        Assert.IsNull(typeof(LoopingChangeSetCreateRequest).GetProperty("TenantId"));
        Assert.IsNull(typeof(LoopingChangeSetCreateRequest).GetProperty("OwnerId"));

        var methods = serviceType.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .Where(method => method.DeclaringType == serviceType)
            .Select(method => method.Name)
            .ToArray();
        CollectionAssert.AreEquivalent(
            new[]
            {
                nameof(LoopingChangeSetAppService.CreateDraft),
                nameof(LoopingChangeSetAppService.Get),
                nameof(LoopingChangeSetAppService.GetPendingApprovals),
                nameof(LoopingChangeSetAppService.Transition),
                nameof(LoopingChangeSetAppService.AddEvidence),
                nameof(LoopingChangeSetAppService.GetEvidence)
            },
            methods);
    }
}
