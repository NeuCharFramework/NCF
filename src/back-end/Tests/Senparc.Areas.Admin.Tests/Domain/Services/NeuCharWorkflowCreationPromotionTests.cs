using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Core.Models;
using Senparc.Xncf.NeuCharWorkflow.ACL;
using Senparc.Xncf.NeuCharWorkflow.Domain.Models.DatabaseModel;
using Senparc.Xncf.NeuCharWorkflow.Domain.Services;
using Senparc.Xncf.NeuCharWorkflow.Models;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharWorkflowCreationPromotionTests
{
    [TestMethod]
    public async Task Promotion_CreatesDisabledWorkflowAndConsumesDraft()
    {
        var databaseName = Guid.NewGuid().ToString("N");
        await using var context = CreateContext(databaseName, 11);
        EntitySetKeys.TryLoadSetInfo(typeof(NeuCharWorkflowSenparcEntities_Sqlite));

        var draft = new NeuCharWorkflowDraft(
            11,
            42,
            null,
            0,
            "Imported",
            "Draft",
            "{\"nodes\":[],\"edges\":[]}",
            "manual",
            "{}",
            3,
            "import",
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(7));
        context.Add(draft);
        await context.SaveChangesAsync();

        var handler = CreateHandler(context);
        var crossTenant = await handler.PromoteAsync(
            12,
            42,
            draft.Id.ToString(),
            draft.DraftRevision.ToString(),
            Guid.NewGuid().ToString("D"));
        Assert.IsFalse(crossTenant.Success);

        var crossOwner = await handler.PromoteAsync(
            11,
            43,
            draft.Id.ToString(),
            draft.DraftRevision.ToString(),
            Guid.NewGuid().ToString("D"));
        Assert.IsFalse(crossOwner.Success);

        var result = await handler.PromoteAsync(
            11,
            42,
            draft.Id.ToString(),
            draft.DraftRevision.ToString(),
            Guid.NewGuid().ToString("D"));

        Assert.IsTrue(result.Success, result.ErrorMessage);
        Assert.IsTrue(int.TryParse(result.NewRevision, out _));

        await using var verify = CreateContext(databaseName, 11);
        var workflow = await verify.Set<NeuCharWorkflow>().SingleAsync();
        var persistedDraft = await verify.Set<NeuCharWorkflowDraft>().SingleAsync();
        var version = await verify.Set<NeuCharWorkflowVersion>().SingleAsync();
        Assert.AreEqual(11, workflow.TenantId);
        Assert.AreEqual(42, workflow.AdminUserId);
        Assert.IsFalse(workflow.Enabled);
        Assert.IsTrue(persistedDraft.IsDeleted);
        Assert.AreEqual(workflow.Id, persistedDraft.WorkflowId);
        Assert.AreEqual("proposal-promoted", version.SaveSource);
    }

    [TestMethod]
    public async Task Rollback_RejectsWorkflowThatAlreadyHasExecutionEvidence()
    {
        var databaseName = Guid.NewGuid().ToString("N");
        await using var context = CreateContext(databaseName, 11);
        EntitySetKeys.TryLoadSetInfo(typeof(NeuCharWorkflowSenparcEntities_Sqlite));
        var draft = new NeuCharWorkflowDraft(
            11,
            42,
            null,
            0,
            "Imported",
            null,
            "{\"nodes\":[],\"edges\":[]}",
            "manual",
            "{}",
            3,
            "replay-copy",
            DateTime.UtcNow,
            DateTime.UtcNow.AddDays(7));
        context.Add(draft);
        await context.SaveChangesAsync();

        var handler = CreateHandler(context);
        var promoted = await handler.PromoteAsync(
            11,
            42,
            draft.Id.ToString(),
            draft.DraftRevision.ToString(),
            Guid.NewGuid().ToString("D"));
        Assert.IsTrue(promoted.Success, promoted.ErrorMessage);
        var workflowId = int.Parse(await GetWorkflowIdAsync(context));

        context.Add(new NeuCharWorkflowExecutionLog(
            workflowId,
            "Imported",
            Guid.NewGuid().ToString("N")));
        await context.SaveChangesAsync();

        var rollback = await handler.RollbackAsync(
            11,
            42,
            draft.Id.ToString(),
            $"workflow-created:{workflowId}");
        Assert.IsFalse(rollback.Success);
        StringAssert.Contains(rollback.ErrorMessage!, "execution");
    }

    private static NeuCharWorkflowCreationChangeSetTargetHandler CreateHandler(
        NeuCharWorkflowSenparcEntities_Sqlite context)
    {
        var data = new TestDbData(context);
        var provider = new ServiceCollection().BuildServiceProvider();
        return new NeuCharWorkflowCreationChangeSetTargetHandler(
            new NeuCharWorkflowService(new NeuCharWorkflowRepository(data), provider),
            new NeuCharWorkflowDraftService(new NeuCharWorkflowDraftRepository(data), provider),
            new NeuCharWorkflowVersionService(new NeuCharWorkflowVersionRepository(data), provider),
            new NeuCharWorkflowExecutionLogService(new NeuCharWorkflowExecutionLogRepository(data), provider),
            new NeuCharWorkflowChatMessageService(new NeuCharWorkflowChatMessageRepository(data), provider));
    }

    private static async Task<string> GetWorkflowIdAsync(
        NeuCharWorkflowSenparcEntities_Sqlite context) =>
        (await context.Set<NeuCharWorkflow>().SingleAsync()).Id.ToString();

    private static NeuCharWorkflowSenparcEntities_Sqlite CreateContext(
        string databaseName,
        int tenantId)
    {
        var options = new DbContextOptionsBuilder<NeuCharWorkflowSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        var context = new NeuCharWorkflowSenparcEntities_Sqlite(options);
        context.SetMultiTenantEnable(true);
        context.TenantInfo = new RequestTenantInfo { Id = tenantId, TenantKey = $"tenant-{tenantId}" };
        context.TenantInfo.TryMatch(true);
        return context;
    }

    private sealed class TestDbData(DbContext context) : NcfDbData
    {
        public override DbContext BaseDataContext => context;
        public override void CloseConnection() { }
    }
}
