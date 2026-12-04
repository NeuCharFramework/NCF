using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moq;
using Senparc.Ncf.Core.Authorization;
using Senparc.Xncf.SystemManager.Domain.Services;
using Senparc.Xncf.SystemManager.OHS.Local.AppService;
using Senparc.Xncf.AreaBase.Admin.Filters;
using System;
using System.IO;
using System.Linq;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class SecuritySelfCheckServiceTests
{
    [TestMethod]
    public void Run_ReportsArgon2idAndConfigurationSafety()
    {
        var root = Path.Combine(Path.GetTempPath(), "ncf-security-check-" + Guid.NewGuid().ToString("N"));
        try
        {
            var configuration = new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["BackendJwt:SecretKey"] = "a-secure-random-key-that-is-over-thirty-two-bytes"
                })
                .Build();
            var environment = new Mock<IHostEnvironment>();
            environment.SetupGet(item => item.ContentRootPath).Returns(root);
            using var provider = new ServiceCollection().BuildServiceProvider();
            var service = new SecuritySelfCheckService(provider, configuration, environment.Object);

            var report = service.Run();

            Assert.IsFalse(report.Healthy);
            var password = report.Findings.Single(item => item.Code == "password-hashing");
            Assert.AreEqual(SecurityCheckStatus.Passed, password.Status);
            Assert.IsNotNull(password.StatusText);
            Assert.AreEqual(
                SecurityCheckStatus.Passed,
                report.Findings.Single(item => item.Code == "jwt-signing-key").Status);
            Assert.IsTrue(report.Findings.Any(
                item => item.Status == SecurityCheckStatus.Warning));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, true);
            }
        }
    }

    [TestMethod]
    public void Endpoint_IsAdminOnly()
    {
        var attribute = Attribute.GetCustomAttribute(
            typeof(SecuritySelfCheckAppService),
            typeof(ApiAuthorizeAttribute)) as ApiAuthorizeAttribute;

        Assert.IsNotNull(attribute);
        Assert.AreEqual(NcfAuthorizationPolicyNames.AdminOnly, attribute.Policy);
    }
}
