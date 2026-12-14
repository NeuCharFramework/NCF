using System.Collections.Concurrent;
using System.Linq.Expressions;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using AutoMapper;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
using Senparc.CO2NET.RegisterServices;
using Senparc.CO2NET.WebApi;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.AppServices;
using Senparc.Ncf.Core.Cache;
using Senparc.Ncf.Core.Config;
using Senparc.Ncf.Core.Enums;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Database;
using Senparc.Ncf.Repository;
using Senparc.Ncf.Service;
using Senparc.Ncf.Shared.Abstractions.Pivot;
using Senparc.Ncf.XncfBase;
using Senparc.Ncf.XncfBase.Database;
using Senparc.Ncf.XncfBase.FunctionRenders;
using Senparc.Ncf.XncfBase.Threads;
using Senparc.Xncf.AreaBase.Admin.Filters;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class NeuCharPivotPublishedFunctionHttpIntegrationTests
{
    [TestMethod]
    public async Task PublishedFunction_RequiresAuthenticationBindsTenantParameterAndRedactsOutput()
    {
        Senparc.Ncf.Core.Register.TryRegisterMiniCore();
        var originalMultiTenant = SiteConfig.SenparcCoreSetting.EnableMultiTenant;
        var originalLogCacheMinutes = SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes;
        var originalRegisters = XncfRegisterManager.RegisterList;
        var originalFunctionCollection = Senparc.Ncf.XncfBase.Register.FunctionRenderCollection;
        SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = 0;
        XncfRegisterManager.RegisterList = new List<IXncfRegister>();
        Senparc.Ncf.XncfBase.Register.FunctionRenderCollection = new FunctionRenderCollection();

        var register = new TestRegister();
        var method = typeof(TestFunctionAppService).GetMethod(nameof(
            TestFunctionAppService.Echo))!;
        var attribute = method.GetCustomAttributes(typeof(FunctionRenderAttribute), true)
            .Cast<FunctionRenderAttribute>()
            .Single();
        Senparc.Ncf.XncfBase.Register.FunctionRenderCollection.Add(method, attribute);
        XncfRegisterManager.RegisterList.Add(register);

        var options = new DbContextOptionsBuilder<AdminSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new AdminSenparcEntities_Sqlite(options);
        context.SetMultiTenantEnable(true);
        var tenant = Tenant(11);
        context.TenantInfo = tenant;
        EntitySetKeys.TryLoadSetInfo(typeof(AdminSenparcEntities_Sqlite));

        var functionKey = FunctionRenderCollection.GeGrouptKey(method);
        await SeedPublishedFunctionPageAsync(context, functionKey);

        var data = new TestDbData(context);
        Assert.AreEqual("tenant-11", tenant.TenantKey);
        Assert.IsTrue(tenant.MatchSuccess);
        var pageProvider = new ServiceCollection().BuildServiceProvider();
        var pageService = new NeuCharPivotPageService(
            new NeuCharPivotPageRepository(data),
            new NeuCharPivotPageRevisionService(
                new NeuCharPivotPageRevisionRepository(data),
                pageProvider),
            pageProvider);
        var module = new XncfModule(
            register.Name,
            register.Uid,
            register.MenuName,
            register.Version,
            register.Description,
            string.Empty,
            true,
            string.Empty,
            register.Icon,
            XncfModules_State.开放);
        var moduleRepository = new Mock<IRepositoryBase<XncfModule>>();
        moduleRepository
            .Setup(repository => repository.GetFirstOrDefaultObjectAsync(
                It.IsAny<Expression<Func<XncfModule, bool>>>(),
                It.IsAny<string[]>()))
            .ReturnsAsync(module);
        var moduleService = new XncfModuleService(moduleRepository.Object, pageProvider);
        var functionPolicyService = new NeuCharFunctionProvitAccessService(
            new Mock<INeuCharFunctionProvitAccessRepository>().Object,
            pageProvider,
            new FullNeuCharFunctionProvitAccessCache(data));

        var bindings = new ApiBindInfoCollection();
        var appServiceType = typeof(NeuCharPivotPublishedPageAppService);
        var category = appServiceType.Assembly.GetName().Name!;
        foreach (var appServiceMethod in appServiceType.GetMethods(
                     System.Reflection.BindingFlags.Public |
                     System.Reflection.BindingFlags.Instance)
                 .Where(item => item.DeclaringType == appServiceType))
        {
            var bind = appServiceMethod
                .GetCustomAttributes(typeof(ApiBindAttribute), true)
                .Cast<ApiBindAttribute>()
                .Single();
            bindings.Add(ApiBindOn.Method, category, appServiceMethod, bind);
        }

        var group = bindings.GroupBy(item => item.Value.Category).Single();
        var engine = new WebApiEngine(options => options.CopyCustomAttributes = true);
        WebApiEngine.ApiAssemblyNames[group.Key] =
            "PivotPublishedFunctionHttp_" + Guid.NewGuid().ToString("N");
        try
        {
            Assert.AreEqual(3, await engine.BuildWebApi(group));
            var apiAssembly = engine.GetApiAssembly(group.Key);
            var controller = apiAssembly.GetTypes()
                .Single(type => typeof(ControllerBase).IsAssignableFrom(type));
            var action = controller.GetMethods()
                .Single(candidate =>
                    candidate.GetCustomAttributes(typeof(HttpPostAttribute), true).Length > 0
                    && candidate.GetCustomAttributes(typeof(RouteAttribute), true)
                    .Cast<RouteAttribute>()
                    .Any(route => route.Template?.Contains(
                        "ExecutePublishedFunction",
                        StringComparison.OrdinalIgnoreCase) == true));
            var route = action.GetCustomAttributes(typeof(RouteAttribute), true)
                .Cast<RouteAttribute>()
                .Select(item => item.Template)
                .Single(item => !string.IsNullOrWhiteSpace(item));

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton(tenant);
            builder.Services.AddSingleton<NcfDbData>(data);
            builder.Services.AddSingleton<INcfDbData>(data);
            builder.Services.AddSingleton(pageService);
            builder.Services.AddSingleton(moduleService);
            builder.Services.AddSingleton(functionPolicyService);
            builder.Services.AddSingleton<NeuCharFunctionService>();
            builder.Services.AddSingleton(sp =>
                new NeuCharPivotPublishedFunctionUserAuthorizationService(
                    sp.GetRequiredService<IHttpContextAccessor>(),
                    sp.GetRequiredService<RequestTenantInfo>()));
            builder.Services.AddSingleton<NeuCharPivotPublishedFunctionPolicyService>();
            builder.Services.AddSingleton<NeuCharPivotPublishedFunctionExecutionService>();
            builder.Services.AddSingleton<NeuCharPivotPublishedPageAppService>();
            builder.Services.AddSingleton<TestFunctionAppService>();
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
                var query = "?pageKey=echo&nodeId=echo";

                using var anonymous = await client.PostAsJsonAsync(
                    route + query,
                    new { value = "anonymous" });
                Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode,
                    await anonymous.Content.ReadAsStringAsync());

                client.DefaultRequestHeaders.Add("X-Test-Tenant", "tenant-11");
                client.DefaultRequestHeaders.Add("X-Test-User", "1001");
                using var denied = await client.PostAsJsonAsync(
                    route + query,
                    new { value = "missing-permission" });
                var deniedBody = await ReadJsonAsync(denied);
                Assert.IsTrue(deniedBody.GetProperty("success").GetBoolean());
                Assert.IsFalse(deniedBody.GetProperty("data").GetProperty("success").GetBoolean());
                Assert.AreEqual(
                    "function-user-permission-denied",
                    deniedBody.GetProperty("data").GetProperty("code").GetString());

                client.DefaultRequestHeaders.Add("X-Test-Permission", "pivot.echo");
                using var response = await client.PostAsJsonAsync(
                    route + query,
                    new { value = "tenant-bound" });
                var body = await ReadJsonAsync(response);
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
                Assert.IsTrue(body.GetProperty("success").GetBoolean());
                var result = body.GetProperty("data");
                Assert.IsTrue(result.GetProperty("success").GetBoolean());
                using var output = JsonDocument.Parse(
                    result.GetProperty("json").GetString()!);
                Assert.AreEqual(
                    "tenant-bound",
                    output.RootElement.GetProperty("Value").GetString());
                Assert.AreEqual(
                    "[REDACTED]",
                    output.RootElement.GetProperty("ApiKey").GetString());
                Assert.IsFalse(string.IsNullOrWhiteSpace(
                    result.GetProperty("correlationId").GetString()));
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
            XncfRegisterManager.RegisterList = originalRegisters;
            Senparc.Ncf.XncfBase.Register.FunctionRenderCollection = originalFunctionCollection;
            SiteConfig.SenparcCoreSetting.EnableMultiTenant = originalMultiTenant;
            SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = originalLogCacheMinutes;
        }
    }

    private static async Task SeedPublishedFunctionPageAsync(
        AdminSenparcEntities context,
        string functionKey)
    {
        var page = new NeuCharPivotPage("echo", "Echo", 42);
        page.AdvanceRevision();
        context.Add(page);
        await context.SaveChangesAsync();

        var definition = JsonSerializer.Serialize(new
        {
            pageKey = "echo",
            title = "Echo",
            tenantId = context.TenantInfo.Id,
            ownerId = 42,
            parameters = new[] { "value" },
            nodes = new[]
            {
                new
                {
                    id = "echo",
                    type = "Function",
                    moduleUid = TestRegister.ModuleUid,
                    functionKey,
                    requiredScope = new[] { "Tenant" },
                    bindings = new Dictionary<string, object>
                    {
                        ["value"] = new
                        {
                            source = "PageParameter",
                            value = "value"
                        }
                    },
                    children = Array.Empty<object>()
                }
            }
        });
        var revision = new NeuCharPivotPageRevision(
            page.Id,
            page.CurrentRevision,
            PivotPageDefinition.CurrentSchemaVersion,
            definition,
            42);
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

    private sealed class TestFunctionAppService(IServiceProvider serviceProvider)
        : AppServiceBase(serviceProvider)
    {
        [FunctionRender(
            "Echo",
            "Echo a tenant-scoped value.",
            typeof(TestRegister),
            AllowGlobalPivot = true,
            PivotPageScope = PivotPageScope.Tenant,
            GlobalPivotPermissionCodes = "pivot.echo")]
        public Task<AppResponseBase<TestFunctionResponse>> Echo(TestFunctionRequest request)
        {
            return Task.FromResult(new AppResponseBase<TestFunctionResponse>(
                0,
                true,
                string.Empty,
                new TestFunctionResponse(
                    request.Value,
                    "secret-api-key",
                    "Bearer secret-bearer-token")));
        }
    }

    private sealed class TestFunctionRequest : AppRequestBase
    {
        public string Value { get; set; } = string.Empty;
    }

    private sealed record TestFunctionResponse(
        string Value,
        string ApiKey,
        string Authorization);

    private sealed class FixtureAuthenticationHandler(
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (string.Equals(
                    Scheme.Name,
                    AdminAuthorizeAttribute.AuthenticationScheme,
                    StringComparison.Ordinal))
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var rawUserId = Request.Headers["X-Test-User"].FirstOrDefault();
            if (!int.TryParse(rawUserId, out var userId) || userId <= 0)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var claims = new List<Claim>
            {
                new(ClaimTypes.NameIdentifier, userId.ToString()),
                new(ClaimTypes.Name, $"user-{userId}"),
                new("TenantKey", Request.Headers["X-Test-Tenant"].FirstOrDefault() ?? string.Empty)
            };
            var permission = Request.Headers["X-Test-Permission"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(permission))
            {
                claims.Add(new Claim("permission", permission));
            }

            var identity = new ClaimsIdentity(claims, Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class TestRegister : IXncfRegister
    {
        public const string ModuleUid = "test.module";
        public bool IgnoreInstall => false;
        public bool EnableMcpServer => false;
        public string Name => "Test Pivot Module";
        public string Uid => ModuleUid;
        public string Version => "1.0.0";
        public string MenuName => "Test Pivot Module";
        public string Icon => "test";
        public string Description => "Test-only Pivot Function module.";
        public ConcurrentBag<Action<Profile>> AutoMapMappingConfigs { get; set; } = new();
        public IEnumerable<KeyValuePair<ThreadInfo, Thread>> RegisteredThreadInfo =>
            Array.Empty<KeyValuePair<ThreadInfo, Thread>>();

        public Task InstallOrUpdateAsync(IServiceProvider serviceProvider, InstallOrUpdate installOrUpdate) =>
            Task.CompletedTask;

        public Task UninstallAsync(IServiceProvider serviceProvider, Func<Task> unsinstallFunc) =>
            unsinstallFunc();

        public string GetAreaHomeUrl() => "/";
        public string GetAreaUrl(string path) => path;
        public IServiceCollection AddXncfModule(
            IServiceCollection services,
            IConfiguration configuration,
            IHostEnvironment env) => services;

        public void AddAutoMapMapping(Action<Profile> mapping) =>
            AutoMapMappingConfigs.Add(mapping);

        public void OnAutoMapMapping(
            IServiceCollection services,
            IConfiguration configuration)
        {
        }

        public IApplicationBuilder UseXncfModule(
            IApplicationBuilder app,
            IRegisterService registerService) => app;

        public void AddMcpServer(IServiceCollection services, IXncfRegister xncfRegister)
        {
        }

        public void UseMcpServer(IApplicationBuilder app, IRegisterService registerService)
        {
        }
    }

    private sealed class TestDbData(DbContext context) : NcfDbData
    {
        public override DbContext BaseDataContext => context;
        public override void CloseConnection() { }
    }
}
