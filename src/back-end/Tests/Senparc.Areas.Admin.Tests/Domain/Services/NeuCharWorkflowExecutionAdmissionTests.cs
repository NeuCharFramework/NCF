using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;
using Senparc.Xncf.NeuCharWorkflow.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharWorkflowExecutionAdmissionTests
{
    [TestMethod]
    public void Coordinator_ShouldRejectExcessiveNonScheduledStarts()
    {
        var coordinator = CreateCoordinator(new NeuCharWorkflowExecutionOptions
        {
            MaxStartsPerWorkflowPerMinute = 1,
            MaxStartsPerOwnerPerMinute = 10
        });

        var firstAccepted = coordinator.TryStart(
            workflowId: 7,
            adminUserId: 42,
            input: "{}",
            out _,
            out _,
            source: "webhook");
        var secondAccepted = coordinator.TryStart(
            workflowId: 7,
            adminUserId: 42,
            input: "{}",
            out _,
            out var error,
            source: "webhook");

        Assert.IsTrue(firstAccepted);
        Assert.IsFalse(secondAccepted);
        StringAssert.Contains(error, "Workflow");
    }

    [TestMethod]
    public void Coordinator_ShouldKeepScheduledStartsOutsideTheBurstWindow()
    {
        var coordinator = CreateCoordinator(new NeuCharWorkflowExecutionOptions
        {
            MaxStartsPerWorkflowPerMinute = 1,
            MaxStartsPerOwnerPerMinute = 1
        });

        Assert.IsTrue(coordinator.TryStart(
            8, 42, "{}", out _, out _, "webhook"));
        Assert.IsTrue(coordinator.TryStart(
            8, 42, "{}", out _, out _, "interval"));
    }

    private static NeuCharWorkflowRunCoordinator CreateCoordinator(
        NeuCharWorkflowExecutionOptions options)
    {
        return new NeuCharWorkflowRunCoordinator(
            new Mock<IServiceScopeFactory>().Object,
            new Mock<IHostApplicationLifetime>().Object,
            Options.Create(options),
            NullLogger<NeuCharWorkflowRunCoordinator>.Instance);
    }
}
