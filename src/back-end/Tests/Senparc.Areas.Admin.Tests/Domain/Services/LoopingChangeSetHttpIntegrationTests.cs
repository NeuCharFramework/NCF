using System.Net;
using System.Net.Http.Json;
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
using Microsoft.Extensions.Options;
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
public class LoopingChangeSetHttpIntegrationTests
{
    [TestMethod]
    public async Task AdminApi_RequiresAuthentication()
    {
        Senparc.Ncf.Core.Register.TryRegisterMiniCore();
        var originalLogCacheMinutes = SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes;
        SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = 0;
        SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        EntitySetKeys.TryLoadSetInfo(typeof(SystemManagerSenparcEntities_Sqlite));

        var options = new DbContextOptionsBuilder<SystemManagerSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new SystemManagerSenparcEntities_Sqlite(options);
        context.SetMultiTenantEnable(true);
        context.TenantInfo = new RequestTenantInfo { Id = 11, TenantKey = "tenant-11" };
        context.TenantInfo.TryMatch(true);

        var httpContextAccessor = new HttpContextAccessor();
        var adminProvider = new MutableAdminWorkContextProvider();
        var tenant = context.TenantInfo;
        var dbData = new TestDbData(context);

        var type = typeof(LoopingChangeSetAppService);
        var bindings = new ApiBindInfoCollection();
        var category = type.Assembly.GetName().Name!;
        foreach (var method in type.GetMethods(
                     System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                 .Where(method => method.DeclaringType == type))
        {
            var attribute = method.GetCustomAttributes(typeof(ApiBindAttribute), true)
                .Cast<ApiBindAttribute>()
                .Single();
            bindings.Add(ApiBindOn.Method, category, method, attribute);
        }

        var group = bindings.GroupBy(item => item.Value.Category).Single();
        var engine = new WebApiEngine(options => options.CopyCustomAttributes = true);
        WebApiEngine.ApiAssemblyNames[group.Key] = "LoopingChangeSetHttp_" + Guid.NewGuid().ToString("N");
        Assert.AreEqual(6, await engine.BuildWebApi(group));
        var apiAssembly = engine.GetApiAssembly(group.Key);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton(httpContextAccessor);
        builder.Services.AddSingleton<IAdminWorkContextProvider>(adminProvider);
        builder.Services.AddSingleton(tenant);
        builder.Services.AddSingleton<NcfDbData>(dbData);
        builder.Services.AddSingleton<INcfDbData>(dbData);
        builder.Services.AddSingleton<ILoopingChangeSetRepository, LoopingChangeSetRepository>();
        builder.Services.AddSingleton<ILoopingChangeSetEvidenceRepository, LoopingChangeSetEvidenceRepository>();
        builder.Services.AddSingleton<LoopingChangeSetEvidenceService>();
        builder.Services.AddSingleton<LoopingChangeSetService>();
        var target = new HttpFixtureWorkflowCreationTarget();
        builder.Services.AddSingleton<IChangeSetTargetHandler>(target);
        builder.Services.AddSingleton<IChangeSetTargetPromoter>(target);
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

        HttpClient? client = null;
        try
        {
            var address = app.Services.GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            client = new HttpClient { BaseAddress = new Uri(address) };
            const string path =
                "/api/Senparc.Xncf.SystemManager/LoopingChangeSetAppService/" +
                "Xncf.SystemManager_LoopingChangeSetAppService.";

            using var unauthorized = await client.PostAsJsonAsync(
                path + "CreateDraft",
                new { targetType = ChangeSetTargetType.WorkflowCreation, targetId = "draft-7", intent = "http" });
            Assert.AreEqual(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

            client.DefaultRequestHeaders.Add("X-Test-User", "42");
            adminProvider.AdminUserId = 42;
            var created = await PostAsync(path + "CreateDraft", new
            {
                targetType = ChangeSetTargetType.WorkflowCreation,
                targetId = "draft-7",
                intent = "http",
                baseRevision = "0",
                proposedRevision = "1"
            });
            var changeSetId = created.GetProperty("data").GetProperty("changeSetId").GetGuid();
            Assert.AreEqual(42, created.GetProperty("data").GetProperty("ownerId").GetInt32());
            Assert.AreEqual(11, created.GetProperty("data").GetProperty("tenantId").GetInt32());

            await PostAsync(path + "Transition", new { changeSetId, status = ChangeSetStatus.Planned });
            await PostAsync(path + "Transition", new { changeSetId, status = ChangeSetStatus.AwaitingApproval });
            var pending = await GetAsync(path + "GetPendingApprovals");
            Assert.AreEqual(1, pending.GetProperty("data").GetArrayLength());
            Assert.AreEqual(
                changeSetId,
                pending.GetProperty("data")[0].GetProperty("changeSetId").GetGuid());

            client.DefaultRequestHeaders.Remove("X-Test-User");
            client.DefaultRequestHeaders.Add("X-Test-User", "43");
            adminProvider.AdminUserId = 43;
            var unauthorizedOwnerTransition = await PostAsync(
                path + "Transition",
                new { changeSetId, status = ChangeSetStatus.Applying },
                expectSuccess: false);
            Assert.IsFalse(unauthorizedOwnerTransition.GetProperty("success").GetBoolean());

            var approved = await PostAsync(path + "Transition", new
            {
                changeSetId,
                status = ChangeSetStatus.Approved
            });
            Assert.AreEqual("43", approved.GetProperty("data").GetProperty("approvedBy").GetString());

            var crossOwnerGet = await GetAsync(
                path + "Get?changeSetId=" + changeSetId,
                expectSuccess: false);
            Assert.IsFalse(crossOwnerGet.GetProperty("success").GetBoolean());

            client.DefaultRequestHeaders.Remove("X-Test-User");
            client.DefaultRequestHeaders.Add("X-Test-User", "42");
            adminProvider.AdminUserId = 42;
            await PostAsync(path + "AddEvidence", new
            {
                changeSetId,
                evidenceType = "validation",
                status = "passed",
                summary = "HTTP fixture validation passed.",
                testName = "WorkflowCreationHttpFixture"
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
            var promoted = await PostAsync(path + "Transition", new
            {
                changeSetId,
                status = ChangeSetStatus.Promoted
            });
            Assert.AreEqual((int)ChangeSetStatus.Promoted,
                promoted.GetProperty("data").GetProperty("status").GetInt32());
            Assert.IsTrue(target.Promoted);
            Assert.AreEqual(11, target.PromotionTenantId);
            Assert.AreEqual(42, target.PromotionOwnerId);

            async Task<JsonElement> PostAsync(string url, object body, bool expectSuccess = true)
            {
                using var response = await client.PostAsJsonAsync(url, body);
                var bodyText = await response.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, bodyText);
                using var document = JsonDocument.Parse(bodyText);
                Assert.AreEqual(
                    expectSuccess,
                    document.RootElement.GetProperty("success").GetBoolean(),
                    bodyText);
                return document.RootElement.Clone();
            }

            async Task<JsonElement> GetAsync(string url, bool expectSuccess = true)
            {
                using var response = await client.GetAsync(url);
                var bodyText = await response.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, bodyText);
                using var document = JsonDocument.Parse(bodyText);
                Assert.AreEqual(
                    expectSuccess,
                    document.RootElement.GetProperty("success").GetBoolean(),
                    bodyText);
                return document.RootElement.Clone();
            }
        }
        finally
        {
            client?.Dispose();
            await app.StopAsync();
            SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = originalLogCacheMinutes;
        }

    }

    private sealed class FixtureAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
    {
        public FixtureAuthenticationHandler(
            IOptionsMonitor<AuthenticationSchemeOptions> options,
            Microsoft.Extensions.Logging.ILoggerFactory logger,
            System.Text.Encodings.Web.UrlEncoder encoder)
            : base(options, logger, encoder) { }

        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            var id = Request.Headers["X-Test-User"].FirstOrDefault();
            if (!int.TryParse(id, out var userId) || userId <= 0)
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
            return Task.FromResult(
                AuthenticateResult.Success(new AuthenticationTicket(
                    new ClaimsPrincipal(identity),
                    Scheme.Name)));
        }
    }

    private sealed class MutableAdminWorkContextProvider : IAdminWorkContextProvider
    {
        public int AdminUserId { get; set; }

        public Senparc.Ncf.Core.WorkContext.AdminWorkContext GetAdminWorkContext()
        {
            return new Senparc.Ncf.Core.WorkContext.AdminWorkContext
            {
                AdminUserId = AdminUserId,
                UserName = AdminUserId.ToString()
            };
        }
    }

    private sealed class HttpFixtureWorkflowCreationTarget
        : IChangeSetTargetHandler, IChangeSetTargetPromoter
    {
        public ChangeSetTargetType TargetType => ChangeSetTargetType.WorkflowCreation;
        public bool Promoted { get; private set; }
        public int PromotionTenantId { get; private set; }
        public int PromotionOwnerId { get; private set; }

        public Task<ChangeSetTargetState?> GetCurrentAsync(
            int tenantId,
            int ownerId,
            string targetId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<ChangeSetTargetState?>(
                new ChangeSetTargetState(targetId, "0", $"workflow-draft:{targetId}"));

        public Task<ChangeSetTargetOperationResult> RollbackAsync(
            int tenantId,
            int ownerId,
            string targetId,
            string rollbackReference,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChangeSetTargetOperationResult(true, NewRevision: "deleted"));

        public Task<ChangeSetTargetOperationResult> PromoteAsync(
            int tenantId,
            int ownerId,
            string targetId,
            string proposedRevision,
            string changeSetId,
            CancellationToken cancellationToken = default)
        {
            PromotionTenantId = tenantId;
            PromotionOwnerId = ownerId;
            Promoted = true;
            return Task.FromResult(new ChangeSetTargetOperationResult(true, NewRevision: "1"));
        }
    }

    private sealed class TestDbData(DbContext context) : NcfDbData
    {
        public override DbContext BaseDataContext => context;
        public override void CloseConnection() { }
    }
}
