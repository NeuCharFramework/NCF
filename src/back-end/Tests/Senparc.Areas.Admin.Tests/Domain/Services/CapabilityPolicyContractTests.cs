using Senparc.Ncf.Shared.Abstractions.Security;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class CapabilityPolicyContractTests
{
    [TestMethod]
    public void CapabilityContext_NormalizesTrustedValuesAndCopiesFieldScope()
    {
        var context = CapabilityContext.Create(
            tenantId: 11,
            tenantKey: " tenant-a ",
            actorType: CapabilityActorType.Workflow,
            actorId: " workflow-7 ",
            ownerId: 42,
            sessionId: " session-1 ",
            workspaceId: " workspace-1 ",
            moduleUid: " module-1 ",
            pivotUid: " pivot-1 ",
            capabilityKey: " ncf.workflow.execute ",
            action: CapabilityAction.Execute,
            channel: CapabilityChannel.Workflow,
            objectId: " workflow-7 ",
            fieldScope: new[] { " output ", "output", "" },
            riskClass: CapabilityRiskClass.R2,
            correlationId: " correlation-1 ");

        Assert.AreEqual("tenant-a", context.TenantKey);
        Assert.AreEqual("workflow-7", context.ActorId);
        Assert.AreEqual("ncf.workflow.execute", context.CapabilityKey);
        Assert.AreEqual("workflow-7", context.ObjectId);
        CollectionAssert.AreEquivalent(new[] { "output" }, context.FieldScope.ToArray());
        Assert.AreEqual(CapabilityRiskClass.R2, context.RiskClass);
    }

    [TestMethod]
    public async Task DenyByDefaultEvaluator_DoesNotGrantUnknownCapability()
    {
        var context = CapabilityContext.Create(
            tenantId: 11,
            tenantKey: "tenant-a",
            actorType: CapabilityActorType.User,
            actorId: "42",
            ownerId: 42,
            sessionId: null,
            workspaceId: null,
            moduleUid: "module-1",
            pivotUid: null,
            capabilityKey: "ncf.workflow.execute",
            action: CapabilityAction.Execute,
            channel: CapabilityChannel.Api);

        var decision = await new DenyByDefaultCapabilityPolicyEvaluator()
            .EvaluateAsync(context);

        Assert.IsFalse(decision.Allowed);
        Assert.AreEqual("policy.denied.no-provider", decision.DecisionCode);
        Assert.AreEqual("deny-by-default.v1", decision.PolicyVersion);
        Assert.IsFalse(decision.CapabilityMatched);
    }
}
