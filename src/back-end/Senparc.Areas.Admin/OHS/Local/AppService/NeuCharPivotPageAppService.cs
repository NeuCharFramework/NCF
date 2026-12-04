/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPageAppService.cs
    File description: Draft-only safe NeuCharPivot page API

    Created by: Senparc - 20261201

----------------------------------------------------------------*/

using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Areas.Admin.OHS.Local;
using Senparc.CO2NET;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.AppServices;
using Senparc.Ncf.Core.Authorization;
using Senparc.Ncf.Core.Exceptions;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Core.WorkContext.Provider;
using Senparc.Ncf.Shared.Abstractions.Pivot;
using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Ncf.Shared.Abstractions.Security;
using Senparc.Xncf.SystemManager.Domain.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.OHS.Local.AppService;

/// <summary>
/// Creates validated Pivot page drafts. This API deliberately does not publish
/// or execute a page; those operations require a later ChangeSet gate.
/// </summary>
[AdminAuthorize(NcfAuthorizationPolicyNames.AdminOnly)]
public sealed class NeuCharPivotPageAppService : LocalAppServiceBase
{
    private readonly NeuCharPivotPageService _pageService;
    private readonly NeuCharPivotGlobalFunctionService _functionService;
    private readonly IAdminWorkContextProvider _adminWorkContextProvider;
    private readonly RequestTenantInfo _tenantInfo;
    private readonly IStringLocalizer<AdminResource> _localizer;
    private readonly LoopingChangeSetService _changeSetService;
    private readonly LoopingChangeSetEvidenceService _evidenceService;

    public NeuCharPivotPageAppService(
        IServiceProvider serviceProvider,
        NeuCharPivotPageService pageService,
        NeuCharPivotGlobalFunctionService functionService,
        IAdminWorkContextProvider adminWorkContextProvider,
        RequestTenantInfo tenantInfo,
        IStringLocalizer<AdminResource> localizer,
        LoopingChangeSetService changeSetService,
        LoopingChangeSetEvidenceService evidenceService)
        : base(serviceProvider)
    {
        _pageService = pageService;
        _functionService = functionService;
        _adminWorkContextProvider = adminWorkContextProvider;
        _tenantInfo = tenantInfo;
        _localizer = localizer;
        _changeSetService = changeSetService;
        _evidenceService = evidenceService;
    }

