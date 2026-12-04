using Senparc.Areas.Admin.Domain.Services;
using Senparc.Ncf.Shared.Abstractions.Looping;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharPivotPageChangeSetTargetTests
{
    [TestMethod]
    public void PivotPageHandler_ImplementsPromotionAndRollbackContracts()
    {
        Assert.IsTrue(typeof(IChangeSetTargetHandler)
            .IsAssignableFrom(typeof(NeuCharPivotPageChangeSetTargetHandler)));
        Assert.IsTrue(typeof(IChangeSetTargetPromoter)
            .IsAssignableFrom(typeof(NeuCharPivotPageChangeSetTargetHandler)));

        var targetType = typeof(NeuCharPivotPageChangeSetTargetHandler)
            .GetProperty(nameof(IChangeSetTargetHandler.TargetType));
        Assert.IsNotNull(targetType);
    }
}
