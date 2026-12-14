using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Database;
using Senparc.Ncf.Repository;
using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Ncf.Shared.Abstractions.Security;
using Senparc.Xncf.SystemManager.ACL.Repository;
using Senparc.Xncf.SystemManager.Domain.DatabaseModel;
using Senparc.Xncf.SystemManager.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class LoopingChangeSetTenantOwnerIntegrationTests
{
    [TestMethod]
    public async Task GetOwnedAsync_IsolatesBothTenantAndOwner()
    {
        Senparc.Ncf.Core.Config.SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        EntitySetKeys.TryLoadSetInfo(typeof(SystemManagerSenparcEntities_Sqlite));

        var databaseName = Guid.NewGuid().ToString("N");
        await using var tenant11 = CreateContext(databaseName, 11);
        await using var tenant22 = CreateContext(databaseName, 22);
        using var provider = new ServiceCollection().BuildServiceProvider();

        var first = await CreateAsync(tenant11, provider, 11, 42, "agent-11");
        var second = await CreateAsync(tenant22, provider, 22, 43, "agent-22");

        var firstService = CreateService(tenant11, provider);
        var secondService = CreateService(tenant22, provider);

        Assert.IsNotNull(await firstService.GetOwnedAsync(Guid.Parse(first.ChangeSetId), 42));
        Assert.IsNull(await firstService.GetOwnedAsync(Guid.Parse(first.ChangeSetId), 43));
        Assert.IsNull(await firstService.GetOwnedAsync(Guid.Parse(second.ChangeSetId), 43));
        Assert.IsNotNull(await secondService.GetOwnedAsync(Guid.Parse(second.ChangeSetId), 43));
        Assert.IsNull(await secondService.GetOwnedAsync(Guid.Parse(second.ChangeSetId), 42));
    }

    [TestMethod]
    public async Task ApprovalEvidenceAndPromotion_RequireSeparateOwnerAndPreserveTenant()
    {
        Senparc.Ncf.Core.Config.SiteConfig.SenparcCoreSetting.EnableMultiTenant = true;
        EntitySetKeys.TryLoadSetInfo(typeof(SystemManagerSenparcEntities_Sqlite));
        await using var context = CreateContext(Guid.NewGuid().ToString("N"), 11);
        using var provider = new ServiceCollection().BuildServiceProvider();
        var target = new FakeTargetHandler();
        var service = CreateService(context, provider, target);
        var evidence = new LoopingChangeSetEvidenceService(
            new LoopingChangeSetEvidenceRepository(new TestDbData(context)),
            provider);
        var descriptor = ChangeSetDescriptor.CreateDraft(
            tenantId: 11,
            ownerId: 42,
            actorId: "42",
            targetType: ChangeSetTargetType.Agent,
            targetId: "agent-7",
            intent: "integration promotion",
            riskClass: CapabilityRiskClass.R2,
            baseRevision: "base",
            proposedRevision: "next");
        var changeSet = await service.CreateDraftAsync(descriptor);

        await service.TransitionAsync(changeSet, ChangeSetStatus.Planned);
        await service.TransitionAsync(changeSet, ChangeSetStatus.AwaitingApproval);
        Assert.ThrowsException<InvalidOperationException>(
            () => changeSet.Approve(42));
        await service.ApproveAsync(changeSet, 43);
        await service.TransitionAsync(changeSet, ChangeSetStatus.Applying);
        await service.TransitionAsync(changeSet, ChangeSetStatus.Validating);
        await evidence.AddAsync(
            changeSet.ChangeSetId,
            "validation",
            "passed",
            "integration validation passed",
            null,
            "43",
            "TenantOwnerApproval",
            "base");
        await service.TransitionAsync(changeSet, ChangeSetStatus.ReadyToPromote);
        await service.PromoteAsync(changeSet);

        Assert.AreEqual(ChangeSetStatus.Promoted, changeSet.Status);
        Assert.AreEqual(11, target.TenantId);
        Assert.AreEqual(42, target.OwnerId);
        Assert.AreEqual(changeSet.ChangeSetId, target.ChangeSetId);
        Assert.IsTrue(target.Promoted);
    }

    private static async Task<LoopingChangeSet> CreateAsync(
        SystemManagerSenparcEntities_Sqlite context,
        IServiceProvider provider,
        int tenantId,
        int ownerId,
        string targetId)
    {
        var service = CreateService(context, provider);
        var descriptor = ChangeSetDescriptor.CreateDraft(
            tenantId,
            ownerId,
            ownerId.ToString(),
            ChangeSetTargetType.Agent,
            targetId,
            "tenant owner integration",
            CapabilityRiskClass.R1,
            baseRevision: "base",
            proposedRevision: "next");
        return await service.CreateDraftAsync(descriptor);
    }

    private static LoopingChangeSetService CreateService(
        SystemManagerSenparcEntities_Sqlite context,
        IServiceProvider provider,
        IChangeSetTargetHandler? target = null)
    {
        var data = new TestDbData(context);
        var evidence = new LoopingChangeSetEvidenceService(
            new LoopingChangeSetEvidenceRepository(data),
            provider);
        var handlers = target == null
            ? Array.Empty<IChangeSetTargetHandler>()
            : new[] { target };
        var promoters = target as IChangeSetTargetPromoter == null
            ? Array.Empty<IChangeSetTargetPromoter>()
            : new[] { (IChangeSetTargetPromoter)target };
        return new LoopingChangeSetService(
            new LoopingChangeSetRepository(data),
            evidence,
            handlers,
            promoters,
            provider);
    }

    private static SystemManagerSenparcEntities_Sqlite CreateContext(
        string databaseName,
        int tenantId)
    {
        var options = new DbContextOptionsBuilder<SystemManagerSenparcEntities_Sqlite>()
            .UseInMemoryDatabase(databaseName)
            .Options;
        var context = new SystemManagerSenparcEntities_Sqlite(options);
        context.SetMultiTenantEnable(true);
        context.TenantInfo = new RequestTenantInfo
        {
            Id = tenantId,
            TenantKey = $"tenant-{tenantId}"
        };
        context.TenantInfo.TryMatch(true);
        return context;
    }

    private sealed class TestDbData(DbContext context) : NcfDbData
    {
        public override DbContext BaseDataContext => context;
        public override void CloseConnection() { }
    }

    private sealed class FakeTargetHandler
        : IChangeSetTargetHandler, IChangeSetTargetPromoter
    {
        public ChangeSetTargetType TargetType => ChangeSetTargetType.Agent;
        public int TenantId { get; private set; }
        public int OwnerId { get; private set; }
        public string ChangeSetId { get; private set; } = string.Empty;
        public bool Promoted { get; private set; }

        public Task<ChangeSetTargetState?> GetCurrentAsync(
            int tenantId,
            int ownerId,
            string targetId,
            CancellationToken cancellationToken = default)
        {
            TenantId = tenantId;
            OwnerId = ownerId;
            return Task.FromResult<ChangeSetTargetState?>(
                new ChangeSetTargetState(targetId, "base", "rollback:base"));
        }

        public Task<ChangeSetTargetOperationResult> PromoteAsync(
            int tenantId,
            int ownerId,
            string targetId,
            string proposedRevision,
            string changeSetId,
            CancellationToken cancellationToken = default)
        {
            TenantId = tenantId;
            OwnerId = ownerId;
            ChangeSetId = changeSetId;
            Promoted = true;
            return Task.FromResult(new ChangeSetTargetOperationResult(true, NewRevision: proposedRevision));
        }

        public Task<ChangeSetTargetOperationResult> RollbackAsync(
            int tenantId,
            int ownerId,
            string targetId,
            string rollbackReference,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new ChangeSetTargetOperationResult(true, NewRevision: rollbackReference));
    }
}
