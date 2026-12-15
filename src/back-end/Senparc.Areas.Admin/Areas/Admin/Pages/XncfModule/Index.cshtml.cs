/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: Index.cshtml.cs
    File description: Related implementation.

    Created by: Senparc - 20241028

    Modified by: Senparc - 20260724
    Change description: v0.1.0 enhance batch module updates and improve the multilingual management interface

    Modified by: Senparc - 20260729
    Change description: v0.2.0 enhance admin interaction and secure desktop Admin Chat synchronization

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

    Modified by: Senparc - 20261127
    Change description: v0.12.30 Added StartChatToolTask for admin-driven chat-tool runs with async task monitoring

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

    Modified by: Senparc - 20261205
    Change description: v1.1.0-preview.4 Add batch XNCF module management to the administration UI

    Modified by: Senparc - 20261206
    Change description: v1.1.0-preview.6 chore: update package versions and release notes across multiple projects

----------------------------------------------------------------*/
using Microsoft.AspNetCore.Mvc;
using Senparc.CO2NET.Trace;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.Service;
using Senparc.Ncf.XncfBase;
using Senparc.Xncf.SystemManager.Domain.Service;
using Senparc.Xncf.XncfModuleManager.Domain.Services;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.Extensions.Localization;
using Senparc.Areas.Admin;
using Senparc.Ncf.AreaBase.Admin.Filters;

namespace Senparc.Areas.Admin.Areas.Admin.Pages
{
    [AdminAuthorize(BackendJwtAuthorizeAttribute.SuperAdminPolicyName)]
    public class XncfModuleIndexModel : BaseAdminPageModel
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly XncfModuleServiceExtension _xncfModuleServiceEx;
        private readonly XncfModuleOperationService _xncfModuleOperationService;
        private readonly SysMenuService _sysMenuService;
        private readonly IStringLocalizer<AdminResource> _localizer;


        private readonly Lazy<SystemConfigService> _systemConfigService;

        public XncfModuleIndexModel(IServiceProvider serviceProvider, XncfModuleServiceExtension xncfModuleServiceEx,
            XncfModuleOperationService xncfModuleOperationService,
            SysMenuService sysMenuService, Lazy<SystemConfigService> systemConfigService,
            IStringLocalizer<AdminResource> localizer)
            : base(serviceProvider)
        {
            CurrentMenu = "XncfModule";

            this._serviceProvider = serviceProvider;
            this._xncfModuleServiceEx = xncfModuleServiceEx;
            this._xncfModuleOperationService = xncfModuleOperationService;
            this._sysMenuService = sysMenuService;
            this._systemConfigService = systemConfigService;
            this._localizer = localizer;
        }

        [BindProperty(SupportsGet = true)]
        public int PageIndex { get; set; } = 1;

        /// <summary>
        /// Gets or sets the xncf modules.
        /// </summary>
        public PagedList<XncfModule> XncfModules { get; set; }
        public List<IXncfRegister> NewXncfRegisters { get; set; }

        private void LoadNewXncfRegisters(PagedList<XncfModule> xncfModules)
        {
            NewXncfRegisters = XncfRegisterManager.RegisterList.Where(z => !z.IgnoreInstall && !xncfModules.Exists(m => m.Uid == z.Uid && m.Version == z.Version)).ToList() ?? new List<IXncfRegister>();
        }

        /// <summary>
        /// Loads the paged installed-module list and identifies registered module versions
        /// that are available for installation or update.
        /// </summary>
        /// <returns>A task that completes after the page model collections are populated.</returns>
        public async Task OnGetAsync()
        {

            await _sysMenuService.GetMenuDtoByCacheAsync(true).ConfigureAwait(false);
            XncfModules = await _xncfModuleServiceEx.GetObjectListAsync(PageIndex, 10, _ => true, _ => _.AddTime, Ncf.Core.Enums.OrderingType.Descending);
            LoadNewXncfRegisters(XncfModules);
        }

        /// <summary>
        /// Installs or updates the module identified by the route and redirects to its start page.
        /// </summary>
        /// <param name="uid">The registered XNCF module UID.</param>
        /// <returns>A redirect to the module start page.</returns>
        public async Task<IActionResult> OnGetScanAsync(string uid)
        {
            var result = await _xncfModuleServiceEx.InstallModuleAsync(uid, true);
            XncfModules = result.Item1;
            base.SetMessager(Ncf.Core.Enums.MessageType.info, result.Item2, true);

            //if (backpage=="Start")
            return RedirectToPage("Start", new { uid = uid });
            //return RedirectToPage("Index");
        }

