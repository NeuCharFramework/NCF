using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Xncf.NeuCharWorkflow.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharWorkflowRuntimeFeedbackTests
{
    [TestMethod]
    public void FailureMapper_UsesTrustedScopeAndDoesNotPersistRawError()
    {
        var runId = Guid.NewGuid();
        var record = NeuCharWorkflowRuntimeFeedback.CreateFailure(
            tenantId: 17,
            ownerId: 42,
            workflowId: 9,
            runId,
            "provider timeout; secret=do-not-persist");

        Assert.IsNotNull(record);
        Assert.AreEqual(17, record.TenantId);
        Assert.AreEqual(42, record.OwnerId);
        Assert.AreEqual("9", record.TargetId);
        Assert.AreEqual(ChangeSetTargetType.Workflow, record.TargetType);
        Assert.AreEqual(LoopFeedbackSource.Runtime, record.Source);
        Assert.AreEqual(LoopFeedbackDisposition.CreateProposal, record.Disposition);
        Assert.AreEqual(runId.ToString("N"), record.CorrelationId);
        StringAssert.Contains(record.Summary, "timeout");
        Assert.IsFalse(record.Summary.Contains("secret", StringComparison.OrdinalIgnoreCase));
        Assert.IsFalse(record.Summary.Contains("do-not-persist", StringComparison.OrdinalIgnoreCase));
    }

    [TestMethod]
    public void FailureMapper_RejectsInvalidTrustedScope()
    {
        var record = NeuCharWorkflowRuntimeFeedback.CreateFailure(
            tenantId: 1,
            ownerId: 0,
            workflowId: 9,
            Guid.NewGuid(),
            "failure");

        Assert.IsNull(record);
    }
}
