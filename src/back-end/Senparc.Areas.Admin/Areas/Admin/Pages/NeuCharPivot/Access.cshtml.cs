/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: Access.cshtml.cs
    File description: Related implementation.



    Change description: v0.9.1 Updated module behavior and related support.

    Created by: Senparc - 20260917

    Modified by: Senparc - 20261005
    Change description: v0.10.1 0.10.1 Enhanced Senparc.Areas.Admin functionality and compatibility

    Modified by: Senparc - 20261103
    Change description: v0.12.15 Updated module behavior and related support.

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

    Modified by: Senparc - 20261127
    Change description: v0.12.30 Added StartChatToolTask for admin-driven chat-tool runs with async task monitoring

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

    Modified by: Senparc - 20261202
    Change description: v1.0.0-preview.2 Expose Function method names in access-control catalog rows

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Microsoft.AspNetCore.Mvc;
using Senparc.Areas.Admin.Domain;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.Enums;
using Senparc.Ncf.Core.Models.DataBaseModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Areas.Admin.Pages.NeuCharPivot;

[IgnoreAuth]
[AdminAuthorize(BackendJwtAuthorizeAttribute.SuperAdminPolicyName)]
public class AccessModel(
    IServiceProvider serviceProvider,
    NeuCharFunctionProvitAccessService accessPolicyService,
    NeuCharFunctionService functionService,
    AdminUserInfoService adminUserInfoService,
    SysRoleService sysRoleService) : BaseAdminPageModel(serviceProvider)
{
    private readonly NeuCharFunctionProvitAccessService _accessPolicyService = accessPolicyService;
    private readonly NeuCharFunctionService _functionService = functionService;
    private readonly AdminUserInfoService _adminUserInfoService = adminUserInfoService;
    private readonly SysRoleService _sysRoleService = sysRoleService;

    /// <summary>
    /// Renders the function access-policy administration page.
    /// </summary>
    public IActionResult OnGet()
    {
        return Page();
    }

    /// <summary>
    /// Lists catalog functions together with code defaults, persisted policy
    /// overrides, and orphaned database policies.
    /// </summary>
    /// <param name="moduleUid">Optional module filter.</param>
    /// <returns>An HTTP 200 response containing function policy items and counts.</returns>
    public async Task<IActionResult> OnGetListAsync([FromQuery] string moduleUid = null)
    {
        var catalog = await _functionService.GetCatalogAsync(null, false, HttpContext.RequestAborted)
            .ConfigureAwait(false);

        var policies = _accessPolicyService.GetAllPolicies();
        var policyIndex = policies.ToDictionary(
            z => NeuCharFunctionProvitAccess.GetPolicyKey(z.ModuleUid, z.FunctionKey),
            StringComparer.OrdinalIgnoreCase);

        var items = new List<object>();
        var matchedPolicyKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var descriptor in catalog.Where(z => string.IsNullOrWhiteSpace(moduleUid) ||
            string.Equals(z.ModuleUid, moduleUid, StringComparison.OrdinalIgnoreCase)))
        {
            var policyKey = NeuCharFunctionProvitAccess.GetPolicyKey(
                descriptor.ModuleUid,
                descriptor.FunctionKey);
            policyIndex.TryGetValue(policyKey, out var policy);
            if (policy != null)
            {
                matchedPolicyKeys.Add(policyKey);
            }

            items.Add(BuildFunctionItem(
                moduleUid: descriptor.ModuleUid,
                moduleName: descriptor.ModuleName,
                moduleVersion: descriptor.ModuleVersion,
                moduleAvailable: descriptor.ModuleAvailable,
                functionKey: descriptor.FunctionKey,
                functionName: descriptor.Name,
                functionDescription: descriptor.Description,
                codeAllowGlobalPivot: descriptor.AllowGlobalPivot,
                codeRoleCodes: descriptor.GlobalPivotRoleCodes,
                codePermissionCodes: descriptor.GlobalPivotPermissionCodes,
                methodName: descriptor.MethodName,
                policy: policy,
                orphan: false));
        }


        var orphans = policies
            .Where(z => string.IsNullOrWhiteSpace(moduleUid) ||
                string.Equals(z.ModuleUid, moduleUid, StringComparison.OrdinalIgnoreCase))
            .Where(z => !matchedPolicyKeys.Contains(
                NeuCharFunctionProvitAccess.GetPolicyKey(z.ModuleUid, z.FunctionKey)))
            .OrderBy(z => z.ModuleUid)
            .ThenBy(z => z.FunctionKey)
            .ToList();
        foreach (var orphan in orphans)
        {
            items.Add(BuildFunctionItem(
                moduleUid: orphan.ModuleUid,
                moduleName: null,
                moduleVersion: null,
                moduleAvailable: false,
                functionKey: orphan.FunctionKey,
                functionName: null,
                functionDescription: null,
                codeAllowGlobalPivot: null,
                codeRoleCodes: null,
                codePermissionCodes: null,
                methodName: null,
                policy: orphan,
                orphan: true));
        }

        return Ok(new
        {
            items,
            total = items.Count,
            policyCount = policies.Count,
            orphanCount = orphans.Count
        });
    }

    /// <summary>
    /// Lists non-deleted administrator accounts available for user-scoped access policies.
    /// </summary>
    /// <returns>An HTTP 200 response containing administrator identity fields.</returns>
    public async Task<IActionResult> OnGetUsersAsync()
    {
        var users = await _adminUserInfoService.GetFullListAsync(
            z => !z.Flag, z => z.Id, OrderingType.Ascending).ConfigureAwait(false);
        return Ok(users
            .Select(z => new
            {
                z.Id,
                z.UserName,
                z.RealName,
                z.Note
            }));
    }

    /// <summary>
    /// Lists enabled system roles available for role-scoped access policies.
    /// </summary>
    /// <returns>An HTTP 200 response containing role codes and names.</returns>
    public async Task<IActionResult> OnGetRolesAsync()
    {
        var roles = await _sysRoleService.GetFullListAsync(
            z => z.Enabled, z => z.RoleCode, OrderingType.Ascending).ConfigureAwait(false);
        return Ok(roles
            .Select(z => new
            {
                z.RoleCode,
                z.RoleName
            }));
    }

    /// <summary>
    /// Creates or updates one persisted function access policy.
    /// </summary>
    /// <param name="request">The function identity, access mode, allow-lists, and remark.</param>
    /// <returns>The saved policy DTO or a service error response.</returns>
    public async Task<IActionResult> OnPostSaveAsync([FromBody] PolicySaveRequest request)
    {
        try
        {
            var policy = await _accessPolicyService.UpsertPolicyAsync(
                    ToInput(request),
                    HttpContext.RequestAborted)
                .ConfigureAwait(false);
            return Ok(ToPolicyDto(policy));
        }
        catch (Exception ex)
        {
            return Ok(false, ex.Message);
        }
    }

    /// <summary>
    /// Removes the persisted policy for one module/function pair.
    /// </summary>
    /// <param name="request">The module UID and function key to clear.</param>
    /// <returns>A deletion result or a validation/not-found response.</returns>
    public async Task<IActionResult> OnPostClearAsync([FromBody] PolicyKeyRequest request)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.ModuleUid) ||
            string.IsNullOrWhiteSpace(request.FunctionKey))
        {
            return Ok(false, "参数无效");
        }
        var deleted = await _accessPolicyService.DeletePolicyAsync(
                request.ModuleUid,
                request.FunctionKey,
                HttpContext.RequestAborted)
            .ConfigureAwait(false);
        if (deleted)
        {
            return Ok(new { deleted });
        }
        return Ok(false, "策略不存在");
    }

    /// <summary>
    /// Applies one supported access operation to a batch of function policies.
    /// Supported operations are <c>apply-open</c>, <c>apply-restrict</c>,
    /// <c>apply-deny</c>, <c>apply-inherit</c>, and <c>clear</c>.
    /// </summary>
    /// <param name="request">The operation, target functions, allow-lists, and remark.</param>
    /// <returns>The number of affected policies or a validation/service error.</returns>
    public async Task<IActionResult> OnPostBatchAsync([FromBody] PolicyBatchRequest request)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.Operation) ||
            request.Items == null ||
            request.Items.Count == 0)
        {
            return Ok(false, "请选择要操作的 Function");
        }

        try
        {
            switch (request.Operation)
            {
                case "clear":
                    var cleared = await _accessPolicyService.BatchDeleteAsync(
                            request.Items.Select(z => (z.ModuleUid, z.FunctionKey)),
                            HttpContext.RequestAborted)
                        .ConfigureAwait(false);
                    return Ok(new { affected = cleared });

                case "apply-open":
                case "apply-restrict":
                case "apply-deny":
                case "apply-inherit":
                    var mode = request.Operation switch
                    {
                        "apply-open" => NeuCharFunctionProvitAccess.AccessModeOpen,
                        "apply-restrict" => NeuCharFunctionProvitAccess.AccessModeRestricted,
                        "apply-deny" => NeuCharFunctionProvitAccess.AccessModeDeny,
                        _ => NeuCharFunctionProvitAccess.AccessModeInherit
                    };
                    var inputs = request.Items
                        .Where(z => !string.IsNullOrWhiteSpace(z.ModuleUid)
                            && !string.IsNullOrWhiteSpace(z.FunctionKey))
                        .Select(z => new NeuCharFunctionProvitAccessInput
                        {
                            ModuleUid = z.ModuleUid,
                            FunctionKey = z.FunctionKey,
                            AccessMode = mode,

                            AllowedRoleCodes = mode == NeuCharFunctionProvitAccess.AccessModeRestricted
                                ? request.AllowedRoleCodes ?? new List<string>()
                                : new List<string>(),
                            AllowedPermissionCodes = mode == NeuCharFunctionProvitAccess.AccessModeRestricted
                                ? request.AllowedPermissionCodes ?? new List<string>()
                                : new List<string>(),
                            AllowedUserIds = mode == NeuCharFunctionProvitAccess.AccessModeRestricted
                                ? request.AllowedUserIds ?? new List<int>()
                                : new List<int>(),
                            Remark = request.Remark
                        })
                        .ToList();
                    if (inputs.Count == 0)
                    {
                        return Ok(false, "没有有效的操作对象");
                    }
                    var applied = await _accessPolicyService.BatchUpsertAsync(
                            inputs,
                            HttpContext.RequestAborted)
                        .ConfigureAwait(false);
                    return Ok(new { affected = applied });

                default:
                    return Ok(false, $"不支持的操作：{request.Operation}");
            }
        }
        catch (Exception ex)
        {
            return Ok(false, ex.Message);
        }
    }

    #region Legacy section

    /// <summary>
    /// Converts the page request into the domain input consumed by the policy service.
    /// </summary>
    /// <param name="request">The page request to convert.</param>
    /// <returns>A domain policy input with non-null allow-lists.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="request"/> is null.</exception>
    private static NeuCharFunctionProvitAccessInput ToInput(PolicySaveRequest request)
    {
        if (request == null)
        {
            throw new ArgumentException("请求无效");
        }
        return new NeuCharFunctionProvitAccessInput
        {
            ModuleUid = request.ModuleUid,
            FunctionKey = request.FunctionKey,
            AccessMode = request.AccessMode,
            AllowedRoleCodes = request.AllowedRoleCodes ?? new List<string>(),
            AllowedPermissionCodes = request.AllowedPermissionCodes ?? new List<string>(),
            AllowedUserIds = request.AllowedUserIds ?? new List<int>(),
            Remark = request.Remark
        };
    }

    /// <summary>
    /// Projects a persisted policy entity into the JSON shape used by the editor.
    /// </summary>
    /// <param name="policy">The persisted policy entity.</param>
    /// <returns>The policy DTO projection.</returns>
    private static object ToPolicyDto(NeuCharFunctionProvitAccess policy)
    {
        return new
        {
            policy.Id,
            policy.ModuleUid,
            policy.FunctionKey,
            policy.AccessMode,
            roleCodes = policy.RoleCodeList,
            permissionCodes = policy.PermissionCodeList,
            userIds = policy.AdminUserIdList,
            policy.Remark,
            policy.AddTime,
            policy.LastUpdateTime
        };
    }

    /// <summary>
    /// Combines source-code exposure metadata and persisted overrides into one
    /// function-policy row, including the effective mode and source.
    /// </summary>
    /// <param name="moduleUid">The owning module UID.</param>
    /// <param name="moduleName">The catalog module name.</param>
    /// <param name="moduleVersion">The catalog module version.</param>
    /// <param name="moduleAvailable">Whether the module is currently available.</param>
    /// <param name="functionKey">The stable function key.</param>
    /// <param name="functionName">The catalog display name.</param>
    /// <param name="functionDescription">The catalog description.</param>
    /// <param name="codeAllowGlobalPivot">The source-code global exposure flag.</param>
    /// <param name="codeRoleCodes">The source-code role restrictions.</param>
    /// <param name="codePermissionCodes">The source-code permission restrictions.</param>
    /// <param name="methodName">The reflected method name backing the function entry.</param>
    /// <param name="policy">The persisted override, if any.</param>
    /// <param name="orphan">Whether the policy has no matching catalog function.</param>
    /// <returns>The JSON-ready policy row.</returns>
    private static object BuildFunctionItem(
        string moduleUid,
        string moduleName,
        string moduleVersion,
        bool? moduleAvailable,
        string functionKey,
        string functionName,
        string functionDescription,
        bool? codeAllowGlobalPivot,
        IReadOnlyList<string> codeRoleCodes,
        IReadOnlyList<string> codePermissionCodes,
        string methodName,
        NeuCharFunctionProvitAccess policy,
        bool orphan)
    {

        var dbActive = policy != null &&
            policy.AccessMode != NeuCharFunctionProvitAccess.AccessModeInherit;
        var exposureAllowed = NeuCharPivotGlobalAccessService.ResolveExposureAllowed(
            codeAllowGlobalPivot == true,
            policy);
        string effectiveMode;
        string effectiveSource;
        if (orphan)
        {

            effectiveMode = "pending";
            effectiveSource = "db";
        }
        else if (dbActive)
        {
            effectiveMode = policy.AccessMode switch
            {
                NeuCharFunctionProvitAccess.AccessModeOpen => "open",
                NeuCharFunctionProvitAccess.AccessModeRestricted => "restricted",
                NeuCharFunctionProvitAccess.AccessModeDeny => "deny",
                _ => "inherit"
            };
            effectiveSource = "db";
        }
        else
        {
            effectiveMode = codeAllowGlobalPivot == false
                ? "deny"
                : (codeRoleCodes?.Count > 0 || codePermissionCodes?.Count > 0)
                    ? "restricted"
                    : "open";
            effectiveSource = "code";
        }

        return new
        {
            moduleUid,
            moduleName,
            moduleVersion,
            moduleAvailable,
            functionKey,
            functionName,
            functionDescription,
            methodName,
            orphan,
            code = new
            {
                allowGlobalPivot = codeAllowGlobalPivot,
                roleCodes = codeRoleCodes?.ToList() ?? new List<string>(),
                permissionCodes = codePermissionCodes?.ToList() ?? new List<string>()
            },
            db = policy == null ? null : new
            {
                policy.Id,
                policy.ModuleUid,
                policy.FunctionKey,
                policy.AccessMode,
                roleCodes = policy.RoleCodeList,
                permissionCodes = policy.PermissionCodeList,
                userIds = policy.AdminUserIdList,
                policy.Remark,
                policy.AddTime,
                policy.LastUpdateTime
            },
            effective = new
            {
                exposureAllowed,
                effectiveMode,
                effectiveSource
            }
        };
    }

    #endregion

    #region Legacy section

    public sealed class PolicyKeyRequest
    {
        public string ModuleUid { get; set; }
        public string FunctionKey { get; set; }
    }

    public sealed class PolicySaveRequest
    {
        public string ModuleUid { get; set; }
        public string FunctionKey { get; set; }
        public int AccessMode { get; set; } = NeuCharFunctionProvitAccess.AccessModeInherit;
        public List<string> AllowedRoleCodes { get; set; } = new();
        public List<string> AllowedPermissionCodes { get; set; } = new();
        public List<int> AllowedUserIds { get; set; } = new();
        public string Remark { get; set; }
    }

    public sealed class PolicyBatchRequest
    {
        public string Operation { get; set; }
        public List<PolicyKeyRequest> Items { get; set; } = new();
        public List<string> AllowedRoleCodes { get; set; } = new();
        public List<string> AllowedPermissionCodes { get; set; } = new();
        public List<int> AllowedUserIds { get; set; } = new();
        public string Remark { get; set; }
    }

    #endregion
}
