/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPublishedPageAppService.cs
    File description: Authenticated tenant-scoped static Pivot page runtime

    Created by: Senparc - 20261202

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Microsoft.AspNetCore.Mvc;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Areas.Admin.OHS.Local;
using Senparc.CO2NET;
using Senparc.Ncf.Core.AppServices;
using Senparc.Ncf.Core.Exceptions;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Shared.Abstractions.Pivot;
using Senparc.Xncf.AreaBase.Admin.Filters;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.OHS.Local.AppService;

/// <summary>
/// Serves published static Pivot pages to authenticated tenant users.
/// Function nodes remain unavailable until a separate user-level capability policy exists.
/// </summary>
[ApiAuthorize]
public sealed class NeuCharPivotPublishedPageAppService : LocalAppServiceBase
{
    private readonly NeuCharPivotPageService _pageService;
    private readonly NeuCharPivotPublishedFunctionPolicyService _functionPolicyService;
    private readonly NeuCharPivotPublishedFunctionExecutionService _functionExecutionService;
    private readonly RequestTenantInfo _tenantInfo;

    public NeuCharPivotPublishedPageAppService(
        IServiceProvider serviceProvider,
        NeuCharPivotPageService pageService,
        NeuCharPivotPublishedFunctionPolicyService functionPolicyService,
        NeuCharPivotPublishedFunctionExecutionService functionExecutionService,
        RequestTenantInfo tenantInfo)
        : base(serviceProvider)
    {
        _pageService = pageService;
        _functionPolicyService = functionPolicyService;
        _functionExecutionService = functionExecutionService;
        _tenantInfo = tenantInfo;
    }

    /// <summary>
    /// Returns a tenant-scoped published page containing only safe static nodes.
    /// </summary>
    [HttpGet]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Get)]
    public Task<AppResponseBase<NeuCharPivotPublishedPageResponse>> GetPublishedAsync(
        string pageKey) =>
        this.GetResponseAsync<NeuCharPivotPublishedPageResponse>(async (response, logger) =>
        {
            var result = await _pageService.GetPublishedAsync(
                pageKey, CancellationToken).ConfigureAwait(false);
            if (result.Page == null || result.Revision == null)
            {
                throw new NcfExceptionBase("The published Pivot page does not exist.");
            }

            var parsed = PivotPageDefinitionJsonCodec.Parse(
                result.Revision.DefinitionJson,
                _tenantInfo?.Id ?? 0,
                result.Page.AdminUserId);
            var validation = parsed.IsValid
                ? PivotPageDefinitionValidator.ValidatePublishedStatic(
                    parsed.Definition, _tenantInfo?.Id ?? 0)
                : new PivotPageValidationResult(parsed.Errors);
            if (!validation.IsValid)
            {
                throw new NcfExceptionBase("The published Pivot page is invalid for static runtime.");
            }

            return new NeuCharPivotPublishedPageResponse(
                result.Page.Id,
                result.Revision.Id,
                result.Revision.Revision,
                parsed.Definition!.PageKey,
                parsed.Definition.Title,
                parsed.Definition.Nodes.Select(ToNode).ToArray());
        });

    /// <summary>
    /// Performs ordinary-user Function preflight without invoking or returning Function output.
    /// </summary>
    [HttpGet]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Get)]
    public Task<AppResponseBase<NeuCharPivotPublishedFunctionPolicyResult>>
        CanExecutePublishedFunctionAsync(string pageKey, string nodeId) =>
        this.GetResponseAsync<NeuCharPivotPublishedFunctionPolicyResult>(
            async (response, logger) =>
            {
                var result = await _pageService.GetPublishedAsync(
                    pageKey, CancellationToken).ConfigureAwait(false);
                if (result.Page == null || result.Revision == null)
                    throw new NcfExceptionBase("The published Pivot page does not exist.");

                var parsed = PivotPageDefinitionJsonCodec.Parse(
                    result.Revision.DefinitionJson,
                    _tenantInfo?.Id ?? 0,
                    result.Page.AdminUserId);
                if (!parsed.IsValid)
                    throw new NcfExceptionBase("The published Pivot page is invalid.");

                return await _functionPolicyService.EvaluateAsync(
                    parsed.Definition!,
                    nodeId,
                    _tenantInfo?.Id ?? 0,
                    CancellationToken).ConfigureAwait(false);
            });

    /// <summary>
    /// Executes one explicitly public tenant-scoped Function through all runtime safety gates.
    /// </summary>
    [HttpPost]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Post)]
    public Task<AppResponseBase<NeuCharPivotPublishedFunctionExecutionResult>>
        ExecutePublishedFunctionAsync(
            string pageKey,
            string nodeId,
            [FromBody] JsonElement parameters) =>
        this.GetResponseAsync<NeuCharPivotPublishedFunctionExecutionResult>(
            (response, logger) => _functionExecutionService.ExecuteAsync(
                pageKey,
                nodeId,
                GetCurrentAuthenticatedUserId(),
                parameters,
                CancellationToken));

    private int GetCurrentAuthenticatedUserId()
    {
        var accessor = ServiceProvider.GetService(
            typeof(Microsoft.AspNetCore.Http.IHttpContextAccessor))
            as Microsoft.AspNetCore.Http.IHttpContextAccessor;
        var user = accessor?.HttpContext?.User;
        var claim = user?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            ?? user?.FindFirst("sub")?.Value;
        return int.TryParse(claim, out var userId) ? userId : 0;
    }

    private static NeuCharPivotPublishedNode ToNode(PivotPageNode node) =>
        new(node.Id, node.Type.ToString(), node.Text, node.Children.Select(ToNode).ToArray());
}

public sealed record NeuCharPivotPublishedPageResponse(
    int PageId,
    int RevisionId,
    int Revision,
    string PageKey,
    string Title,
    IReadOnlyList<NeuCharPivotPublishedNode> Nodes);

public sealed record NeuCharPivotPublishedNode(
    string Id,
    string Type,
    string? Text,
    IReadOnlyList<NeuCharPivotPublishedNode> Children);
