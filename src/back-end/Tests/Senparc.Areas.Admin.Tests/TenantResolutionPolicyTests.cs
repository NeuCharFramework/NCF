using Senparc.Xncf.Tenant.Domain.Services;

namespace Senparc.Areas.Admin.Tests;

[TestClass]
public class TenantResolutionPolicyTests
{
    [DataTestMethod]
    [DataRow(true, null, false)]
    [DataRow(true, "", false)]
    [DataRow(true, "missing-tenant", false)]
    [DataRow(false, null, true)]
    [DataRow(false, "", true)]
    [DataRow(false, "missing-tenant", false)]
    public void UnmatchedTenant_IsFailClosedWhenMultiTenantIsEnabled(
        bool multiTenantEnabled,
        string? tenantKey,
        bool expected)
    {
        Assert.AreEqual(
            expected,
            TenantInfoService.ResolveUnmatchedTenant(
                multiTenantEnabled,
                tenantKey));
    }
}
