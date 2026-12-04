using Microsoft.Extensions.DependencyInjection;
using Senparc.Ncf.Core.Cache;
using Senparc.Ncf.Core.Enums;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.Service;
using Senparc.Ncf.XncfBase;
using Senparc.Xncf.FileManager;
using Senparc.Xncf.FileManager.Abstractions;
using System.Text;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public sealed class FileManagerGatewayIntegrationTests : TestBase
{
    [TestMethod]
    [DoNotParallelize]
    public async Task FileManagerGateway_PersistsReadsAndDeletesFineTuningArtifact()
    {
        var moduleService = _serviceProvider.GetRequiredService<XncfModuleService>();
        var fileManagerRegister = new Senparc.Xncf.FileManager.Register();
        var module = await moduleService.GetObjectAsync(item => item.Name == fileManagerRegister.Name);
        if (module == null)
        {
            module = new XncfModule(
                fileManagerRegister.Name,
                fileManagerRegister.Uid,
                fileManagerRegister.MenuName,
                fileManagerRegister.Version,
                fileManagerRegister.Description,
                string.Empty,
                true,
                string.Empty,
                fileManagerRegister.Icon,
                XncfModules_State.开放);
        }
        else
        {
            module.UpdateState(XncfModules_State.开放);
        }

        await moduleService.SaveObjectAsync(module);
        await _serviceProvider
            .GetRequiredService<FullXncfModuleCache>()
            .RemoveObjectAsync(fileManagerRegister.Name);

        var gateway = _serviceProvider.GetRequiredService<IFileManagerGateway>();
        var available = await gateway.IsAvailableAsync();
        var persistedModule = await moduleService.GetObjectAsync(item => item.Name == fileManagerRegister.Name);
        var cachedModule = await _serviceProvider
            .GetRequiredService<FullXncfModuleCache>()
            .GetObjectAsync(fileManagerRegister.Name);
        Assert.IsTrue(
            available,
            $"FileManager availability failed. Registered={XncfRegisterManager.IsRegistered(fileManagerRegister)}; " +
            $"PersistedState={persistedModule?.State}; CachedState={cachedModule?.State}; " +
            $"Name={fileManagerRegister.Name}; Uid={fileManagerRegister.Uid}.");

        var payload = Encoding.UTF8.GetBytes("looping-file-manager-artifact");
        var imported = await gateway.ImportAsync(
            new FileManagerImportRequest(
                new MemoryStream(payload),
                $"looping-{Guid.NewGuid():N}.zip",
                "application/zip",
                payload.Length,
                "Looping FileManager integration test",
                FileManagerResourceKind.FineTuning));

        try
        {
            Assert.IsTrue(imported.FileId > 0);
            var read = await gateway.OpenReadAsync(imported.FileId);
            using (read.Content)
            {
                using var copied = new MemoryStream();
                await read.Content.CopyToAsync(copied);
                CollectionAssert.AreEqual(payload, copied.ToArray());
            }
        }
        finally
        {
            await gateway.DeleteAsync(imported.FileId);
        }
    }
}
