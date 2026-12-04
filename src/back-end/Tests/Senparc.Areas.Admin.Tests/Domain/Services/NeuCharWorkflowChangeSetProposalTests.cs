using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Xncf.NeuCharWorkflow.Domain.Models.DatabaseModel;
using Senparc.Xncf.NeuCharWorkflow.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharWorkflowChangeSetProposalTests
{
    [TestMethod]
    public void ProposedVersion_RetainsChangeSetBindingWithoutLiveWorkflowMutation()
    {
        var changeSetId = Guid.NewGuid().ToString("D");
        var version = new NeuCharWorkflowVersion(
            workflowId: 7,
            revision: 4,
            name: "Workflow",
            description: "proposal",
            graphJson: "{\"nodes\":[],\"edges\":[]}",
            enabled: false,
            triggerType: "manual",
            triggerConfigJson: "{}",
            autoSaveMinutes: 3,
            adminUserId: 42,
            tenantId: 11,
            changeSetId);

        Assert.AreEqual(changeSetId, version.ChangeSetId);
        Assert.AreEqual("proposal", version.SaveSource);
        Assert.AreEqual(4, version.Revision);
        Assert.AreEqual(11, version.TenantId);
    }

    [TestMethod]
    public void WorkflowTargetHandler_ImplementsPromotionContract()
    {
        Assert.IsTrue(typeof(IChangeSetTargetPromoter)
            .IsAssignableFrom(typeof(NeuCharWorkflowChangeSetTargetHandler)));
        var handler = new NeuCharWorkflowChangeSetTargetHandler(null!, null!);
        Assert.AreEqual(ChangeSetTargetType.Workflow, handler.TargetType);
    }

    [TestMethod]
    public void WorkflowCreationTargetHandler_UsesDedicatedCreationTargetType()
    {
        Assert.IsTrue(typeof(IChangeSetTargetPromoter)
            .IsAssignableFrom(typeof(NeuCharWorkflowCreationChangeSetTargetHandler)));
        var handler = new NeuCharWorkflowCreationChangeSetTargetHandler(
            null!, null!, null!, null!, null!);
        Assert.AreEqual(ChangeSetTargetType.WorkflowCreation, handler.TargetType);
    }

    [TestMethod]
    public void WorkflowModuleRegistration_ResolvesOneHandlerForBothChangeSetContracts()
    {
        var services = new ServiceCollection();
        services.AddScoped<Senparc.Ncf.Core.Models.INcfDbData>(_ =>
            Mock.Of<Senparc.Ncf.Core.Models.INcfDbData>());
        new Senparc.Xncf.NeuCharWorkflow.Register().AddXncfModule(
            services,
            new ConfigurationBuilder().Build(),
            Mock.Of<IHostEnvironment>());
        services.AddScoped<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowRepository>(_ =>
            Mock.Of<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowRepository>());
        services.AddScoped<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowDraftRepository>(_ =>
            Mock.Of<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowDraftRepository>());
        services.AddScoped<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowVersionRepository>(_ =>
            Mock.Of<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowVersionRepository>());
        services.AddScoped<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowExecutionLogRepository>(_ =>
            Mock.Of<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowExecutionLogRepository>());
        services.AddScoped<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowChatMessageRepository>(_ =>
            Mock.Of<Senparc.Xncf.NeuCharWorkflow.ACL.INeuCharWorkflowChatMessageRepository>());

        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var concrete = scope.ServiceProvider
            .GetRequiredService<NeuCharWorkflowChangeSetTargetHandler>();
        var handlers = scope.ServiceProvider.GetServices<IChangeSetTargetHandler>().ToList();
        var promoters = scope.ServiceProvider.GetServices<IChangeSetTargetPromoter>().ToList();

        Assert.AreSame(concrete, handlers.Single(item => item.TargetType == ChangeSetTargetType.Workflow));
        Assert.AreSame(concrete, promoters.Single(item => item.TargetType == ChangeSetTargetType.Workflow));
        Assert.AreEqual(
            ChangeSetTargetType.WorkflowCreation,
            handlers.Single(item => item.TargetType == ChangeSetTargetType.WorkflowCreation).TargetType);
        Assert.AreEqual(
            ChangeSetTargetType.WorkflowCreation,
            promoters.Single(item => item.TargetType == ChangeSetTargetType.WorkflowCreation).TargetType);
    }
}
