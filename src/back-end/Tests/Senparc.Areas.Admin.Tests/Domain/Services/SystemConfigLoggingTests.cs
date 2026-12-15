using log4net;
using log4net.Appender;
using log4net.Core;
using log4net.Repository.Hierarchy;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Senparc.Ncf.Core.Cache;
using Senparc.Ncf.Core.Models;
using Senparc.Xncf.SystemManager.ACL.Repository;
using Senparc.Xncf.SystemManager.Domain.Service;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
[DoNotParallelize]
public class SystemConfigLoggingTests
{
    [DataTestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task Save_DoesNotLogCredentials(bool asynchronous)
    {
        Senparc.Ncf.Core.Register.TryRegisterMiniCore();
        EntitySetKeys.TryLoadSetInfo(typeof(TestContext));
        var options = new DbContextOptionsBuilder()
            .UseInMemoryDatabase(Guid.NewGuid().ToString("N")).Options;
        await using var context = new TestContext(options);
        var data = new TestDbData(context);
        using var provider = new ServiceCollection()
            .AddSingleton<INcfDbData>(data)
            .AddScoped<FullSystemConfigCache>()
            .BuildServiceProvider();
        using var scope = provider.CreateScope();
        var service = new SystemConfigService(
            new SystemConfigRepository(data), scope.ServiceProvider);
        var config = new SystemConfig("test", "merchant-id", "merchant-secret", "payment-id",
            false, 1, "app-key", "app-secret");

        var hierarchy = (Hierarchy)LogManager.GetRepository("NETCoreRepository");
        var logger = (Logger)hierarchy.GetLogger("WebLogger");
        var appender = new MemoryAppender();
        appender.ActivateOptions();
        var oldLevel = logger.Level;
        var oldConfigured = hierarchy.Configured;
        logger.Level = Level.Info;
        logger.AddAppender(appender);
        hierarchy.Configured = true;
        try
        {
            if (asynchronous)
            {
                await service.SaveObjectAsync(config);
            }
            else
            {
                service.SaveObject(config);
            }

            var messages = appender.GetEvents().Select(item => item.RenderedMessage).ToArray();
            Assert.IsTrue(messages.Any(message => message.Contains("SystemConfig")));
            var output = string.Join("\n", messages);
            Assert.IsFalse(output.Contains("merchant-secret"));
            Assert.IsFalse(output.Contains("app-secret"));
            Assert.IsFalse(output.Contains("app-key"));
        }
        finally
        {
            logger.RemoveAppender(appender);
            logger.Level = oldLevel;
            hierarchy.Configured = oldConfigured;
            appender.Close();
        }
    }

    private sealed class TestContext(DbContextOptions options) : SenparcEntitiesDbContextBase(options, null!)
    {
        public DbSet<SystemConfig> SystemConfigs => Set<SystemConfig>();
    }

    private sealed class TestDbData(DbContext context) : NcfDbData
    {
        public override DbContext BaseDataContext => context;
        public override void CloseConnection() { }
    }
}
