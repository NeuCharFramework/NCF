using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Ncf.Shared.Abstractions.Security;
using Senparc.Xncf.SystemManager.Domain.DatabaseModel;
using Senparc.Xncf.SystemManager.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class LoopingChangeSetEntityTests
{
    [TestMethod]
    public void Entity_PersistsDraftMetadataAndGuardsTransitions()
    {
        var descriptor = ChangeSetDescriptor.CreateDraft(
            tenantId: 11,
            ownerId: 42,
            actorId: "actor-1",
            targetType: ChangeSetTargetType.Workflow,
            targetId: "workflow-7",
            intent: "Improve safety",
            riskClass: CapabilityRiskClass.R2,
            filesOrObjects: new[] { "workflow-7", "graph" });

        var entity = new LoopingChangeSet(descriptor);
        entity.SetStatus(ChangeSetStatus.Planned);
        entity.SetStatus(ChangeSetStatus.AwaitingApproval);
        entity.SetStatus(ChangeSetStatus.Approved);
        entity.SetStatus(ChangeSetStatus.Applying);
        entity.SetStatus(ChangeSetStatus.Validating);
        entity.SetStatus(ChangeSetStatus.ReadyToPromote);
        entity.SetStatus(ChangeSetStatus.Promoted);

        Assert.AreEqual(descriptor.ChangeSetId.ToString("D"), entity.ChangeSetId);
        Assert.AreEqual(42, entity.OwnerId);
        Assert.AreEqual(ChangeSetStatus.Promoted, entity.Status);
        Assert.AreEqual(ChangeSetApprovalState.Approved, entity.ApprovalState);
        Assert.AreEqual(ChangeSetPublishState.Promoted, entity.PublishState);
        Assert.AreEqual(11, entity.TenantId);

        entity.Rollback("release-rollback-1");
        Assert.AreEqual(ChangeSetStatus.RolledBack, entity.Status);
        Assert.AreEqual(ChangeSetPublishState.RolledBack, entity.PublishState);
        Assert.AreEqual("release-rollback-1", entity.RollbackRef);
    }

    [TestMethod]
    public void Entity_RequiresSeparateApproverForHigherRiskChanges()
    {
        var descriptor = ChangeSetDescriptor.CreateDraft(
            tenantId: 11,
            ownerId: 42,
            actorId: "actor-1",
            targetType: ChangeSetTargetType.Source,
            targetId: "repo-1",
            intent: "source change",
            riskClass: CapabilityRiskClass.R3);

        var entity = new LoopingChangeSet(descriptor);
        entity.SetStatus(ChangeSetStatus.Planned);
        entity.SetStatus(ChangeSetStatus.AwaitingApproval);

        Assert.ThrowsException<InvalidOperationException>(() => entity.Approve(42));
        entity.Approve(43);

        Assert.AreEqual(ChangeSetStatus.Approved, entity.Status);
        Assert.AreEqual(ChangeSetApprovalState.Approved, entity.ApprovalState);
        Assert.AreEqual("43", entity.ApprovedBy);
        Assert.IsNotNull(entity.ApprovedAt);
    }

    [TestMethod]
    public void Evidence_StoresOnlyBoundedAuditMetadata()
    {
        var evidence = new LoopingChangeSetEvidence(
            Guid.NewGuid().ToString("D"),
            "test",
            "passed",
            "build passed",
            "sha256:abc",
            "43",
            "SystemManagerBuild",
            "tree-1");

        Assert.AreEqual("test", evidence.EvidenceType);
        Assert.AreEqual("passed", evidence.Status);
        Assert.AreEqual("sha256:abc", evidence.Fingerprint);
        Assert.AreEqual("43", evidence.ActorId);
    }

    [TestMethod]
    public void EvidenceGate_RequiresPassedValidationRecord()
    {
        var failed = new LoopingChangeSetEvidence(
            Guid.NewGuid().ToString("D"),
            "validation",
            "failed",
            "tests failed",
            null,
            "42",
            "tests",
            null);
        var passed = new LoopingChangeSetEvidence(
            Guid.NewGuid().ToString("D"),
            "validation",
            "passed",
            "tests passed",
            "sha256:test",
            "43",
            "tests",
            "tree-1");

        Assert.IsFalse(LoopingChangeSetEvidenceService.HasPassedValidation(new[] { failed }));
        Assert.IsTrue(LoopingChangeSetEvidenceService.HasPassedValidation(new[] { failed, passed }));
    }

    [TestMethod]
    public void Feedback_StoresBoundedTenantOwnerAndEvidenceReferences()
    {
        var record = LoopFeedbackRecord.Create(
            tenantId: 11,
            ownerId: 42,
            targetId: "page-1",
            targetType: ChangeSetTargetType.PivotPage,
            category: "runtime",
            summary: "Preview reported a bounded validation warning.",
            source: LoopFeedbackSource.Runtime,
            severity: LoopFeedbackSeverity.Warning,
            disposition: LoopFeedbackDisposition.CreateProposal,
            evidenceId: "evidence-1");
        var entity = new LoopFeedback(record);

        Assert.AreEqual(11, entity.TenantId);
        Assert.AreEqual(42, entity.OwnerId);
        Assert.AreEqual("evidence-1", entity.EvidenceId);
        Assert.AreEqual(LoopFeedbackDisposition.CreateProposal, entity.Disposition);
    }

    [TestMethod]
    public void ProposalService_SuggestsCandidatesWithoutEnablingAutomaticPublish()
    {
        var feedback = new LoopFeedback(
            LoopFeedbackRecord.Create(
                11,
                42,
                "page-1",
                ChangeSetTargetType.PivotPage,
                "runtime",
                "A bounded runtime warning occurred.",
                LoopFeedbackSource.Runtime,
                LoopFeedbackSeverity.Warning,
                LoopFeedbackDisposition.CreateProposal));
        var proposal = new LoopProposalService().Suggest(new[] { feedback }).Single();

        Assert.AreEqual(42, proposal.OwnerId);
        Assert.IsTrue(proposal.HumanApprovalRequired);
        Assert.AreEqual(ChangeSetTargetType.PivotPage, proposal.TargetType);
    }
}