        /// <summary>
        /// Toggles the persisted module-manager visibility setting and redirects to the
        /// appropriate dashboard or module-manager page.
        /// </summary>
        /// <returns>A redirect to the page selected by the resulting visibility state.</returns>
        public async Task<IActionResult> OnPostHideManagerAsync()
        {

            var systemConfig = _systemConfigService.Value.GetObject(z => true);
            systemConfig.Update(systemConfig.SystemName, systemConfig.MchId, systemConfig.MchKey, systemConfig.TenPayAppId,
                systemConfig.HideModuleManager.HasValue && systemConfig.HideModuleManager.Value == true ? false : true);
            await _systemConfigService.Value.SaveObjectAsync(systemConfig);
            if (systemConfig.HideModuleManager == true)
            {
                return RedirectToPage("../Index");
            }
            else
            {
                return RedirectToPage("./Index");
            }
        }

        /// <summary>
        /// Toggles the persisted module-manager visibility setting for an AJAX caller.
        /// </summary>
        /// <returns>An <see cref="OkObjectResult"/> containing the resulting visibility value.</returns>
        public async Task<IActionResult> OnPostHideManagerAjaxAsync()
        {

            var systemConfig = _systemConfigService.Value.GetObject(z => true);
            systemConfig.Update(systemConfig.SystemName, systemConfig.MchId, systemConfig.MchKey, systemConfig.TenPayAppId,
                            systemConfig.HideModuleManager.HasValue && systemConfig.HideModuleManager.Value == true ? false : true); await _systemConfigService.Value.SaveObjectAsync(systemConfig);
            //if (systemConfig.HideModuleManager == true)
            //{
            //    return RedirectToPage("../Index");
            //}
            //else
            //{
            //    return RedirectToPage("./Index");
            //}
            return Ok(new { systemConfig.HideModuleManager });
        }

        /// <summary>
        /// Returns installed modules joined with their registered area URLs and icons.
        /// </summary>
        /// <param name="pageIndex">The requested page number; zero delegates paging behavior to the service.</param>
        /// <param name="pageSize">The requested page size; zero delegates paging behavior to the service.</param>
        /// <returns>An <see cref="OkObjectResult"/> containing module data and visibility state.</returns>
        public async Task<IActionResult> OnGetMofulesAsync(int pageIndex = 0, int pageSize = 0)
        {
            await _sysMenuService.GetMenuDtoByCacheAsync(true).ConfigureAwait(false);
            var inventory = await _xncfModuleOperationService.GetInstalledInventoryAsync().ConfigureAwait(false);
            var result = inventory.Select(item => new
            {
                item.XncfModule,
                XncfRegister = item.IsRegistered
                    ? new
                    {
                        item.Uid,
                        HomeUrl = item.HomeUrl,
                        item.Icon
                    }
                    : null,
                item.StatusCode,
                item.RegistrationError,
                item.HasUpdate,
                item.AvailableVersion
            });
            return Ok(new { result, FullSystemConfig.HideModuleManager });
        }

