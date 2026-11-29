/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: Function.cshtml.cs
    File description: Related implementation.

    Created by: Senparc - 20260829

    Modified by: Senparc - 20260829
    Change description: v0.7.0 Updated module behavior and related support.

    Modified by: Senparc - 20260917
    Change description: v0.9.1 Updated module behavior and related support.

    Modified by: Senparc - 20261005
    Change description: v0.10.1 0.10.1 Enhanced Senparc.Areas.Admin functionality and compatibility

    Modified by: Senparc - 20261103
    Change description: v0.12.15 Updated module behavior and related support.

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

    Modified by: Senparc - 20261127
    Change description: v0.12.30 Added StartChatToolTask for admin-driven chat-tool runs with async task monitoring

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preivew.1 fix: align NeuChar dynamic API routes

----------------------------------------------------------------*/

using Microsoft.AspNetCore.Mvc;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.Authorization;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Areas.Admin.Pages.NeuCharPivot;

[IgnoreAuth]
[AdminAuthorize(NcfAuthorizationPolicyNames.AdminOnly)]
public class FunctionModel(
    IServiceProvider serviceProvider,
    NeuCharPivotGlobalFunctionService globalFunctionService,
    NeuCharFunctionProvitAccessService accessPolicyService) : BaseAdminPageModel(serviceProvider)
{
    private readonly NeuCharPivotGlobalFunctionService _globalFunctionService = globalFunctionService;
    private readonly NeuCharFunctionProvitAccessService _accessPolicyService = accessPolicyService;

    /// <summary>
    /// Resolves a globally exposed function and returns its descriptor together
    /// with the effective access-policy information visible to the caller.
    /// </summary>
    /// <param name="moduleUid">The module UID owning the function.</param>
    /// <param name="functionKey">The stable function key.</param>
    /// <returns>The descriptor and access data, or HTTP 403 when resolution is denied.</returns>
    public async Task<IActionResult> OnGetDescribeAsync(
        [FromQuery] string moduleUid,
        [FromQuery] string functionKey)
    {
        var resolution = await _globalFunctionService.ResolveAsync(
                moduleUid,
                functionKey,
                HttpContext.RequestAborted)
            .ConfigureAwait(false);
        if (!resolution.Success)
        {
            return StatusCode(403, resolution.ErrorMessage);
        }

        var descriptor = resolution.Descriptor;

        //Legacy comment translated to English.
        object policyDto = null;
        var policy = _accessPolicyService.GetPolicy(
            descriptor.ModuleUid,
            descriptor.FunctionKey);
        if (policy != null &&
            policy.AccessMode != Senparc.Areas.Admin.Domain.Models.DatabaseModel.NeuCharFunctionProvitAccess.AccessModeInherit)
        {
            policyDto = new
            {
                policy.AccessMode,
                roleCodes = policy.RoleCodeList,
                permissionCodes = policy.PermissionCodeList,
                userIds = policy.AdminUserIdList,
                policy.Remark
            };
        }

        return Ok(new
        {
            descriptor.ModuleUid,
            descriptor.ModuleName,
            descriptor.ModuleVersion,
            descriptor.FunctionKey,
            descriptor.Name,
            descriptor.Description,
            parameters = descriptor.Parameters,
            access = new
            {
                enabled = descriptor.AllowGlobalPivot,
                roleCodes = descriptor.GlobalPivotRoleCodes,
                permissionCodes = descriptor.GlobalPivotPermissionCodes,
                policy = policyDto
            }
        });
    }

    /// <summary>
    /// Executes a globally exposed function after validating its identity and
    /// serialized parameter size.
    /// </summary>
    /// <param name="request">The module UID, function key, and JSON parameters.</param>
    /// <returns>The function execution result or an HTTP 400 validation response.</returns>
    public async Task<IActionResult> OnPostRunAsync([FromBody] GlobalFunctionRunRequest request)
    {
        if (request == null ||
            string.IsNullOrWhiteSpace(request.ModuleUid) ||
            string.IsNullOrWhiteSpace(request.FunctionKey))
        {
            return BadRequest("全局 Function 请求无效。");
        }

        if (request.ParametersJson?.Length > 1_000_000)
        {
            return BadRequest("Function 参数不能超过 1000000 个字符。");
        }

        var result = await _globalFunctionService.ExecuteAsync(
                request.ModuleUid,
                request.FunctionKey,
                request.ParametersJson,
                HttpContext.RequestAborted)
            .ConfigureAwait(false);
        return Ok(result);
    }

    public sealed class GlobalFunctionRunRequest
    {
        public string ModuleUid { get; set; }
        public string FunctionKey { get; set; }
        public string ParametersJson { get; set; } = "{}";
    }
}
