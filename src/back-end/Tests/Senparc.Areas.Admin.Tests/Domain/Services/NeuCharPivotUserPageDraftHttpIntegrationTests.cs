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
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moq;
using Senparc.Areas.Admin.ACL;
using Senparc.Areas.Admin.Domain.Models;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Areas.Admin.Domain.Cache;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Areas.Admin.OHS.Local.AppService;
using Senparc.CO2NET;
using Senparc.CO2NET.ApiBind;
using Senparc.CO2NET.WebApi;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.Authorization;
using Senparc.Ncf.Core.Config;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Database;
using Senparc.Ncf.Repository;
using Senparc.Ncf.Service;
using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Ncf.XncfBase;
using Senparc.Ncf.XncfBase.FunctionRenders;
using Senparc.Xncf.AreaBase.Admin.Filters;
using Senparc.Xncf.SystemManager.ACL.Repository;
using Senparc.Xncf.SystemManager.Domain.DatabaseModel;
using Senparc.Xncf.SystemManager.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class NeuCharPivotUserPageDraftHttpIntegrationTests
{
    [TestMethod]
    public async Task UserDraftApi_CreatesNamespacedDraftAndValidationChangeSet()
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

        var tenant = Tenant(11);
        var adminOptions = new DbContextOptionsBuilder<AdminSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        var systemOptions = new DbContextOptionsBuilder<SystemManagerSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var adminContext = new AdminSenparcEntities_Sqlite(adminOptions);
        await using var systemContext = new SystemManagerSenparcEntities_Sqlite(systemOptions);
        adminContext.SetMultiTenantEnable(true);
        systemContext.SetMultiTenantEnable(true);
        adminContext.TenantInfo = tenant;
        systemContext.TenantInfo = tenant;
        EntitySetKeys.TryLoadSetInfo(typeof(AdminSenparcEntities_Sqlite));
        EntitySetKeys.TryLoadSetInfo(typeof(SystemManagerSenparcEntities_Sqlite));

        var adminData = new TestDbData(adminContext);
        var systemData = new TestDbData(systemContext);
        using var emptyProvider = new ServiceCollection().BuildServiceProvider();
        var pageService = new NeuCharPivotPageService(
            new NeuCharPivotPageRepository(adminData),
            new NeuCharPivotPageRevisionService(
                new NeuCharPivotPageRevisionRepository(adminData),
                emptyProvider),
            emptyProvider);
        var moduleRepository = new Mock<IRepositoryBase<XncfModule>>();
        var moduleService = new XncfModuleService(moduleRepository.Object, emptyProvider);
        var functionPolicy = new NeuCharFunctionProvitAccessService(
            new Mock<INeuCharFunctionProvitAccessRepository>().Object,
            emptyProvider,
            new FullNeuCharFunctionProvitAccessCache(adminData));

        var appServiceType = typeof(NeuCharPivotUserPageAppService);
        var bindings = new ApiBindInfoCollection();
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
            "PivotUserPageDraftHttp_" + Guid.NewGuid().ToString("N");
        try
        {
            Assert.AreEqual(7, await engine.BuildWebApi(group));
            var apiAssembly = engine.GetApiAssembly(group.Key);
            var controller = apiAssembly.GetTypes()
                .Single(type => typeof(ControllerBase).IsAssignableFrom(type));
            var action = controller.GetMethods()
                .Single(method =>
                    method.GetCustomAttributes(typeof(HttpPostAttribute), true).Length > 0 &&
                    method.GetCustomAttributes(typeof(RouteAttribute), true)
                        .Cast<RouteAttribute>()
                        .Any(item => item.Template?.Contains(
                            "CreateDraft", StringComparison.OrdinalIgnoreCase) == true));
            var route = action.GetCustomAttributes(typeof(RouteAttribute), true)
                .Cast<RouteAttribute>()
                .Select(item => item.Template)
                .Single(item => !string.IsNullOrWhiteSpace(item));

            var builder = WebApplication.CreateBuilder();
            builder.WebHost.UseUrls("http://127.0.0.1:0");
            builder.Logging.ClearProviders();
            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSingleton(tenant);
            builder.Services.AddSingleton<NcfDbData>(systemData);
            builder.Services.AddSingleton<INcfDbData>(systemData);
            builder.Services.AddSingleton<NeuCharPivotPageService>(pageService);
            builder.Services.AddSingleton<NeuCharFunctionService>();
            builder.Services.AddSingleton<NeuCharFunctionProvitAccessService>(functionPolicy);
            builder.Services.AddSingleton<XncfModuleService>(moduleService);
            builder.Services.AddSingleton<NeuCharPivotPublishedFunctionUserAuthorizationService>();
            builder.Services.AddSingleton<LoopingChangeSetEvidenceService>();
            builder.Services.AddSingleton<NeuCharPivotPageChangeSetTargetHandler>();
            builder.Services.AddSingleton<IChangeSetTargetHandler>(
                serviceProvider => serviceProvider.GetRequiredService<
                    NeuCharPivotPageChangeSetTargetHandler>());
            builder.Services.AddSingleton<IChangeSetTargetPromoter>(
                serviceProvider => serviceProvider.GetRequiredService<
                    NeuCharPivotPageChangeSetTargetHandler>());
            builder.Services.AddSingleton<LoopingChangeSetService>();
            builder.Services.AddSingleton<ILoopingChangeSetRepository>(
                new LoopingChangeSetRepository(systemData));
            builder.Services.AddSingleton<ILoopingChangeSetEvidenceRepository>(
                new LoopingChangeSetEvidenceRepository(systemData));
            builder.Services.AddSingleton<IStringLocalizer<AdminResource>>(
                new TestLocalizer());
            builder.Services.AddSingleton<NeuCharPivotUserPageAppService>();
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
                using var anonymous = await client.PostAsJsonAsync(
                    route,
                    new
                    {
                        definitionJson = DefinitionJson()
                    });
                Assert.AreEqual(HttpStatusCode.Unauthorized, anonymous.StatusCode);

                client.DefaultRequestHeaders.Add("X-Test-User", "42");
                client.DefaultRequestHeaders.Add("X-Test-Tenant", "tenant-11");
                using var response = await client.PostAsJsonAsync(
                    route,
                    new
                    {
                        definitionJson = DefinitionJson()
                    });
                var text = await response.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.OK, response.StatusCode, text);
                using var document = JsonDocument.Parse(text);
                Assert.IsTrue(document.RootElement.GetProperty("success").GetBoolean(), text);

                var page = await adminContext.Set<NeuCharPivotPage>().SingleAsync();
                var revision = await adminContext.Set<NeuCharPivotPageRevision>().SingleAsync();
                var changeSet = await systemContext.Set<LoopingChangeSet>().SingleAsync();
                var evidence = await systemContext.Set<LoopingChangeSetEvidence>().SingleAsync();
                Assert.AreEqual(NeuCharPivotPageOwnerType.User, page.OwnerType);
                Assert.AreEqual(42, page.OwnerId);
                Assert.AreEqual(NeuCharPivotPageRevisionStatus.Draft, revision.Status);
                Assert.AreEqual("User:user-page", changeSet.TargetId);
                Assert.AreEqual(42, changeSet.OwnerId);
                Assert.AreEqual("passed", evidence.Status);

                var submitAction = apiAssembly.GetTypes()
                    .Single(type => typeof(ControllerBase).IsAssignableFrom(type))
                    .GetMethods()
                    .Single(method =>
                        method.GetCustomAttributes(typeof(HttpPostAttribute), true).Length > 0 &&
                        method.GetCustomAttributes(typeof(RouteAttribute), true)
                            .Cast<RouteAttribute>()
                            .Any(item => item.Template?.Contains(
                                "SubmitForReview", StringComparison.OrdinalIgnoreCase) == true));
                var submitRoute = submitAction.GetCustomAttributes(typeof(RouteAttribute), true)
                    .Cast<RouteAttribute>()
                    .Select(item => item.Template)
                    .Single(item => !string.IsNullOrWhiteSpace(item));
                using var submitted = await client.PostAsync(
                    $"{submitRoute}?pageKey=user-page&revision=1",
                    new StringContent(""));
                var submittedText = await submitted.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.OK, submitted.StatusCode, submittedText);
                using var submittedDocument = JsonDocument.Parse(submittedText);
                Assert.IsTrue(submittedDocument.RootElement.GetProperty("success").GetBoolean());
                Assert.AreEqual(
                    "AwaitingApproval",
                    submittedDocument.RootElement.GetProperty("data").GetProperty("status").GetString());
                Assert.AreEqual(
                    ChangeSetStatus.AwaitingApproval,
                    (await systemContext.Set<LoopingChangeSet>().SingleAsync()).Status);

                var publishAction = apiAssembly.GetTypes()
                    .Single(type => typeof(ControllerBase).IsAssignableFrom(type))
                    .GetMethods()
                    .Single(method =>
                        method.GetCustomAttributes(typeof(HttpPostAttribute), true).Length > 0 &&
                        method.GetCustomAttributes(typeof(RouteAttribute), true)
                            .Cast<RouteAttribute>()
                            .Any(item => item.Template?.Contains(
                                "PublishApproved", StringComparison.OrdinalIgnoreCase) == true));
                var publishRoute = publishAction.GetCustomAttributes(typeof(RouteAttribute), true)
                    .Cast<RouteAttribute>()
                    .Select(item => item.Template)
                    .Single(item => !string.IsNullOrWhiteSpace(item));
                using var blockedPublish = await client.PostAsync(
                    $"{publishRoute}?pageKey=user-page&revision=1",
                    new StringContent(""));
                var blockedPublishText = await blockedPublish.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.OK, blockedPublish.StatusCode, blockedPublishText);
                using var blockedPublishDocument = JsonDocument.Parse(blockedPublishText);
                Assert.IsFalse(blockedPublishDocument.RootElement.GetProperty("success").GetBoolean());

                var changeSetId = submittedDocument.RootElement
                    .GetProperty("data").GetProperty("changeSetId").GetGuid();
                var changeSets = app.Services.GetRequiredService<LoopingChangeSetService>();
                var pendingChangeSet = await changeSets.GetForApprovalAsync(changeSetId);
                Assert.IsNotNull(pendingChangeSet);
                await changeSets.ApproveAsync(pendingChangeSet!, approverId: 84);

                using var published = await client.PostAsync(
                    $"{publishRoute}?pageKey=user-page&revision=1",
                    new StringContent(""));
                var publishedText = await published.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.OK, published.StatusCode, publishedText);
                using var publishedDocument = JsonDocument.Parse(publishedText);
                Assert.IsTrue(publishedDocument.RootElement.GetProperty("success").GetBoolean());
                Assert.AreEqual(
                    "Promoted",
                    publishedDocument.RootElement.GetProperty("data").GetProperty("status").GetString());
                Assert.IsTrue((await adminContext.Set<NeuCharPivotPage>().SingleAsync())
                    .PublishedRevisionId.HasValue);

                var previewAction = apiAssembly.GetTypes()
                    .Single(type => typeof(ControllerBase).IsAssignableFrom(type))
                    .GetMethods()
                    .Single(method =>
                        method.GetCustomAttributes(typeof(HttpGetAttribute), true).Length > 0 &&
                        method.GetCustomAttributes(typeof(RouteAttribute), true)
                            .Cast<RouteAttribute>()
                            .Any(item => item.Template?.Contains("Preview",
                                StringComparison.OrdinalIgnoreCase) == true));
                var previewRoute = previewAction.GetCustomAttributes(typeof(RouteAttribute), true)
                    .Cast<RouteAttribute>()
                    .Select(item => item.Template)
                    .Single(item => !string.IsNullOrWhiteSpace(item));
                using var preview = await client.GetAsync(
                    $"{previewRoute}?pageKey=user-page&revision=1");
                var previewText = await preview.Content.ReadAsStringAsync();
                Assert.AreEqual(HttpStatusCode.OK, preview.StatusCode, previewText);
                using var previewDocument = JsonDocument.Parse(previewText);
                Assert.IsTrue(previewDocument.RootElement.GetProperty("success").GetBoolean());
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

    private static string DefinitionJson() =>
        """
        {
          "pageKey": "user-page",
          "title": "User page",
          "tenantId": 11,
          "ownerId": 42,
          "parameters": [],
          "nodes": []
        }
        """;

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
        ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (Scheme.Name == AdminAuthorizeAttribute.AuthenticationScheme)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }

            var rawUserId = Request.Headers["X-Test-User"].FirstOrDefault();
            if (!int.TryParse(rawUserId, out var userId) || userId <= 0)
            {
                return Task.FromResult(AuthenticateResult.NoResult());
            }
            var tenant = Request.Headers["X-Test-Tenant"].FirstOrDefault();
            var identity = new ClaimsIdentity(
                new[]
                {
                    new Claim(ClaimTypes.NameIdentifier, userId.ToString()),
                    new Claim(ClaimTypes.Name, $"user-{userId}"),
                    new Claim("TenantKey", tenant ?? string.Empty)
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

    private sealed class TestLocalizer : IStringLocalizer<AdminResource>
    {
        public LocalizedString this[string name] =>
            new(name, name);

        public LocalizedString this[string name, params object[] arguments] =>
            new(name, string.Format(name, arguments));

        public IEnumerable<LocalizedString> GetAllStrings(bool includeParentCultures) =>
            Array.Empty<LocalizedString>();

        public IStringLocalizer WithCulture(System.Globalization.CultureInfo culture) =>
            this;
    }
}