        /// <summary>
        /// Enables or disables a batch of installed XNCF modules.
        /// </summary>
        public async Task<IActionResult> OnPostBatchSetStateAsync(
            [FromBody] BatchSetXncfModuleStateRequest request)
        {
            var uids = request?.Uids?
                .Where(uid => !string.IsNullOrWhiteSpace(uid))
                .Select(uid => uid.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
            if (uids.Count == 0)
            {
                return Ok(new
                {
                    Success = false,
                    TotalCount = 0,
                    SuccessCount = 0,
                    FailureCount = 0,
                    Message = _localizer["Xncf.BatchState.SelectAtLeastOne"],
                    Items = Array.Empty<XncfModuleOperationResult>()
                });
            }

            var targetState = request.Enabled
                ? Ncf.Core.Enums.XncfModules_State.开放
                : Ncf.Core.Enums.XncfModules_State.关闭;
            var results = await _xncfModuleOperationService
                .SetStateAsync(uids, targetState)
                .ConfigureAwait(false);
            var successCount = results.Count(item => item.Success);

            try
            {
                await _sysMenuService.GetMenuDtoByCacheAsync(true).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                SenparcTrace.SendCustomLog("批量模块启停后的菜单缓存刷新失败", ex.ToString());
            }

            return Ok(new
            {
                Success = successCount == results.Count,
                TotalCount = results.Count,
                SuccessCount = successCount,
                FailureCount = results.Count - successCount,
                Message = (string)null,
                Items = results
            });
        }

        /// <summary>
        /// Installs and enables a batch of registered, previously uninstalled modules.
        /// </summary>
        public async Task<IActionResult> OnPostBatchInstallAndEnableAsync(
            [FromBody] BatchUpdateAndEnableXncfModulesRequest request)
        {
            var uids = request?.Uids?
                .Where(uid => !string.IsNullOrWhiteSpace(uid))
                .Select(uid => uid.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();
            if (uids.Count == 0)
            {
                return Ok(new
                {
                    Success = false,
                    TotalCount = 0,
                    SuccessCount = 0,
                    FailureCount = 0,
                    Message = _localizer["Xncf.BatchInstall.SelectAtLeastOne"],
                    Items = Array.Empty<XncfModuleOperationResult>()
                });
            }

            var results = await _xncfModuleOperationService
                .InstallAndEnableAsync(uids)
                .ConfigureAwait(false);
            var successCount = results.Count(item => item.Success);

            try
            {
                await _sysMenuService.GetMenuDtoByCacheAsync(true).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                SenparcTrace.SendCustomLog("批量安装并启用后的菜单缓存刷新失败", ex.ToString());
            }

            return Ok(new
            {
                Success = successCount == results.Count,
                TotalCount = results.Count,
                SuccessCount = successCount,
                FailureCount = results.Count - successCount,
                Message = (string)null,
                Items = results
            });
        }

        /// <summary>
        /// Returns registered modules that are not installed in the current database.
        /// </summary>
        /// <returns>An <see cref="OkObjectResult"/> containing install candidates.</returns>
        public async Task<IActionResult> OnGetUnMofulesAsync()
        {

            var oldXncfModules = await _xncfModuleServiceEx.GetObjectListAsync(0, 0, z => true, z => z.AddTime, Ncf.Core.Enums.OrderingType.Descending);

            //var newXncfRegisters = _xncfModuleServiceEx.GetUnInstallXncfModule(oldXncfModules);
            var newXncfRegisters = _xncfModuleServiceEx.GetOnlyUnInstallXncfModule(oldXncfModules);

            return Ok(newXncfRegisters.Select(z => new
            {
                z.MenuName,
                z.Name,
                z.Uid,
                Version = _xncfModuleServiceEx.GetVersionDisplayName(oldXncfModules, z),
                z.Icon
            })); ;
        }

        /// <summary>
        /// Returns registered modules whose versions are newer than the installed versions.
        /// </summary>
        /// <returns>An <see cref="OkObjectResult"/> containing update candidates.</returns>
        public async Task<IActionResult> OnGetUpdatedMofulesAsync()
        {

            var oldXncfModules = await _xncfModuleServiceEx.GetObjectListAsync(0, 0, z => true, z => z.AddTime, Ncf.Core.Enums.OrderingType.Descending);

            var newXncfRegisters = _xncfModuleServiceEx.GetUpdatedInstallXncfModule(oldXncfModules);

            return Ok(newXncfRegisters.Select(z => new
            {
                z.MenuName,
                z.Name,
                z.Uid,
                Version = _xncfModuleServiceEx.GetVersionDisplayName(oldXncfModules, z),
                z.Icon
            })); ;
        }

        /// <summary>
        /// Installs or updates one module and returns the resulting module list without redirecting.
        /// </summary>
        /// <param name="uid">The registered XNCF module UID.</param>
        /// <returns>An <see cref="OkObjectResult"/> containing the resulting module list.</returns>
        public async Task<IActionResult> OnGetScanAjaxAsync(string uid)
        {
            var result = await _xncfModuleServiceEx.InstallModuleAsync(uid, true);
            //XncfModules = result.Item1;
            //base.SetMessager(Ncf.Core.Enums.MessageType.info, result.Item2, true);
            return Ok(result.XncfModuleList);
            //return RedirectToPage("Index");
        }

        /// <summary>
        /// Stores the on post batch update and enable.
        /// handler=BatchUpdateAndEnable
        /// </summary>
        public async Task<IActionResult> OnPostBatchUpdateAndEnableAsync([FromBody] BatchUpdateAndEnableXncfModulesRequest request)
        {
            var uids = request?.Uids?
                .Where(z => !string.IsNullOrWhiteSpace(z))
                .Select(z => z.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList() ?? new List<string>();

            if (uids.Count == 0)
            {
                return Ok(CreateBatchResult(
                    new List<BatchUpdateAndEnableXncfModuleResult>(),
                    _localizer["Xncf.BatchUpdate.SelectAtLeastOne"]));
            }

            var results = new List<BatchUpdateAndEnableXncfModuleResult>();
            foreach (var uid in uids)
            {
                var register = XncfRegisterManager.RegisterList.FirstOrDefault(z =>
                    string.Equals(z.Uid, uid, StringComparison.OrdinalIgnoreCase) && !z.IgnoreInstall);
                var item = new BatchUpdateAndEnableXncfModuleResult
                {
                    Uid = uid,
                    ModuleName = register?.MenuName ?? uid,
                    TargetVersion = register?.Version
                };

                try
                {
                    if (register == null)
                    {
                        throw new InvalidOperationException(_localizer["Xncf.BatchUpdate.ModuleUnavailable"]);
                    }

                    var installedModule = await _xncfModuleServiceEx
                        .GetObjectAsync(z => z.Uid == register.Uid)
                        .ConfigureAwait(false);
                    if (installedModule == null)
                    {
                        throw new InvalidOperationException(_localizer["Xncf.ModuleNotInstalled"]);
                    }

                    item.PreviousVersion = installedModule.Version;
                    if (!string.Equals(installedModule.Version, register.Version, StringComparison.OrdinalIgnoreCase))
                    {
                        var updateResult = await _xncfModuleServiceEx
                            .InstallModuleAsync(register.Uid, true)
                            .ConfigureAwait(false);
                        if (updateResult.InstallOrUpdate != Ncf.Core.Enums.InstallOrUpdate.Update)
                        {
                            throw new InvalidOperationException(_localizer["Xncf.BatchUpdate.UpdateNotApplied"]);
                        }
                    }

                    item.UpdateSucceeded = true;
                    var updatedModule = await _xncfModuleServiceEx
                        .GetObjectAsync(z => z.Uid == register.Uid)
                        .ConfigureAwait(false);
                    if (updatedModule == null)
                    {
                        throw new InvalidOperationException(_localizer["Xncf.ModuleNotInstalled"]);
                    }

                    item.FinalVersion = updatedModule.Version;
                    if (!string.Equals(updatedModule.Version, register.Version, StringComparison.OrdinalIgnoreCase))
                    {
                        item.UpdateSucceeded = false;
                        throw new InvalidOperationException(_localizer["Xncf.BatchUpdate.VersionMismatch", register.Version, updatedModule.Version]);
                    }

                    if (updatedModule.State != Ncf.Core.Enums.XncfModules_State.开放)
                    {
                        updatedModule.UpdateState(Ncf.Core.Enums.XncfModules_State.开放);
                        await _xncfModuleServiceEx.SaveObjectAsync(updatedModule).ConfigureAwait(false);
                    }

                    var finalModule = await _xncfModuleServiceEx
                        .GetObjectAsync(z => z.Uid == register.Uid)
                        .ConfigureAwait(false);
                    item.FinalVersion = finalModule?.Version ?? item.FinalVersion;
                    item.FinalState = finalModule == null ? null : (int)finalModule.State;
                    item.EnableSucceeded = finalModule?.State == Ncf.Core.Enums.XncfModules_State.开放;
                    if (!item.EnableSucceeded)
                    {
                        throw new InvalidOperationException(_localizer["Xncf.BatchUpdate.EnableNotApplied"]);
                    }

                    item.Message = _localizer["Xncf.BatchUpdate.UpdateAndEnableSuccess"];
                }
                catch (Exception ex)
                {
                    try
                    {
                        var finalModule = register == null
                            ? null
                            : await _xncfModuleServiceEx.GetObjectAsync(z => z.Uid == register.Uid).ConfigureAwait(false);
                        item.FinalVersion = finalModule?.Version ?? item.FinalVersion;
                        item.FinalState = finalModule == null ? null : (int)finalModule.State;
                        item.EnableSucceeded = item.UpdateSucceeded &&
                            finalModule?.State == Ncf.Core.Enums.XncfModules_State.开放;
                    }
                    catch (Exception statusException)
                    {
                        SenparcTrace.SendCustomLog(
                            "读取批量操作后的 XNCF 模块状态失败",
                            $"模块：{item.ModuleName} / {uid}\r\n{statusException}");
                    }

                    item.Message = item.UpdateSucceeded && item.EnableSucceeded
                        ? _localizer["Xncf.BatchUpdate.UpdateAndEnableSuccess"]
                        : item.UpdateSucceeded
                        ? _localizer["Xncf.BatchUpdate.EnableFailed", ex.Message]
                        : _localizer["Xncf.BatchUpdate.UpdateFailed", ex.Message];

                    SenparcTrace.SendCustomLog(
                        "批量更新并启用 XNCF 模块失败",
                        $"模块：{item.ModuleName} / {uid}\r\n{ex}");
                }

                results.Add(item);
            }

            if (results.Any(z => z.UpdateSucceeded || z.EnableSucceeded))
            {
                try
                {
                    await _sysMenuService.GetMenuDtoByCacheAsync(true).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    SenparcTrace.SendCustomLog("批量操作后的菜单缓存刷新失败", ex.ToString());
                }
            }

            return Ok(CreateBatchResult(results));
        }

        private static object CreateBatchResult(
            List<BatchUpdateAndEnableXncfModuleResult> results,
            string message = null)
        {
            var successCount = results.Count(z => z.UpdateSucceeded && z.EnableSucceeded);
            return new
            {
                Success = message == null && results.Count > 0 && successCount == results.Count,
                TotalCount = results.Count,
                SuccessCount = successCount,
                FailureCount = results.Count - successCount,
                Message = message,
                Items = results
            };
        }

        /// <summary>
        /// Installs the registered module whose internal name matches the supplied value.
        /// </summary>
        /// <param name="xncfName">The registered module name.</param>
        /// <returns>A redirect or error result describing the installation outcome.</returns>
        public async Task<IActionResult> OnGetInstallModuleAsync(string xncfName)
        {
            bool success = true;
            string message = null;
            if (base.FullSystemConfig.HideModuleManager == true)
            {
                success = false;
                message = _localizer["Xncf.Install.PublishModeEnabled"];
            }
            else
            {
                var docRegister = XncfRegisterManager.RegisterList.FirstOrDefault(z => z.Name == xncfName);
                if (docRegister == null)
                {
                    success = false;
                    message = _localizer["Xncf.Install.ModuleNotFound"];
                }
                else
                {
                    try
                    {

                        var docModule = await _xncfModuleServiceEx.GetObjectAsync(z => z.Uid == docRegister.Uid);
                        if (docModule == null)
                        {
                            await _xncfModuleServiceEx.InstallModuleAsync(docRegister.Uid, true);
                            docModule = await _xncfModuleServiceEx.GetObjectAsync(z => z.Uid == docRegister.Uid);
                        }

                        if (docModule.State != Ncf.Core.Enums.XncfModules_State.开放)
                        {
                            docModule.UpdateState(Ncf.Core.Enums.XncfModules_State.开放);
                            await _xncfModuleServiceEx.SaveObjectAsync(docModule);
                        }

                        message = _localizer["Xncf.Install.Success"];
                    }
                    catch (Exception ex)
                    {
                        success = false;
                        message = _localizer["Xncf.Install.Failed", ex.Message];
                    }
                }
            }

            return new JsonResult(new { success, message });

        }
    }

    public class BatchUpdateAndEnableXncfModulesRequest
    {
        public List<string> Uids { get; set; } = new List<string>();
    }

    public class BatchSetXncfModuleStateRequest
    {
        public List<string> Uids { get; set; } = new List<string>();
        public bool Enabled { get; set; }
    }

    public class BatchUpdateAndEnableXncfModuleResult
    {
        public string Uid { get; set; }
        public string ModuleName { get; set; }
        public string PreviousVersion { get; set; }
        public string TargetVersion { get; set; }
        public string FinalVersion { get; set; }
        public bool UpdateSucceeded { get; set; }
        public bool EnableSucceeded { get; set; }
        public int? FinalState { get; set; }
        public string Message { get; set; }
    }
}
