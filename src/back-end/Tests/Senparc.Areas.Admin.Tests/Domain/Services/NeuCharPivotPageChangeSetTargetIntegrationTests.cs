using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Senparc.Areas.Admin.ACL;
using Senparc.Areas.Admin.Domain.Models;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Database;
using Senparc.Ncf.Repository;
using Senparc.Ncf.Shared.Abstractions.Looping;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class NeuCharPivotPageChangeSetTargetIntegrationTests
{
    [TestMethod]
    public async Task PromotionAndRollback_KeepPublishedRevisionAndOwnerBoundary()
    {
        Senparc.Ncf.Core.Config.SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        EntitySetKeys.TryLoadSetInfo(typeof(AdminSenparcEntities_Sqlite));

        var options = new DbContextOptionsBuilder<AdminSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new AdminSenparcEntities_Sqlite(options);
        context.SetMultiTenantEnable(true);
        context.TenantInfo = new RequestTenantInfo { Id = 11, TenantKey = "tenant-11" };
        context.TenantInfo.TryMatch(true);

        using var provider = new ServiceCollection().BuildServiceProvider();
        var data = new TestDbData(context);
        var pageService = new NeuCharPivotPageService(
            new NeuCharPivotPageRepository(data),
            new NeuCharPivotPageRevisionService(
                new NeuCharPivotPageRevisionRepository(data),
                provider),
            provider);
        var handler = new NeuCharPivotPageChangeSetTargetHandler(pageService);

        var page = await pageService.CreateAsync("orders", "Orders", 42);
        var firstChangeSet = Guid.NewGuid();
        var firstRevision = await pageService.CreateDraftRevisionAsync(
            page.Id,
            "{\"pageKey\":\"orders\",\"title\":\"Orders\",\"nodes\":[]}",
            1,
            42,
            firstChangeSet);

        var firstPromotion = await handler.PromoteAsync(
            11,
            42,
            "orders",
            "1",
            firstChangeSet.ToString("D"));

        Assert.IsTrue(firstPromotion.Success);
        Assert.AreEqual(firstRevision.Revision, int.Parse(firstPromotion.NewRevision!));
        var current = await handler.GetCurrentAsync(11, 42, "orders");
        Assert.AreEqual("1", current!.CurrentRevision);
        Assert.AreEqual($"pivot-page-revision:{firstRevision.Id}", current.RollbackReference);
        Assert.IsNull(await handler.GetCurrentAsync(11, 43, "orders"));

        var secondChangeSet = Guid.NewGuid();
        var secondRevision = await pageService.CreateDraftRevisionAsync(
            page.Id,
            "{\"pageKey\":\"orders\",\"title\":\"Orders v2\",\"nodes\":[]}",
            1,
            42,
            secondChangeSet);
        var secondPromotion = await handler.PromoteAsync(
            11,
            42,
            "orders",
            "2",
            secondChangeSet.ToString("D"));

        Assert.IsTrue(secondPromotion.Success);
        var rollback = await handler.RollbackAsync(
            11,
            42,
            "orders",
            $"pivot-page-revision:{firstRevision.Id}");

        Assert.IsTrue(rollback.Success);
        Assert.AreEqual("1", rollback.NewRevision);
        var restored = await handler.GetCurrentAsync(11, 42, "orders");
        Assert.AreEqual("1", restored!.CurrentRevision);
        Assert.AreEqual($"pivot-page-revision:{firstRevision.Id}", restored.RollbackReference);

        var persistedFirst = await pageService.GetOwnedRevisionByIdAsync(page.Id, firstRevision.Id, 42);
        var persistedSecond = await pageService.GetOwnedRevisionByIdAsync(page.Id, secondRevision.Id, 42);
        Assert.AreEqual(NeuCharPivotPageRevisionStatus.Published, persistedFirst!.Status);
        Assert.AreEqual(NeuCharPivotPageRevisionStatus.Retired, persistedSecond!.Status);
    }

    [TestMethod]
    public async Task NamespacedOwnerQueries_IsolateAdminAndUserWithSameNumericId()
    {
        Senparc.Ncf.Core.Config.SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        EntitySetKeys.TryLoadSetInfo(typeof(AdminSenparcEntities_Sqlite));

        var options = new DbContextOptionsBuilder<AdminSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new AdminSenparcEntities_Sqlite(options);
        context.SetMultiTenantEnable(true);
        context.TenantInfo = new RequestTenantInfo { Id = 11, TenantKey = "tenant-11" };
        context.TenantInfo.TryMatch(true);

        using var provider = new ServiceCollection().BuildServiceProvider();
        var data = new TestDbData(context);
        var pageService = new NeuCharPivotPageService(
            new NeuCharPivotPageRepository(data),
            new NeuCharPivotPageRevisionService(
                new NeuCharPivotPageRevisionRepository(data),
                provider),
            provider);

        var adminPage = await pageService.CreateAsync("same", "Admin", 42);
        var userPage = await pageService.CreateOwnedAsync(
            "same",
            "User",
            NeuCharPivotPageOwnerType.User,
            42);

        Assert.AreEqual(adminPage.Id,
            (await pageService.GetOwnedByPageKeyAsync(
                "same",
                NeuCharPivotPageOwnerType.Admin,
                42))!.Id);
        Assert.AreEqual(userPage.Id,
            (await pageService.GetOwnedByPageKeyAsync(
                "same",
                NeuCharPivotPageOwnerType.User,
                42))!.Id);
        Assert.IsNull(await pageService.GetOwnedByPageKeyAsync(
            "same",
            NeuCharPivotPageOwnerType.User,
            43));
    }

    [TestMethod]
    public async Task UserTarget_CanBePromotedBySeparateReviewerPath()
    {
        Senparc.Ncf.Core.Config.SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        EntitySetKeys.TryLoadSetInfo(typeof(AdminSenparcEntities_Sqlite));

        var options = new DbContextOptionsBuilder<AdminSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        await using var context = new AdminSenparcEntities_Sqlite(options);
        context.SetMultiTenantEnable(true);
        context.TenantInfo = new RequestTenantInfo { Id = 11, TenantKey = "tenant-11" };
        context.TenantInfo.TryMatch(true);

        using var provider = new ServiceCollection().BuildServiceProvider();
        var data = new TestDbData(context);
        var pageService = new NeuCharPivotPageService(
            new NeuCharPivotPageRepository(data),
            new NeuCharPivotPageRevisionService(
                new NeuCharPivotPageRevisionRepository(data),
                provider),
            provider);
        var handler = new NeuCharPivotPageChangeSetTargetHandler(pageService);
        var page = await pageService.CreateOwnedAsync(
            "user-page",
            "User page",
            NeuCharPivotPageOwnerType.User,
            42);
        var changeSetId = Guid.NewGuid();
        var draft = await pageService.CreateOwnedDraftRevisionAsync(
            page.Id,
            "{\"pageKey\":\"user-page\",\"title\":\"User page\",\"nodes\":[]}",
            1,
            NeuCharPivotPageOwnerType.User,
            42,
            changeSetId);

        var current = await handler.GetCurrentAsync(
            11,
            42,
            "User:user-page");
        Assert.AreEqual("0", current!.CurrentRevision);

        var promoted = await handler.PromoteAsync(
            11,
            42,
            "User:user-page",
            draft.Revision.ToString(),
            changeSetId.ToString("D"));

        Assert.IsTrue(promoted.Success);
        Assert.AreEqual("1", promoted.NewRevision);
        Assert.IsNull(await handler.GetCurrentAsync(11, 43, "User:user-page"));
    }

    private sealed class TestDbData(DbContext context) : NcfDbData
    {
        public override DbContext BaseDataContext => context;
        public override void CloseConnection() { }
    }
}
