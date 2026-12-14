using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Xncf.PromptRange.Domain.Models.DatabaseModel;
using Senparc.Xncf.PromptRange.Models.DatabaseModel.Dto;
using Senparc.Xncf.PromptRange.Domain.Services;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class PromptChangeSetProposalTests
{
    [TestMethod]
    public void PromptItem_BindsChangeSetAndPublishesOnlyExplicitly()
    {
        var item = new PromptItem(
            new PromptRangeDto
            {
                Id = 7,
                RangeName = "2026.12.01.1"
            },
            "proposal",
            "1");
        var changeSetId = Guid.NewGuid().ToString("D");

        item.BindChangeSet(changeSetId);
        Assert.IsTrue(item.IsDraft);
        Assert.AreEqual(changeSetId, item.ChangeSetId);

        item.PublishProposal();
        Assert.IsFalse(item.IsDraft);
    }

    [TestMethod]
    public void PromptTargetHandler_ImplementsPromotionAndRollbackContracts()
    {
        Assert.IsTrue(typeof(IChangeSetTargetHandler)
            .IsAssignableFrom(typeof(PromptChangeSetTargetHandler)));
        Assert.IsTrue(typeof(IChangeSetTargetPromoter)
            .IsAssignableFrom(typeof(PromptChangeSetTargetHandler)));
        var handler = new PromptChangeSetTargetHandler(null!);
        Assert.AreEqual(ChangeSetTargetType.Prompt, handler.TargetType);
    }
}