    /// <summary>
    /// Parses, capability-checks, validates, and stores one page draft revision.
    /// Tenant and owner are always taken from the server context.
    /// </summary>
    [HttpPost]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Post)]
    public async Task<AppResponseBase<NeuCharPivotPageDraftResponse>> CreateDraft(
        [FromBody] NeuCharPivotPageDraftRequest request)
    {
        return await this.GetResponseAsync<NeuCharPivotPageDraftResponse>(async (_, _) =>
        {
            var adminUserId = _adminWorkContextProvider.GetAdminWorkContext()?.AdminUserId ?? 0;
            if (adminUserId <= 0)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }
            if (request == null || string.IsNullOrWhiteSpace(request.DefinitionJson) ||
                request.DefinitionJson.Length > 1_000_000)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.Invalid"]);
            }

            var tenantId = _tenantInfo?.Id ?? 0;
            var parsed = PivotPageDefinitionJsonCodec.Parse(
                request.DefinitionJson,
                tenantId,
                adminUserId);
            if (!parsed.IsValid)
            {
                ThrowValidationFailure(parsed.Errors);
            }

            var allowedFunctions = await _functionService
                .GetAllowedPageFunctionKeysAsync(CancellationToken)
                .ConfigureAwait(false);
            var validation = PivotPageDefinitionValidator.Validate(
                parsed.Definition,
                tenantId,
                adminUserId,
                allowedFunctions);
            if (!validation.IsValid)
            {
                ThrowValidationFailure(validation.Errors);
            }

            var page = await _pageService
                .GetOwnedByPageKeyAsync(parsed.Definition!.PageKey, adminUserId)
                .ConfigureAwait(false);
            var currentRevision = page?.CurrentRevision ?? 0;
            var nextRevision = currentRevision + 1;
            var changeSet = await _changeSetService.CreateDraftAsync(
                ChangeSetDescriptor.CreateDraft(
                    tenantId,
                    adminUserId,
                    adminUserId.ToString(),
                    ChangeSetTargetType.PivotPage,
                    parsed.Definition.PageKey,
                    "Create a validated NeuCharPivot page draft.",
                    CapabilityRiskClass.R2,
                    filesOrObjects: new[] { parsed.Definition.PageKey, $"revision:{nextRevision}" },
                    baseRevision: currentRevision.ToString(),
                    proposedRevision: nextRevision.ToString(),
                    validationPlan: "PivotPageDefinitionValidator and Function capability resolver"))
                .ConfigureAwait(false);

            if (page == null)
            {
                page = await _pageService
                    .CreateAsync(parsed.Definition.PageKey, parsed.Definition.Title, adminUserId)
                    .ConfigureAwait(false);
            }

            var revision = await _pageService.CreateDraftRevisionAsync(
                    page.Id,
                    request.DefinitionJson,
                    parsed.Definition.SchemaVersion,
                    adminUserId,
                    Guid.Parse(changeSet.ChangeSetId),
                    CancellationToken)
                .ConfigureAwait(false);

            await _evidenceService.AddAsync(
                    changeSet.ChangeSetId,
                    "validation",
                    "passed",
                    "PivotPageDefinitionValidator and Function capability resolver passed.",
                    fingerprint: null,
                    actorId: adminUserId.ToString(),
                    testName: "PivotPageDraftValidation",
                    workspaceRevision: revision.Revision.ToString())
                .ConfigureAwait(false);

            return new NeuCharPivotPageDraftResponse(
                page.Id,
                revision.Id,
                revision.Revision,
                revision.Status.ToString(),
                _localizer["Admin.PivotPage.DraftCreated"],
                Guid.Parse(changeSet.ChangeSetId));
        });
    }

    /// <summary>
    /// Returns a validated static preview tree. Function nodes are metadata-only
    /// placeholders; this endpoint never invokes a Function or external provider.
    /// </summary>
    [HttpGet]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Get)]
    public async Task<AppResponseBase<NeuCharPivotPagePreviewResponse>> Preview(
        int pageId,
        int revision)
    {
        return await this.GetResponseAsync<NeuCharPivotPagePreviewResponse>(async (_, _) =>
        {
            var adminUserId = _adminWorkContextProvider.GetAdminWorkContext()?.AdminUserId ?? 0;
            var page = await _pageService.GetOwnedAsync(pageId, adminUserId).ConfigureAwait(false);
            var pageRevision = page == null
                ? null
                : await _pageService.GetOwnedRevisionAsync(
                    page.Id,
                    revision,
                    adminUserId,
                    CancellationToken).ConfigureAwait(false);
            if (page == null || pageRevision == null)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var tenantId = _tenantInfo?.Id ?? 0;
            var parsed = PivotPageDefinitionJsonCodec.Parse(
                pageRevision.DefinitionJson,
                tenantId,
                adminUserId);
            var allowedFunctions = await _functionService
                .GetAllowedPageFunctionKeysAsync(CancellationToken)
                .ConfigureAwait(false);
            var validation = parsed.IsValid
                ? PivotPageDefinitionValidator.Validate(
                    parsed.Definition,
                    tenantId,
                    adminUserId,
                    allowedFunctions)
                : new PivotPageValidationResult(parsed.Errors);
            if (!validation.IsValid)
            {
                ThrowValidationFailure(validation.Errors);
            }

            return new NeuCharPivotPagePreviewResponse(
                page.Id,
                pageRevision.Id,
                pageRevision.Revision,
                pageRevision.Status.ToString(),
                parsed.Definition!.Nodes.Select(ToPreviewNode).ToArray());
        });
    }

    private void ThrowValidationFailure(
        System.Collections.Generic.IReadOnlyList<PivotPageValidationError> errors)
    {
        var codes = string.Join(
            ",",
            errors.Select(error => error.Code).Where(code => !string.IsNullOrWhiteSpace(code)).Distinct());
        throw new NcfExceptionBase($"{_localizer["Admin.PivotPage.Invalid"]} [{codes}]");
    }

    private static NeuCharPivotPagePreviewNode ToPreviewNode(PivotPageNode node) =>
        new(
            node.Id,
            node.Type.ToString(),
            node.Text,
            node.ModuleUid,
            node.FunctionKey,
            node.Type == PivotPageNodeType.Function,
            node.Children.Select(ToPreviewNode).ToArray());
}

/// <summary>Contains the untrusted JSON page document submitted for draft creation.</summary>
public sealed class NeuCharPivotPageDraftRequest : AppRequestBase
{
    public string DefinitionJson { get; set; }
}

/// <summary>Returns the identity and revision created by the draft API.</summary>
public sealed record NeuCharPivotPageDraftResponse(
    int PageId,
    int RevisionId,
    int Revision,
    string Status,
    string Message,
    Guid ChangeSetId);

/// <summary>Contains a static, non-executable preview of a validated page.</summary>
public sealed record NeuCharPivotPagePreviewResponse(
    int PageId,
    int RevisionId,
    int Revision,
    string Status,
    IReadOnlyList<NeuCharPivotPagePreviewNode> Nodes);

/// <summary>Describes one preview node without executable Function parameters.</summary>
public sealed record NeuCharPivotPagePreviewNode(
    string Id,
    string Type,
    string? Text,
    string? ModuleUid,
    string? FunctionKey,
    bool IsFunctionPlaceholder,
    IReadOnlyList<NeuCharPivotPagePreviewNode> Children);
