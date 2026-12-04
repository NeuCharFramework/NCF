using Senparc.Ncf.Shared.Abstractions.Security;
using Senparc.Xncf.MCP.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class McpCapabilityPolicyTests
{
    [TestMethod]
    public async Task Evaluator_AllowsOnlyScopedMcpExecuteContext()
    {
        var context = CapabilityContext.Create(
            tenantId: 11,
            tenantKey: "tenant-a",
            actorType: CapabilityActorType.System,
            actorId: null,
            ownerId: 0,
            sessionId: null,
            workspaceId: null,
            moduleUid: "Senparc.Xncf.MCP",
            pivotUid: null,
            capabilityKey: McpCapabilityPolicyEvaluator.InvokeCapability,
            action: CapabilityAction.Execute,
            channel: CapabilityChannel.Mcp,
            objectId: "7",
            riskClass: CapabilityRiskClass.R3);

        var decision = await new McpCapabilityPolicyEvaluator().EvaluateAsync(context);

        Assert.IsTrue(decision.Allowed);
        Assert.AreEqual("mcp.policy.allowed", decision.DecisionCode);
        CollectionAssert.Contains(decision.RequiredGates.ToArray(), "mcp.endpoint.tenant-scope");
    }

    [TestMethod]
    public async Task Evaluator_DeniesWrongActionOrMissingObject()
    {
        var context = CapabilityContext.Create(
            tenantId: 11,
            tenantKey: "tenant-a",
            actorType: CapabilityActorType.System,
            actorId: null,
            ownerId: 0,
            sessionId: null,
            workspaceId: null,
            moduleUid: "Senparc.Xncf.MCP",
            pivotUid: null,
            capabilityKey: McpCapabilityPolicyEvaluator.InvokeCapability,
            action: CapabilityAction.Read,
            channel: CapabilityChannel.Mcp);

        var decision = await new McpCapabilityPolicyEvaluator().EvaluateAsync(context);

        Assert.IsFalse(decision.Allowed);
        Assert.AreEqual("mcp.policy.denied.scope", decision.DecisionCode);
    }
}
