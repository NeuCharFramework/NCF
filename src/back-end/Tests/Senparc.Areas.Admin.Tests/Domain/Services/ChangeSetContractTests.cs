using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Ncf.Shared.Abstractions.Security;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class ChangeSetContractTests
{
    [TestMethod]
    public void DraftChangeSet_NormalizesTargetsAndAllowsPlannedTransition()
    {
        var descriptor = ChangeSetDescriptor.CreateDraft(
            tenantId: 11,
            ownerId: 42,
            actorId: " actor-1 ",
            targetType: ChangeSetTargetType.Workflow,
            targetId: " workflow-7 ",
            intent: " Improve workflow safety ",
            riskClass: CapabilityRiskClass.R2,
            filesOrObjects: new[] { " workflow-7 ", "workflow-7", "graph" });

        var planned = descriptor.WithStatus(ChangeSetStatus.Planned);

        Assert.AreEqual("actor-1", descriptor.ActorId);
        Assert.AreEqual("workflow-7", descriptor.TargetId);
        CollectionAssert.AreEquivalent(new[] { "workflow-7", "graph" }, descriptor.FilesOrObjects.ToArray());
        Assert.AreEqual(ChangeSetStatus.Planned, planned.Status);
    }

    [TestMethod]
    public void ChangeSetLifecycle_RejectsSkippingApprovalAndPublishGates()
    {
        var descriptor = ChangeSetDescriptor.CreateDraft(
            tenantId: 11,
            ownerId: 42,
            actorId: "actor-1",
            targetType: ChangeSetTargetType.Source,
            targetId: "repo-1",
            intent: "change",
            riskClass: CapabilityRiskClass.R4);

        Assert.ThrowsException<InvalidOperationException>(() =>
            descriptor.WithStatus(ChangeSetStatus.Promoted));
        Assert.IsFalse(ChangeSetLifecycle.CanTransition(
            ChangeSetStatus.Applying,
            ChangeSetStatus.Promoted));
    }
}
