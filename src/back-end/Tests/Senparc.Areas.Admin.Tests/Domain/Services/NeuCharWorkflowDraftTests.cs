using Senparc.Xncf.NeuCharWorkflow.Domain.Models.DatabaseModel;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharWorkflowDraftTests
{
    [TestMethod]
    public void Draft_BindsTenantOwnerAndStartsAtRevisionOne()
    {
        var savedAt = DateTime.UtcNow;
        var draft = new NeuCharWorkflowDraft(
            tenantId: 11,
            adminUserId: 42,
            workflowId: 7,
            baseWorkflowRevision: 3,
            name: "Orders",
            description: "Draft",
            graphJson: "{\"nodes\":[],\"edges\":[]}",
            triggerType: "manual",
            triggerConfigJson: "{}",
            autoSaveMinutes: 3,
            source: "designer",
            lastSavedAt: savedAt,
            expiresAt: savedAt.AddHours(1));

        Assert.AreEqual(11, draft.TenantId);
        Assert.AreEqual(42, draft.AdminUserId);
        Assert.AreEqual(7, draft.WorkflowId);
        Assert.AreEqual(3, draft.BaseWorkflowRevision);
        Assert.AreEqual(1, draft.DraftRevision);
        Assert.IsFalse(draft.IsDeleted);
    }

    [TestMethod]
    public void Draft_UpdatePreservesScopeAndAdvancesRevision()
    {
        var savedAt = DateTime.UtcNow;
        var draft = new NeuCharWorkflowDraft(
            11,
            42,
            7,
            3,
            "Orders",
            null,
            "{}",
            "manual",
            "{}",
            3,
            "designer",
            savedAt,
            savedAt.AddHours(1));

        draft.Update(
            "Orders v2",
            "Updated",
            "{\"nodes\":[{\"id\":\"start\"}],\"edges\":[]}",
            "chat",
            "{\"title\":\"Orders\"}",
            5,
            "manual",
            savedAt.AddMinutes(1),
            savedAt.AddHours(2));

        Assert.AreEqual(11, draft.TenantId);
        Assert.AreEqual(42, draft.AdminUserId);
        Assert.AreEqual(2, draft.DraftRevision);
        Assert.AreEqual("Orders v2", draft.Name);
        Assert.AreEqual("manual", draft.Source);
        Assert.IsFalse(draft.IsDeleted);
    }

    [TestMethod]
    public void Draft_RejectsExpiredWindowAndSupportsAuditPreservingDelete()
    {
        var savedAt = DateTime.UtcNow;
        Assert.ThrowsException<ArgumentException>(() =>
            new NeuCharWorkflowDraft(
                11,
                42,
                null,
                0,
                "New",
                null,
                "{}",
                "manual",
                "{}",
                0,
                "import",
                savedAt,
                savedAt));

        var draft = new NeuCharWorkflowDraft(
            11,
            42,
            null,
            0,
            "New",
            null,
            "{}",
            "manual",
            "{}",
            0,
            "import",
            savedAt,
            savedAt.AddHours(1));

        draft.MarkDeleted();

        Assert.IsTrue(draft.IsDeleted);
        Assert.AreEqual(11, draft.TenantId);
        Assert.AreEqual(42, draft.AdminUserId);
    }
}
