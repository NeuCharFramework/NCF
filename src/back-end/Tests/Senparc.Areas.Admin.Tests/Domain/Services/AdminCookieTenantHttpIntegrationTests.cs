using System.Net;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.Authorization;
using Senparc.Xncf.Tenant.OHS.Remote;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public sealed class AdminCookieTenantHttpIntegrationTests
{
    [TestMethod]
    public async Task CookieIdentity_BindsTenantHeaderAndRejectsCrossTenantAccess()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services
            .AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = AdminAuthorizeAttribute.AuthenticationScheme;
                options.DefaultChallengeScheme = AdminAuthorizeAttribute.AuthenticationScheme;
            })
            .AddCookie(AdminAuthorizeAttribute.AuthenticationScheme);
        builder.Services.AddAuthorization();
        builder.Services.AddControllers()
            .AddApplicationPart(typeof(CookieTenantProbeController).Assembly);

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();

        await app.StartAsync();
        try
        {
            var address = app.Urls.Single(url => url.StartsWith("http://127.0.0.1:", StringComparison.Ordinal));
            using var handler = new HttpClientHandler { UseCookies = true, CookieContainer = new() };
            using var client = new HttpClient(handler) { BaseAddress = new Uri(address) };

            using var anonymous = await client.GetAsync("/protected");
            Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);

            using var loginA = await client.PostAsync("/test-login/tenant-a", null);
            Assert.AreEqual(HttpStatusCode.OK, loginA.StatusCode);

            client.DefaultRequestHeaders.Add("X-Tenant", "tenant-a");
            using var sameTenant = await client.GetAsync("/protected");
            Assert.AreEqual(HttpStatusCode.OK, sameTenant.StatusCode);
            Assert.AreEqual("tenant-a", await sameTenant.Content.ReadAsStringAsync());

            client.DefaultRequestHeaders.Remove("X-Tenant");
            client.DefaultRequestHeaders.Add("X-Tenant", "tenant-b");
            using var crossTenant = await client.GetAsync("/protected");
            Assert.AreEqual(HttpStatusCode.Forbidden, crossTenant.StatusCode);

            client.DefaultRequestHeaders.Remove("X-Tenant");
            using var loginB = await client.PostAsync("/test-login/tenant-b", null);
            Assert.AreEqual(HttpStatusCode.OK, loginB.StatusCode);
            client.DefaultRequestHeaders.Add("X-Tenant", "tenant-b");
            using var switchedTenant = await client.GetAsync("/protected");
            Assert.AreEqual(HttpStatusCode.OK, switchedTenant.StatusCode);
            Assert.AreEqual("tenant-b", await switchedTenant.Content.ReadAsStringAsync());
        }
        finally
        {
            await app.StopAsync();
            await app.DisposeAsync();
        }
    }
}

[ApiController]
[Route("")]
public sealed class CookieTenantProbeController : ControllerBase
{
    [HttpPost("test-login/{tenantKey}")]
    public async Task<IActionResult> Login(string tenantKey)
    {
        var identity = new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, "cookie-admin"),
                new Claim(NcfAuthorizationPolicyNames.AdminMemberClaim, "1"),
                new Claim("TenantKey", tenantKey)
            ],
            AdminAuthorizeAttribute.AuthenticationScheme);
        await HttpContext.SignInAsync(
            AdminAuthorizeAttribute.AuthenticationScheme,
            new ClaimsPrincipal(identity));
        return Ok();
    }

    [HttpGet("protected")]
    [Authorize]
    public IActionResult Protected()
    {
        var requestedTenant = Request.Headers["X-Tenant"].ToArray();
        var allowed = TenantHeaderAccessPolicy.IsHeaderAllowed(
            requestedTenant,
            Request.Headers.Authorization.Count > 0,
            User,
            User);
        return allowed
            ? Ok(User.FindFirstValue("TenantKey"))
            : StatusCode(StatusCodes.Status403Forbidden);
    }
}
