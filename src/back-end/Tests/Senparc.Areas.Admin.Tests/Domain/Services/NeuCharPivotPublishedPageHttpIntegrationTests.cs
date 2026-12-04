using System.Net;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Senparc.Areas.Admin.ACL;
using Senparc.Areas.Admin.Domain.Cache;
using Senparc.Areas.Admin.Domain.Models;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Areas.Admin.OHS.Local.AppService;
using Senparc.CO2NET;
using Senparc.CO2NET.ApiBind;
using Senparc.CO2NET.WebApi;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.Cache;
using Senparc.Ncf.Core.Config;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Database;
using Senparc.Ncf.Repository;
using Senparc.Ncf.Service;
using Senparc.Ncf.Shared.Abstractions.Pivot;
using Senparc.Xncf.AreaBase.Admin.Filters;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class NeuCharPivotPublishedPageHttpIntegrationTests
{
    [TestMethod]
    public async Task PublishedStaticPage_RequiresAuthenticationAndPreservesTenantBoundary()
    {
        Senparc.Ncf.Core.Register.TryRegisterMiniCore();
        var originalMultiTenant = SiteConfig.SenparcCoreSetting.EnableMultiTenant;
        var originalLogCacheMinutes = SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes;
        SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = 0;

        var options = new DbContextOptionsBuilder<AdminSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new AdminSenparcEntities_Sqlite(options);
        context.SetMultiTenantEnable(true);
        context.TenantInfo = Tenant(11);
        EntitySetKeys.TryLoadSetInfo(typeof(AdminSenparcEntities_Sqlite));

        await SeedPublishedPageAsync(context, "orders", "Orders", 42);
        context.TenantInfo = Tenant(12);
        await SeedPublishedPageAsync(context, "private-orders", "Private orders", 84);
        context.TenantInfo = Tenant(11);

        var data = new TestDbData(context);
        var pageService = new NeuCharPivotPageService(
            new NeuCharPivotPageRepository(data),
            new NeuCharPivotPageRevisionService(
                new NeuCharPivotPageRevisionRepository(data),
                new ServiceCollection().BuildServiceProvider()),
            new ServiceCollection().BuildServiceProvider());
        var moduleService = new XncfModuleService(
            new Mock<IRepositoryBase<XncfModule>>().Object,
            new ServiceCollection().BuildServiceProvider());
        var functionPolicyRepository =
            new Mock<INeuCharFunctionProvitAccessRepository>().Object;
        var functionPolicyCache = new FullNeuCharFunctionProvitAccessCache(data);
        var functionPolicyService = new NeuCharFunctionProvitAccessService(
            functionPolicyRepository,
            new ServiceCollection().BuildServiceProvider(),
            functionPolicyCache);

        var bindings = new ApiBindInfoCollection();
        var appServiceType = typeof(NeuCharPivotPublishedPageAppService);
        var category = appServiceType.Assembly.GetName().Name!;
        foreach (var method in appServiceType.GetMethods(
                     System.Reflection.BindingFlags.Public |
                     System.Reflection.BindingFlags.Instance)
                 .Where(method => method.DeclaringType == appServiceType))
        {
            var attribute = method.GetCustomAttributes(typeof(ApiBindAttribute), true)
                .Cast<ApiBindAttribute>()
                .Single();
            bindings.Add(ApiBindOn.Method, category, method, attribute);
        }

        var group = bindings.GroupBy(item => item.Value.Category).Single();
        var engine = new WebApiEngine(options => options.CopyCustomAttributes = true);
        WebApiEngine.ApiAssemblyNames[group.Key] =
            "PivotPublishedPageHttp_" + Guid.NewGuid().ToString("N");
        try
        {
            Assert.AreEqual(3, await engine.BuildWebApi(group));
            var apiAssembly = engine.GetApiAssembly(group.Key);
            var controller = apiAssembly.GetTypes()
                .Single(type => typeof(ControllerBase).IsAssignableFrom(type));
            var action = controller.GetMethods()
                .Single(method => method.GetCustomAttributes(typeof(RouteAttribute), true)
                    .Cast<RouteAttribute>()
                    .Any(attribute => attribute.Template?.Contains(
                        "GetPublished", StringComparison.OrdinalIgnoreCase) == true));
            var route = action.GetCustomAttributes(typeof(RouteAttribute), true)
                .Cast<RouteAttribute>()
                .Select(attribute => attribute.Template)
                .Single(template => !string.IsNullOrWhiteSpace(template));

            var tenant = context.TenantInfo;
            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton(tenant);
            builder.Services.AddSingleton<NcfDbData>(data);
            builder.Services.AddSingleton<INcfDbData>(data);
            builder.Services.AddSingleton<NeuCharPivotPageService>(pageService);
            builder.Services.AddSingleton<NeuCharFunctionProvitAccessService>(
                functionPolicyService);
            builder.Services.AddSingleton<XncfModuleService>(moduleService);
            builder.Services.AddSingleton<NeuCharFunctionService>();
            builder.Services.AddSingleton(sp =>
                new NeuCharPivotPublishedFunctionUserAuthorizationService(
                    sp.GetRequiredService<IHttpContextAccessor>(),
                    sp.GetRequiredService<RequestTenantInfo>()));
            builder.Services.AddSingleton<NeuCharPivotPublishedFunctionPolicyService>();
            builder.Services.AddSingleton<NeuCharPivotPublishedFunctionExecutionService>();
            builder.Services.AddSingleton<NeuCharPivotPublishedPageAppService>();
            builder.Services.AddControllers().AddApplicationPart(apiAssembly);
            builder.Services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, FixtureAuthenticationHandler>(
                    AdminAuthorizeAttribute.AuthenticationScheme, _ => { })
                .AddScheme<AuthenticationSchemeOptions, FixtureAuthenticationHandler>(
                    ApiAuthorizeAttribute.JwtBearerScheme, _ => { });
            builder.Services.AddAuthorization();

            await using var app = builder.Build();
            app.UseAuthentication();
            app.UseAuthorization();
            app.MapControllers();
            await app.StartAsync();

            try
            {
                var address = app.Services.GetRequiredService<IServer>()
                    .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
                using var client = new HttpClient { BaseAddress = new Uri(address) };

                using var anonymous = await client.GetAsync(
                    route + "?pageKey=orders");
                var anonymousBody = await anonymous.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode, anonymousBody);

                client.DefaultRequestHeaders.Add("X-Test-User", "1001");
                using var published = await client.GetAsync(
                    route + "?pageKey=orders");
                var publishedBody = await ReadJsonAsync(published);
                Assert.AreEqual(HttpStatusCode.OK, published.StatusCode);
                Assert.IsTrue(publishedBody.GetProperty("success").GetBoolean());
                Assert.AreEqual(
                    "orders",
                    publishedBody.GetProperty("data").GetProperty("pageKey").GetString());
                Assert.AreEqual(
                    "Orders",
                    publishedBody.GetProperty("data").GetProperty("title").GetString());

                using var crossTenant = await client.GetAsync(
                    route + "?pageKey=private-orders");
                var crossTenantBody = await ReadJsonAsync(crossTenant);
                Assert.AreEqual(HttpStatusCode.OK, crossTenant.StatusCode);
                Assert.IsFalse(crossTenantBody.GetProperty("success").GetBoolean());
            }
            finally
            {
                await app.StopAsync();
            }
        }
        finally
        {
            WebApiEngine.ApiAssemblyNames.TryRemove(group.Key, out _);
            WebApiEngine.ApiAssemblyCollection.TryRemove(group.Key, out _);
            WebApiEngine.ApiAssemblyVersions.TryRemove(group.Key, out _);
            SiteConfig.SenparcCoreSetting.EnableMultiTenant = originalMultiTenant;
            SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = originalLogCacheMinutes;
        }
    }

    private static async Task SeedPublishedPageAsync(
        AdminSenparcEntities context,
        string pageKey,
        string title,
        int ownerId)
    {
        var page = new NeuCharPivotPage(pageKey, title, ownerId);
        page.AdvanceRevision();
        context.Add(page);
        await context.SaveChangesAsync();

        var definition = JsonSerializer.Serialize(new
        {
            pageKey,
            title,
            tenantId = context.TenantInfo.Id,
            ownerId,
            parameters = Array.Empty<string>(),
            nodes = new[]
            {
                new
                {
                    id = "title",
                    type = "Text",
                    text = title,
                    children = Array.Empty<object>()
                }
            }
        });
        var revision = new NeuCharPivotPageRevision(
            page.Id,
            page.CurrentRevision,
            PivotPageDefinition.CurrentSchemaVersion,
            definition,
            ownerId);
        revision.MarkPublished();
        context.Add(revision);
        await context.SaveChangesAsync();

        page.SetPublishedRevision(revision.Id);
        await context.SaveChangesAsync();
    }

    private static RequestTenantInfo Tenant(int id)
    {
        var tenant = new RequestTenantInfo
        {
            Id = id,
            TenantKey = $"tenant-{id}"
        };
        tenant.TryMatch(true);
        return tenant;
    }

    private static async Task<JsonElement> ReadJsonAsync(HttpResponseMessage response)
    {
        var text = await response.Content.ReadAsStringAsync();
        using var document = JsonDocument.Parse(text);
        return document.RootElement.Clone();
    }

    private sealed class FixtureAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        Microsoft.Extensions.Logging.ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var rawUserId = Request.Headers["X-Test-User"].FirstOrDefault();
            if (!int.TryParse(rawUserId, out var userId) || userId <= 0)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var identity = new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, $"user-{userId}")
                },
                Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class TestDbData(DbContext context) : NcfDbData
    {
        public override DbContext BaseDataContext => context;
        public override void CloseConnection() { }
    }
}
