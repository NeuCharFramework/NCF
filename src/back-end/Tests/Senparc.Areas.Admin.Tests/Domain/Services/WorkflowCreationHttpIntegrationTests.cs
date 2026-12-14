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
using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Xncf.AreaBase.Admin.Filters;
using Senparc.Xncf.NeuCharWorkflow.ACL;
using Senparc.Xncf.NeuCharWorkflow.Domain.Models.DatabaseModel;
using Senparc.Xncf.NeuCharWorkflow.Domain.Services;
using Senparc.Xncf.NeuCharWorkflow.Models;
using Senparc.Xncf.SystemManager.ACL.Repository;
using Senparc.Xncf.SystemManager.Domain.DatabaseModel;
using Senparc.Xncf.SystemManager.Domain.Services;
using Senparc.Xncf.SystemManager.OHS.Local.AppService;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class WorkflowCreationHttpIntegrationTests
{
    [TestMethod]
    public async Task AuthenticatedChangeSetPromotionCreatesRealWorkflow()
    {
        Senparc.Ncf.Core.Register.TryRegisterMiniCore();
        var oldLogCacheMinutes = SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes;
        SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = 0;
        SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;

        var systemOptions = new DbContextOptionsBuilder<SystemManagerSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var workflowOptions = new DbContextOptionsBuilder<NeuCharWorkflowSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var systemContext = new SystemManagerSenparcEntities_Sqlite(systemOptions);
        await using var workflowContext = new NeuCharWorkflowSenparcEntities_Sqlite(workflowOptions);
        var tenant = new RequestTenantInfo { Id = 11, TenantKey = "tenant-11" };
        tenant.TryMatch(true);
        systemContext.SetMultiTenantEnable(true);
        workflowContext.SetMultiTenantEnable(true);
        systemContext.TenantInfo = tenant;
        workflowContext.TenantInfo = tenant;
        EntitySetKeys.TryLoadSetInfo(typeof(SystemManagerSenparcEntities_Sqlite));
        EntitySetKeys.TryLoadSetInfo(typeof(NeuCharWorkflowSenparcEntities_Sqlite));

        var draft = new NeuCharWorkflowDraft(
            11,
            42,
            null,
            0,
            "HTTP Workflow",
            "created through HTTP",
            "{\"nodes\":[],\"edges\":[]}",
            "manual",
            "{}",
            3,
            "proposal",
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(7));
        workflowContext.Add(draft);
        await workflowContext.SaveChangesAsync();

        var adminProvider = new MutableAdminWorkContextProvider();
        var systemData = new TestDbData(systemContext);
        var workflowData = new TestDbData(workflowContext);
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
        WebApiEngine.ApiAssemblyNames[group.Key] = "WorkflowCreationHttp_" + Guid.NewGuid().ToString("N");
        // The reviewer queue is an authenticated ChangeSet endpoint in addition
        // to the draft, transition, evidence, and lookup operations.
        Assert.AreEqual(6, await engine.BuildWebApi(group));
        var apiAssembly = engine.GetApiAssembly(group.Key);

        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Services.AddSingleton<IAdminWorkContextProvider>(adminProvider);
        builder.Services.AddSingleton(tenant);
        builder.Services.AddSingleton<NcfDbData>(systemData);
        builder.Services.AddSingleton<INcfDbData>(systemData);
        builder.Services.AddSingleton<ILoopingChangeSetRepository>(
            new LoopingChangeSetRepository(systemData));
        builder.Services.AddSingleton<ILoopingChangeSetEvidenceRepository>(
            new LoopingChangeSetEvidenceRepository(systemData));
        builder.Services.AddSingleton<INeuCharWorkflowRepository>(
            new NeuCharWorkflowRepository(workflowData));
        builder.Services.AddSingleton<INeuCharWorkflowDraftRepository>(
            new NeuCharWorkflowDraftRepository(workflowData));
        builder.Services.AddSingleton<INeuCharWorkflowVersionRepository>(
            new NeuCharWorkflowVersionRepository(workflowData));
        builder.Services.AddSingleton<INeuCharWorkflowExecutionLogRepository>(
            new NeuCharWorkflowExecutionLogRepository(workflowData));
        builder.Services.AddSingleton<INeuCharWorkflowChatMessageRepository>(
            new NeuCharWorkflowChatMessageRepository(workflowData));
        builder.Services.AddSingleton<NeuCharWorkflowService>();
        builder.Services.AddSingleton<NeuCharWorkflowDraftService>();
        builder.Services.AddSingleton<NeuCharWorkflowVersionService>();
        builder.Services.AddSingleton<NeuCharWorkflowExecutionLogService>();
        builder.Services.AddSingleton<NeuCharWorkflowChatMessageService>();
        builder.Services.AddSingleton<NeuCharWorkflowCreationChangeSetTargetHandler>();
        builder.Services.AddSingleton<IChangeSetTargetHandler>(sp =>
            sp.GetRequiredService<NeuCharWorkflowCreationChangeSetTargetHandler>());
        builder.Services.AddSingleton<IChangeSetTargetPromoter>(sp =>
            sp.GetRequiredService<NeuCharWorkflowCreationChangeSetTargetHandler>());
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
            options.AddPolicy(NcfAuthorizationPolicyNames.AdminOnly,
                policy => policy.RequireAuthenticatedUser()));
        await using var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapControllers();
        await app.StartAsync();

        try
        {
            var targetState = await app.Services
                .GetRequiredService<NeuCharWorkflowCreationChangeSetTargetHandler>()
                .GetCurrentAsync(11, 42, draft.Id.ToString());
            Assert.IsNotNull(targetState);
            Assert.AreEqual(draft.DraftRevision.ToString(), targetState!.CurrentRevision);

            var address = app.Services.GetRequiredService<IServer>()
                .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var client = new HttpClient { BaseAddress = new Uri(address) };
            const string path =
                "/api/Senparc.Xncf.SystemManager/LoopingChangeSetAppService/" +
                "Xncf.SystemManager_LoopingChangeSetAppService.";

            using var unauthorized = await client.PostAsJsonAsync(path + "CreateDraft",
                new
                {
                    targetType = ChangeSetTargetType.WorkflowCreation,
                    targetId = draft.Id.ToString(),
                    intent = "create"
                });
            Assert.AreEqual(HttpStatusCode.Unauthorized, unauthorized.StatusCode);

            client.DefaultRequestHeaders.Add("X-Test-User", "42");
            adminProvider.AdminUserId = 42;
            var created = await PostAsync(path + "CreateDraft", new
            {
                targetType = ChangeSetTargetType.WorkflowCreation,
                targetId = draft.Id.ToString(),
                intent = "create",
                baseRevision = draft.DraftRevision.ToString(),
                proposedRevision = draft.DraftRevision.ToString()
            });
            var changeSetId = created.GetProperty("data").GetProperty("changeSetId").GetGuid();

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
                summary = "Real Workflow creation validation passed.",
                testName = "WorkflowCreationHttpIntegration"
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

            var workflow = await workflowContext.Set<NeuCharWorkflow>().SingleAsync();
            Assert.AreEqual(11, workflow.TenantId);
            Assert.AreEqual(42, workflow.AdminUserId);
            Assert.IsFalse(workflow.Enabled);
            var persistedDraft = await workflowContext.Set<NeuCharWorkflowDraft>().SingleAsync();
            Assert.IsTrue(persistedDraft.IsDeleted);
            Assert.AreEqual(workflow.Id, persistedDraft.WorkflowId);

            async Task<JsonElement> PostAsync(string url, object body)
            {
                using var response = await client.PostAsJsonAsync(url, body);
                var text = await response.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, text);
                using var document = JsonDocument.Parse(text);
                Assert.IsTrue(document.RootElement.GetProperty("success").GetBoolean(), text);
                return document.RootElement.Clone();
            }
        }
        finally
        {
            await app.StopAsync();
            SiteConfig.SenparcCoreSetting.RequestTempLogCacheMinutes = oldLogCacheMinutes;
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
                return Task.FromResult(AuthenticateResult.NoResult());

            var identity = new ClaimsIdentity(
                [
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, $"admin-{userId}"),
                    new Claim(ClaimTypes.Role, "administrator")
                ],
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
