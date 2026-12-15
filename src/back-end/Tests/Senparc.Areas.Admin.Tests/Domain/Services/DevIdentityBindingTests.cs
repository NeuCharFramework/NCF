using Microsoft.EntityFrameworkCore;
using Senparc.Areas.Admin.Domain.Models;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Areas.Admin.Domain.Services;
using System.Linq;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public sealed class DevIdentityBindingTests
{
    [TestMethod]
    public void Normalize_UsesStableIdentityPartsAndRemovesIssuerTrailingSlash()
    {
        var normalized = DevIdentityBindingService.Normalize(
            new DevIdentityClaims(" https://dev.senparc.com/ ", " subject-1 ", null));

        Assert.AreEqual("https://dev.senparc.com", normalized.Issuer);
        Assert.AreEqual("subject-1", normalized.Subject);
        Assert.AreEqual(string.Empty, normalized.TenantKey);
    }

    [TestMethod]
    [DataRow("http://dev.senparc.com")]
    [DataRow("https://dev.senparc.com?redirect=/")]
    [DataRow("https://dev.senparc.com/#fragment")]
    public void Normalize_RejectsNonCanonicalIssuer(string issuer)
    {
        Assert.ThrowsException<ArgumentException>(() =>
            DevIdentityBindingService.Normalize(new DevIdentityClaims(issuer, "subject", null)));
    }

    [TestMethod]
    public void Model_DeclaresUniqueIdentityAndAdminTenantIndexes()
    {
        var options = new DbContextOptionsBuilder<AdminSenparcEntities>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N"))
            .Options;
        using var context = new AdminSenparcEntities(options);
        var entityType = context.Model.FindEntityType(typeof(DevIdentityBinding));

        Assert.IsNotNull(entityType);
        Assert.IsTrue(entityType!.GetIndexes().Any(index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual(new[] { "Issuer", "Subject", "TenantKey" })));
        Assert.IsTrue(entityType.GetIndexes().Any(index =>
            index.IsUnique
            && index.Properties.Select(property => property.Name)
                .SequenceEqual(new[] { "AdminUserId", "Issuer", "TenantKey" })));
    }
}
