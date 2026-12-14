using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Senparc.Ncf.Core.Config;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Areas.Admin.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharPivotPublishedFunctionUserAuthorizationTests
{
    [TestMethod]
    public async Task MissingPermissionClaim_DeniesConstrainedFunction()
    {
        var context = new DefaultHttpContext
        {
            User = Principal("7")
        };
        var service = new NeuCharPivotPublishedFunctionUserAuthorizationService(
            new HttpContextAccessor { HttpContext = context },
            Tenant(11, "tenant-11"));

        var result = await service.EvaluateAsync(Descriptor(permission: "pivot.echo"));

        Assert.IsFalse(result.Allowed);
        Assert.AreEqual("function-user-permission-denied", result.Code);
    }

    [TestMethod]
    public async Task MatchingRoleAndPermissionClaims_AllowConstrainedFunction()
    {
        var context = new DefaultHttpContext
        {
            User = Principal("7", ("role", "pivot-reader"), ("permission", "pivot.echo"))
        };
        var service = new NeuCharPivotPublishedFunctionUserAuthorizationService(
            new HttpContextAccessor { HttpContext = context },
            Tenant(11, "tenant-11"));

        var result = await service.EvaluateAsync(
            Descriptor(new[] { "pivot-reader" }, "pivot.echo"));

        Assert.IsTrue(result.Allowed);
        Assert.AreEqual("function-user-authorized", result.Code);
    }

    [TestMethod]
    public async Task UnauthenticatedUser_DeniesEvenWhenFunctionHasNoExplicitClaimConstraint()
    {
        var service = new NeuCharPivotPublishedFunctionUserAuthorizationService(
            new HttpContextAccessor
            {
                HttpContext = new DefaultHttpContext()
            },
            Tenant(11, "tenant-11"));

        var result = await service.EvaluateAsync(Descriptor());

        Assert.IsFalse(result.Allowed);
        Assert.AreEqual("function-user-unauthenticated", result.Code);
    }

    [TestMethod]
    public async Task TenantClaimMismatch_DeniesWhenMultiTenantModeIsEnabled()
    {
        var originalMultiTenant = SiteConfig.SenparcCoreSetting.EnableMultiTenant;
        SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        try
        {
            var context = new DefaultHttpContext
            {
                User = Principal("7", ("TenantKey", "tenant-12"))
            };
            var service = new NeuCharPivotPublishedFunctionUserAuthorizationService(
                new HttpContextAccessor { HttpContext = context },
                Tenant(11, "tenant-11"));

            var result = await service.EvaluateAsync(Descriptor());

            Assert.IsFalse(result.Allowed);
            Assert.AreEqual("function-tenant-claim-mismatch", result.Code);
        }
        finally
        {
            SiteConfig.SenparcCoreSetting.EnableMultiTenant = originalMultiTenant;
        }
    }

    private static NeuCharFunctionDescriptor Descriptor(
        IReadOnlyList<string>? roles = null,
        string? permission = null) =>
        new(
            "test.module",
            "Test module",
            "1.0.0",
            true,
            "TestFunction-Echo",
            "Echo",
            "Echo",
            Array.Empty<Senparc.Ncf.XncfBase.FunctionParameterInfo>(),
            AllowGlobalPivot: true,
            GlobalPivotRoleCodes: roles,
            GlobalPivotPermissionCodes: permission == null
                ? Array.Empty<string>()
                : new[] { permission },
            PivotPageScope: Senparc.Ncf.Shared.Abstractions.Pivot.PivotPageScope.Tenant);

    private static ClaimsPrincipal Principal(
        string userId,
        params (string Type, string Value)[] claims)
    {
        var identity = new ClaimsIdentity(
            new[]
            {
                new Claim(ClaimTypes.NameIdentifier, userId),
                new Claim("TenantKey", "tenant-11")
            }.Concat(claims.Select(item => new Claim(item.Type, item.Value))),
            "test");
        return new ClaimsPrincipal(identity);
    }

    private static RequestTenantInfo Tenant(int id, string key)
    {
        var tenant = new RequestTenantInfo { Id = id, TenantKey = key };
        tenant.TryMatch(true);
        return tenant;
    }
}
