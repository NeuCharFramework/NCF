using Senparc.Ncf.Core.Models;
using Senparc.Ncf.XncfBase;
using Senparc.Xncf.Installer.Domain.Services;
using Microsoft.Extensions.Options;
using Moq;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class InstallerModuleRequirementsTests
{
    [TestMethod]
    public void InstallOptions_MarksRequiredModulesAndResolvesOmittedSelections()
    {
        var original = XncfRegisterManager.RegisterList;
        try
        {
            var required = new Mock<IXncfRegister>();
            required.SetupGet(item => item.Uid).Returns("required");
            var optional = new Mock<IXncfRegister>();
            optional.SetupGet(item => item.Uid).Returns("optional");
            XncfRegisterManager.RegisterList = [required.Object, optional.Object];
            var service = new InstallOptionsService(null!, Options.Create(new SenparcCoreSetting()),
                Options.Create(new InstallerModuleRequirements { RequiredModuleUids = ["required"] }));

            var modules = service.GetModules();
            Assert.IsTrue(modules.Single(item => item.Uid == "required").IsRequired);
            Assert.IsTrue(modules.Single(item => item.Uid == "required").SelectedByDefault);
            Assert.IsFalse(modules.Single(item => item.Uid == "optional").IsRequired);
            CollectionAssert.AreEqual(new[] { "required", "optional" },
                service.ResolveModuleSelections(["optional"]));
        }
        finally
        {
            XncfRegisterManager.RegisterList = original;
        }
    }

    [TestMethod]
    public void ResolveSelections_EnforcesRequiredModulesAndNormalizesUserSelections()
    {
        var requirements = new InstallerModuleRequirements
        {
            RequiredModuleUids = ["AI", "Prompt", "Chat"]
        };

        var selected = requirements.ResolveSelections(
            ["AI", "Prompt", "Chat", "Optional"],
            ["chat", "OPTIONAL", "ai", "Optional"]);

        CollectionAssert.AreEqual(new[] { "AI", "Prompt", "Chat", "Optional" }, selected);
    }

    [TestMethod]
    public void ResolveSelections_RejectsMissingRequiredOrUnknownSubmittedModules()
    {
        var requirements = new InstallerModuleRequirements { RequiredModuleUids = ["AI"] };
        Assert.ThrowsException<InstallerModuleUnavailableException>(() => requirements.ResolveSelections(["Other"], null));
        Assert.ThrowsException<InstallerModuleUnavailableException>(() => requirements.ResolveSelections(["AI"], ["Missing"]));
        Assert.ThrowsException<InstallerModuleUnavailableException>(() => requirements.ResolveSelections(["AI"], [null]));
    }

    [TestMethod]
    public void ResolveSelections_LeavesOptionalHostsUnchangedWhenNoModulesAreRequired()
    {
        var requirements = new InstallerModuleRequirements();
        CollectionAssert.AreEqual(
            new[] { "Optional" },
            requirements.ResolveSelections(["Optional"], ["optional"]));
        Assert.AreEqual(0, requirements.ResolveSelections(["Optional"], null).Count);
    }
}
