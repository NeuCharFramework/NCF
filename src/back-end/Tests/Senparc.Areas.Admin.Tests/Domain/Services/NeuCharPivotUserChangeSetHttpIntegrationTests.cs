using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Senparc.Areas.Admin.ACL;
using Senparc.Areas.Admin.Domain.Models;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.CO2NET;
using Senparc.CO2NET.ApiBind;
using Senparc.CO2NET.WebApi;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.Authorization;
using Senparc.Ncf.Core.Config;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Core.WorkContext.Provider;
using Senparc.Ncf.Database;
using Senparc.Ncf.Repository;
using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Xncf.AreaBase.Admin.Filters;
using Senparc.Xncf.SystemManager.ACL.Repository;
using Senparc.Xncf.SystemManager.Domain.DatabaseModel;
using Senparc.Xncf.SystemManager.Domain.Services;
using Senparc.Xncf.SystemManager.OHS.Local.AppService;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class NeuCharPivotUserChangeSetHttpIntegrationTests
{
    [TestMethod]
    public async Task UserPageChangeSet_RequiresSeparateReviewerAndPromotesThroughHttp()
    {
        Senparc.Ncf.Core.Register.TryRegisterMiniCore();
        var originalMultiTenant = SiteConfig.SenparcCoreSetting.EnableMultiTenant;
        var originalLogCacheMinutes = SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes;
        SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = 0;

        var systemOptions = new DbContextOptionsBuilder<SystemManagerSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var adminOptions = new DbContextOptionsBuilder<AdminSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var systemContext = new SystemManagerSenparcEntities_Sqlite(systemOptions);
        await using var adminContext = new AdminSenparcEntities_Sqlite(adminOptions);
        var tenant = Tenant(11);
        systemContext.SetMultiTenantEnable(true);
        adminContext.SetMultiTenantEnable(true);
        systemContext.TenantInfo = tenant;
        adminContext.TenantInfo = tenant;
        EntitySetKeys.TryLoadSetInfo(typeof(SystemManagerSenparcEntities_Sqlite));
        EntitySetKeys.TryLoadSetInfo(typeof(AdminSenparcEntities_Sqlite));

        var adminData = new TestDbData(adminContext);
        var systemData = new TestDbData(systemContext);
        using var provider = new ServiceCollection().BuildServiceProvider();
        var pageService = new NeuCharPivotPageService(
            new NeuCharPivotPageRepository(adminData),
            new NeuCharPivotPageRevisionService(
                new NeuCharPivotPageRevisionRepository(adminData),
                provider),
            provider);
        var page = await pageService.CreateOwnedAsync(
            "review-page",
            "Review page",
            NeuCharPivotPageOwnerType.User,
            42);

        var adminProvider = new MutableAdminWorkContextProvider();
        var bindings = new ApiBindInfoCollection();
        var appServiceType = typeof(LoopingChangeSetAppService);
        var category = appServiceType.Assembly.GetName().Name!;
        foreach (var method in appServiceType.GetMethods(
                     System.Reflection.BindingFlags.Public |
                     System.Reflection.BindingFlags.Instance)
                 .Where(method => method.DeclaringType == appServiceType))
        {
            var bind = method.GetCustomAttributes(typeof(ApiBindAttribute), true)
                .Cast<ApiBindAttribute>()
                .Single();
            bindings.Add(ApiBindOn.Method, category, method, bind);
        }

        var group = bindings.GroupBy(item => item.Value.Category).Single();
        var engine = new WebApiEngine(options => options.CopyCustomAttributes = true);
        WebApiEngine.ApiAssemblyNames[group.Key] =
            "PivotUserChangeSetHttp_" + Guid.NewGuid().ToString("N");
        try
        {
            Assert.AreEqual(6, await engine.BuildWebApi(group));
            var apiAssembly = engine.GetApiAssembly(group.Key);

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddSingleton<IAdminWorkContextProvider>(adminProvider);
            builder.Services.AddSingleton(tenant);
            builder.Services.AddSingleton<NcfDbData>(systemData);
            builder.Services.AddSingleton<INcfDbData>(systemData);
            builder.Services.AddSingleton<ILoopingChangeSetRepository>(
                new LoopingChangeSetRepository(systemData));
            builder.Services.AddSingleton<ILoopingChangeSetEvidenceRepository>(
                new LoopingChangeSetEvidenceRepository(systemData));
            builder.Services.AddSingleton<NeuCharPivotPageService>(pageService);
            builder.Services.AddSingleton<NeuCharPivotPageChangeSetTargetHandler>();
            builder.Services.AddSingleton<IChangeSetTargetHandler>(serviceProvider =>
                serviceProvider.GetRequiredService<NeuCharPivotPageChangeSetTargetHandler>());
            builder.Services.AddSingleton<IChangeSetTargetPromoter>(serviceProvider =>
                serviceProvider.GetRequiredService<NeuCharPivotPageChangeSetTargetHandler>());
            builder.Services.AddSingleton<LoopingChangeSetEvidenceService>();
            builder.Services.AddSingleton<LoopingChangeSetService>();
            builder.Services.AddSingleton<LoopingChangeSetAppService>();
            builder.Services.AddControllers().AddApplicationPart(apiAssembly);
            builder.Services.AddAuthentication()
                .AddScheme<AuthenticationSchemeOptions, FixtureAuthenticationHandler>(
                    AdminAuthorizeAttribute.AuthenticationScheme, _ => { })
                .AddScheme<AuthenticationSchemeOptions, FixtureAuthenticationHandler>(
                    ApiAuthorizeAttribute.JwtBearerScheme, _ => { });
            builder.Services.AddAuthorization(options =>
                options.AddPolicy(
                    NcfAuthorizationPolicyNames.AdminOnly,
                    policy => policy.RequireAuthenticatedUser()));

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
                const string path =
                    "/api/Senparc.Xncf.SystemManager/LoopingChangeSetAppService/" +
                    "Xncf.SystemManager_LoopingChangeSetAppService.";

                client.DefaultRequestHeaders.Add("X-Test-User", "42");
                adminProvider.AdminUserId = 42;
                var created = await PostAsync(path + "CreateDraft", new
                {
                    targetType = ChangeSetTargetType.PivotPage,
                    targetId = "User:review-page",
                    intent = "publish user page",
                    baseRevision = "0",
                    proposedRevision = "1"
                });
                var changeSetId = created.GetProperty("data")
                    .GetProperty("changeSetId").GetGuid();

                var revision = await pageService.CreateOwnedDraftRevisionAsync(
                    page.Id,
                    "{\"pageKey\":\"review-page\",\"title\":\"Review page\",\"nodes\":[]}",
                    1,
                    NeuCharPivotPageOwnerType.User,
                    42,
                    changeSetId);
                Assert.AreEqual(1, revision.Revision);

                await PostAsync(path + "Transition", new
                {
                    changeSetId,
                    status = ChangeSetStatus.Planned
                });
                await PostAsync(path + "Transition", new
                {
                    changeSetId,
                    status = ChangeSetStatus.AwaitingApproval
                });

                var selfApproval = await PostAsync(
                    path + "Transition",
                    new { changeSetId, status = ChangeSetStatus.Approved },
                    expectSuccess: false);
                Assert.IsFalse(selfApproval.GetProperty("success").GetBoolean());

                client.DefaultRequestHeaders.Remove("X-Test-User");
                client.DefaultRequestHeaders.Add("X-Test-User", "43");
                adminProvider.AdminUserId = 43;
                await PostAsync(path + "Transition", new
                {
                    changeSetId,
                    status = ChangeSetStatus.Approved
                });

                client.DefaultRequestHeaders.Remove("X-Test-User");
                client.DefaultRequestHeaders.Add("X-Test-User", "42");
                adminProvider.AdminUserId = 42;
                await PostAsync(path + "AddEvidence", new
                {
                    changeSetId,
                    evidenceType = "validation",
                    status = "passed",
                    summary = "User page validation passed.",
                    testName = "NeuCharPivotUserChangeSetHttpIntegration"
                });
                await PostAsync(path + "Transition", new
                {
                    changeSetId,
                    status = ChangeSetStatus.Applying
                });
                await PostAsync(path + "Transition", new
                {
                    changeSetId,
                    status = ChangeSetStatus.Validating
                });
                await PostAsync(path + "Transition", new
                {
                    changeSetId,
                    status = ChangeSetStatus.ReadyToPromote
                });
                await PostAsync(path + "Transition", new
                {
                    changeSetId,
                    status = ChangeSetStatus.Promoted
                });

                var persistedPage = await adminContext.Set<NeuCharPivotPage>()
                    .SingleAsync();
                var persistedRevision = await adminContext
                    .Set<NeuCharPivotPageRevision>()
                    .SingleAsync();
                Assert.AreEqual(NeuCharPivotPageOwnerType.User, persistedPage.OwnerType);
                Assert.AreEqual(42, persistedPage.OwnerId);
                Assert.AreEqual(NeuCharPivotPageRevisionStatus.Published, persistedRevision.Status);
                Assert.AreEqual(persistedRevision.Id, persistedPage.PublishedRevisionId);

                async Task<JsonElement> PostAsync(
                    string url,
                    object body,
                    bool expectSuccess = true)
                {
                    using var response = await client.PostAsJsonAsync(url, body);
                    var text = await response.Content.ReadAsStringAsync();
                    Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, text);
                    using var document = JsonDocument.Parse(text);
                    Assert.AreEqual(
                        expectSuccess,
                        document.RootElement.GetProperty("success").GetBoolean(),
                        text);
                    return document.RootElement.Clone();
                }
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
                    new Claim(ClaimTypes.Name, $"admin-{userId}"),
                    new Claim(ClaimTypes.Role, "administrator")
                },
                Scheme.Name);
            return Task.FromResult(AuthenticateResult.Success(
                new AuthenticationTicket(new ClaimsPrincipal(identity), Scheme.Name)));
        }
    }

    private sealed class MutableAdminWorkContextProvider : IAdminWorkContextProvider
    {
        public int AdminUserId { get; set; }

        public Senparc.Ncf.Core.WorkContext.AdminWorkContext GetAdminWorkContext() =>
            new() { AdminUserId = AdminUserId, UserName = AdminUserId.ToString() };
    }

    private sealed class TestDbData(DbContext context) : NcfDbData
    {
        public override DbContext BaseDataContext => context;
        public override void CloseConnection() { }
    }
}
