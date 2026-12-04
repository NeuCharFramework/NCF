using Senparc.Ncf.Shared.Abstractions.Looping;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class SourceLoopContractTests
{
    [TestMethod]
    public void SourceLoopPolicy_IsDenyByDefaultAndNormalizesLimits()
    {
        var policy = new SourceLoopSafetyPolicy
        {
            AutomaticMergeAllowed = true,
            MainProcessExecutionAllowed = true,
            MaxChangedFiles = -1,
            MaxChangedBytes = long.MaxValue
        }.Normalize();

        Assert.IsTrue(policy.TargetWriteRequiresApproval);
        Assert.IsFalse(policy.AutomaticMergeAllowed);
        Assert.IsFalse(policy.MainProcessExecutionAllowed);
        Assert.AreEqual(200, policy.MaxChangedFiles);
        Assert.AreEqual(50 * 1024 * 1024, policy.MaxChangedBytes);
    }

    [TestMethod]
    public void WorkspaceDescriptor_BindsChangeSetAndRejectsOversizedDiff()
    {
        var changeSetId = Guid.NewGuid();
        var descriptor = SourceLoopWorkspaceDescriptor.Create(
            changeSetId,
            tenantId: 11,
            ownerId: 42,
            workspaceId: " workspace-1 ",
            targetKind: SourceLoopTargetKind.XncfModule,
            targetId: " module-1 ",
            baseRevision: " abc123 ",
            changedFiles: new[] { " A.cs ", "A.cs", "B.cs" },
            changedBytes: 1024);

        Assert.AreEqual(changeSetId, descriptor.ChangeSetId);
        Assert.AreEqual("workspace-1", descriptor.WorkspaceId);
        Assert.AreEqual("abc123", descriptor.BaseRevision);
        CollectionAssert.AreEquivalent(new[] { "A.cs", "B.cs" }, descriptor.ChangedFiles.ToArray());
        Assert.IsFalse(descriptor.Policy.AutomaticMergeAllowed);

        Assert.ThrowsException<InvalidOperationException>(() =>
            SourceLoopWorkspaceDescriptor.Create(
                Guid.NewGuid(),
                11,
                42,
                "workspace-2",
                SourceLoopTargetKind.XncfModule,
                "module-1",
                "abc",
                changedFiles: Enumerable.Range(1, 201).Select(index => $"{index}.cs")));
    }

    [TestMethod]
    public void DiffArtifact_NormalizesPathsHashesAndEvidenceWithoutStoringContent()
    {
        var artifact = SourceLoopDiffArtifact.Create(
            Guid.NewGuid(),
            " base ",
            " proposed ",
            new[]
            {
                SourceLoopChangedFile.Create(
                    @"src\Module\Feature.cs",
                    SourceLoopChangeKind.Modified,
                    " OLD ",
                    " NEW ",
                    additions: 4,
                    deletions: 1)
            },
            new[] { " evidence-1 ", "evidence-1" },
            changedBytes: 128);

        Assert.AreEqual("base", artifact.BaseRevision);
        Assert.AreEqual("proposed", artifact.ProposedRevision);
        Assert.AreEqual("src/Module/Feature.cs", artifact.Files[0].RelativePath);
        Assert.AreEqual("old", artifact.Files[0].OldSha256);
        CollectionAssert.AreEquivalent(new[] { "evidence-1" }, artifact.ValidationEvidenceIds.ToArray());

        Assert.ThrowsException<ArgumentException>(() =>
            SourceLoopChangedFile.Create("../outside.cs", SourceLoopChangeKind.Added));
    }

    [TestMethod]
    public void ReviewArtifact_RequiresEvidenceAndRejectsAutomaticMerge()
    {
        var artifact = SourceLoopReviewArtifact.Create(
            Guid.NewGuid(),
            SourceLoopReviewArtifactKind.LocalDiff,
            "workspace-1",
            "base",
            "proposed",
            new[] { "validation-1" },
            branchName: "codex/source-loop-1");

        Assert.IsFalse(artifact.AutomaticMergeAllowed);
        CollectionAssert.AreEqual(
            new[] { "validation-1" },
            artifact.ValidationEvidenceIds.ToArray());
        Assert.ThrowsException<InvalidOperationException>(() =>
            SourceLoopReviewArtifact.Create(
                Guid.NewGuid(),
                SourceLoopReviewArtifactKind.PullRequest,
                "workspace-2",
                "base",
                "proposed",
                automaticMergeAllowed: true));
    }

    [TestMethod]
    public void Feedback_CreatesHumanApprovedProposalWithoutAutomaticPublish()
    {
        var feedback = LoopFeedbackRecord.Create(
            tenantId: 11,
            ownerId: 42,
            targetId: "job-1",
            targetType: ChangeSetTargetType.Source,
            category: "build",
            summary: "Sandbox validation reported a bounded failure.",
            source: LoopFeedbackSource.Sandbox,
            severity: LoopFeedbackSeverity.Error,
            disposition: LoopFeedbackDisposition.CreateProposal);
        var proposal = LoopIterationProposal.Create(feedback, "Regenerate the isolated source candidate.");
        var policy = new LoopFeedbackPolicy().Normalize();

        Assert.AreEqual(feedback.FeedbackId, proposal.ParentFeedbackId);
        Assert.IsTrue(proposal.HumanApprovalRequired);
        Assert.IsTrue(policy.AutomaticProposalAllowed);
        Assert.IsFalse(policy.AutomaticPublishAllowed);
        Assert.IsFalse(policy.AutomaticMergeAllowed);
        Assert.IsFalse(policy.AutomaticRollbackAllowed);
    }

    [TestMethod]
    public void TemplateProjectionProvenance_BindsSourceTargetAndPackageMap()
    {
        var provenance = TemplateProjectionProvenance.Create(
            "tools/NcfWebAdminBaseline",
            " source-commit ",
            " manifest-sha256 ",
            "../NCF",
            " target-commit ",
            new[]
            {
                new KeyValuePair<string, string>("Senparc.Xncf.NeuCharChat", "1.0.0"),
                new KeyValuePair<string, string>("senparc.xncf.neuchar", "1.0.1")
            },
            "passed");

        Assert.AreEqual("source-commit", provenance.SourceCommit);
        Assert.AreEqual("target-commit", provenance.TargetCommit);
        Assert.AreEqual("1.0.1", provenance.PackageVersionMap["Senparc.Xncf.NeuCharChat"]);
        Assert.AreEqual("passed", provenance.ProjectionCheckResult);
    }
}
