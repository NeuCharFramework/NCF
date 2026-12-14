/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotUserPageAppService.cs
    File description: Draft-only ordinary-user Pivot page authoring API

    Created by: Senparc - 20261202

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Areas.Admin.Domain.Services;
using Senparc.Areas.Admin.OHS.Local;
using Senparc.CO2NET;
using Senparc.Ncf.Core.AppServices;
using Senparc.Ncf.Core.Exceptions;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Ncf.Shared.Abstractions.Pivot;
using Senparc.Ncf.Shared.Abstractions.Security;
using Senparc.Xncf.AreaBase.Admin.Filters;
using Senparc.Xncf.SystemManager.Domain.Services;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.OHS.Local.AppService;

/// <summary>
/// Creates ordinary-user Pivot page drafts only. Publishing and rollback remain
/// unavailable until an independent reviewer target is implemented.
/// </summary>
[ApiAuthorize]
public sealed class NeuCharPivotUserPageAppService : LocalAppServiceBase
{
    private readonly NeuCharPivotPageService _pageService;
    private readonly NeuCharFunctionService _functionService;
    private readonly NeuCharPivotPublishedFunctionUserAuthorizationService _userAuthorizationService;
    private readonly RequestTenantInfo _tenantInfo;
    private readonly IStringLocalizer<AdminResource> _localizer;
    private readonly LoopingChangeSetService _changeSetService;
    private readonly LoopingChangeSetEvidenceService _evidenceService;
    private readonly IHttpContextAccessor _httpContextAccessor;

    public NeuCharPivotUserPageAppService(
        IServiceProvider serviceProvider,
        NeuCharPivotPageService pageService,
        NeuCharFunctionService functionService,
        NeuCharPivotPublishedFunctionUserAuthorizationService userAuthorizationService,
        RequestTenantInfo tenantInfo,
        IStringLocalizer<AdminResource> localizer,
        LoopingChangeSetService changeSetService,
        LoopingChangeSetEvidenceService evidenceService,
        IHttpContextAccessor httpContextAccessor)
        : base(serviceProvider)
    {
        _pageService = pageService;
        _functionService = functionService;
        _userAuthorizationService = userAuthorizationService;
        _tenantInfo = tenantInfo;
        _localizer = localizer;
        _changeSetService = changeSetService;
        _evidenceService = evidenceService;
        _httpContextAccessor = httpContextAccessor;
    }

    /// <summary>
    /// Validates and persists an immutable User-owned draft. The request cannot
    /// choose tenant, owner, capabilities, publication state or reviewer state.
    /// </summary>
    [HttpPost]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Post)]
    public async Task<AppResponseBase<NeuCharPivotPageDraftResponse>> CreateDraft(
        [FromBody] NeuCharPivotPageDraftRequest request)
    {
        return await this.GetResponseAsync<NeuCharPivotPageDraftResponse>(async (_, _) =>
        {
            var userId = GetCurrentUserId();
            if (userId <= 0 || _tenantInfo?.MatchSuccess != true || _tenantInfo.Id <= 0)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }
            if (request == null
                || string.IsNullOrWhiteSpace(request.DefinitionJson)
                || request.DefinitionJson.Length > 1_000_000)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.Invalid"]);
            }

            var tenantId = _tenantInfo.Id;
            var parsed = PivotPageDefinitionJsonCodec.Parse(
                request.DefinitionJson,
                tenantId,
                userId);
            if (!parsed.IsValid)
            {
                ThrowValidationFailure(parsed.Errors);
            }

            var allowedFunctions = await GetAllowedUserFunctionKeysAsync(CancellationToken)
                .ConfigureAwait(false);
            var validation = PivotPageDefinitionValidator.Validate(
                parsed.Definition,
                tenantId,
                userId,
                allowedFunctions);
            if (!validation.IsValid)
            {
                ThrowValidationFailure(validation.Errors);
            }

            var page = await _pageService.GetOwnedByPageKeyAsync(
                    parsed.Definition!.PageKey,
                    NeuCharPivotPageOwnerType.User,
                    userId)
                .ConfigureAwait(false);
            var currentRevision = page?.CurrentRevision ?? 0;
            var nextRevision = currentRevision + 1;
            var targetId = $"{NeuCharPivotPageOwnerType.User}:{parsed.Definition.PageKey}";
            var changeSet = await _changeSetService.CreateDraftAsync(
                    ChangeSetDescriptor.CreateDraft(
                        tenantId,
                        userId,
                        userId.ToString(),
                        ChangeSetTargetType.PivotPage,
                        targetId,
                        "Create a validated ordinary-user Pivot page draft.",
                        CapabilityRiskClass.R2,
                        filesOrObjects: new[]
                        {
                            targetId,
                            $"revision:{nextRevision}"
                        },
                        baseRevision: currentRevision.ToString(),
                        proposedRevision: nextRevision.ToString(),
                        validationPlan: "PivotPageDefinitionValidator and user Function claims resolver"))
                .ConfigureAwait(false);

            if (page == null)
            {
                page = await _pageService.CreateOwnedAsync(
                        parsed.Definition.PageKey,
                        parsed.Definition.Title,
                        NeuCharPivotPageOwnerType.User,
                        userId)
                    .ConfigureAwait(false);
            }

            var revision = await _pageService.CreateOwnedDraftRevisionAsync(
                    page.Id,
                    request.DefinitionJson,
                    parsed.Definition.SchemaVersion,
                    NeuCharPivotPageOwnerType.User,
                    userId,
                    Guid.Parse(changeSet.ChangeSetId),
                    CancellationToken)
                .ConfigureAwait(false);

            await _evidenceService.AddAsync(
                    changeSet.ChangeSetId,
                    "validation",
                    "passed",
                    "Ordinary-user Pivot draft validation and claims resolution passed.",
                    fingerprint: null,
                    actorId: userId.ToString(),
                    testName: "PivotUserPageDraftValidation",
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
    /// Submits one User-owned draft ChangeSet for independent reviewer approval.
    /// The ordinary user cannot approve or promote the ChangeSet.
    /// </summary>
    [HttpPost]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Post)]
    public async Task<AppResponseBase<NeuCharPivotPageDraftResponse>> SubmitForReview(
        string pageKey,
        int revision = 0)
    {
        return await this.GetResponseAsync<NeuCharPivotPageDraftResponse>(async (_, _) =>
        {
            var userId = GetCurrentUserId();
            if (userId <= 0 || _tenantInfo?.MatchSuccess != true || _tenantInfo.Id <= 0)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var page = await _pageService.GetOwnedByPageKeyAsync(
                    pageKey,
                    NeuCharPivotPageOwnerType.User,
                    userId)
                .ConfigureAwait(false);
            var requestedRevision = revision > 0 ? revision : page?.CurrentRevision ?? 0;
            var pageRevision = page == null
                ? null
                : await _pageService.GetOwnedRevisionAsync(
                    page.Id,
                    requestedRevision,
                    NeuCharPivotPageOwnerType.User,
                    userId,
                    CancellationToken).ConfigureAwait(false);
            if (page == null || pageRevision?.ChangeSetId is not Guid changeSetId)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var changeSet = await _changeSetService.GetOwnedAsync(changeSetId, userId)
                .ConfigureAwait(false);
            if (changeSet == null)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            if (changeSet.Status == ChangeSetStatus.Draft)
            {
                await _changeSetService.TransitionAsync(
                    changeSet, ChangeSetStatus.Planned).ConfigureAwait(false);
            }
            if (changeSet.Status == ChangeSetStatus.Planned)
            {
                await _changeSetService.TransitionAsync(
                    changeSet, ChangeSetStatus.AwaitingApproval).ConfigureAwait(false);
            }
            else if (changeSet.Status != ChangeSetStatus.AwaitingApproval)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.SubmitStateInvalid"]);
            }

            await _evidenceService.AddAsync(
                    changeSet.ChangeSetId,
                    "submission",
                    "passed",
                    "The ordinary-user Pivot page draft was submitted for independent review.",
                    fingerprint: null,
                    actorId: userId.ToString(),
                    testName: "PivotUserPageSubmittedForReview",
                    workspaceRevision: pageRevision.Revision.ToString())
                .ConfigureAwait(false);

            return new NeuCharPivotPageDraftResponse(
                page.Id,
                pageRevision.Id,
                pageRevision.Revision,
                changeSet.Status.ToString(),
                _localizer["Admin.PivotPage.SubmittedForReview"],
                changeSetId);
        });
    }

    /// <summary>
    /// Promotes a User-owned Pivot draft only after an independent reviewer
    /// has approved its ChangeSet and the validation evidence gate passes.
    /// </summary>
    [HttpPost]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Post)]
    public async Task<AppResponseBase<NeuCharPivotPageDraftResponse>> PublishApproved(
        string pageKey,
        int revision = 0)
    {
        return await this.GetResponseAsync<NeuCharPivotPageDraftResponse>(async (_, _) =>
        {
            var userId = GetCurrentUserId();
            if (userId <= 0 || _tenantInfo?.MatchSuccess != true || _tenantInfo.Id <= 0)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var page = await _pageService.GetOwnedByPageKeyAsync(
                    pageKey,
                    NeuCharPivotPageOwnerType.User,
                    userId).ConfigureAwait(false);
            var requestedRevision = revision > 0 ? revision : page?.CurrentRevision ?? 0;
            var pageRevision = page == null
                ? null
                : await _pageService.GetOwnedRevisionAsync(
                    page.Id,
                    requestedRevision,
                    NeuCharPivotPageOwnerType.User,
                    userId,
                    CancellationToken).ConfigureAwait(false);
            if (page == null || pageRevision?.ChangeSetId is not Guid changeSetId)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var changeSet = await _changeSetService.GetOwnedAsync(changeSetId, userId)
                .ConfigureAwait(false);
            if (changeSet == null)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }
            if (changeSet.Status != ChangeSetStatus.Approved)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.PublishApprovalRequired"]);
            }

            await _changeSetService.TransitionAsync(
                changeSet, ChangeSetStatus.Applying).ConfigureAwait(false);
            await _changeSetService.TransitionAsync(
                changeSet, ChangeSetStatus.Validating).ConfigureAwait(false);
            await _changeSetService.TransitionAsync(
                changeSet, ChangeSetStatus.ReadyToPromote).ConfigureAwait(false);
            await _changeSetService.PromoteAsync(changeSet).ConfigureAwait(false);
            await _evidenceService.AddAsync(
                    changeSet.ChangeSetId,
                    "promotion",
                    "passed",
                    "The User-owned Pivot page was promoted after independent approval.",
                    fingerprint: null,
                    actorId: userId.ToString(),
                    testName: "PivotUserPagePromotion",
                    workspaceRevision: pageRevision.Revision.ToString())
                .ConfigureAwait(false);

            return new NeuCharPivotPageDraftResponse(
                page.Id,
                pageRevision.Id,
                pageRevision.Revision,
                changeSet.Status.ToString(),
                _localizer["Admin.PivotPage.PublishedAfterReview"],
                changeSetId);
        });
    }

    /// <summary>
    /// Returns a static preview of a User-owned draft. Function nodes are
    /// placeholders and are never invoked by this endpoint.
    /// </summary>
    [HttpGet]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Get)]
    public async Task<AppResponseBase<NeuCharPivotPagePreviewResponse>> Preview(
        string pageKey,
        int revision)
    {
        return await this.GetResponseAsync<NeuCharPivotPagePreviewResponse>(async (_, _) =>
        {
            var userId = GetCurrentUserId();
            if (userId <= 0 || _tenantInfo?.MatchSuccess != true || _tenantInfo.Id <= 0)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var page = await _pageService.GetOwnedByPageKeyAsync(
                    pageKey,
                    NeuCharPivotPageOwnerType.User,
                    userId)
                .ConfigureAwait(false);
            var pageRevision = page == null
                ? null
                : await _pageService.GetOwnedRevisionAsync(
                    page.Id,
                    revision,
                    NeuCharPivotPageOwnerType.User,
                    userId,
                    CancellationToken)
                    .ConfigureAwait(false);
            if (page == null || pageRevision == null)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var parsed = PivotPageDefinitionJsonCodec.Parse(
                pageRevision.DefinitionJson,
                _tenantInfo.Id,
                userId);
            var allowedFunctions = await GetAllowedUserFunctionKeysAsync(CancellationToken)
                .ConfigureAwait(false);
            var validation = parsed.IsValid
                ? PivotPageDefinitionValidator.Validate(
                    parsed.Definition,
                    _tenantInfo.Id,
                    userId,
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

    /// <summary>Lists the current user's page identities without exposing DSL contents.</summary>
    [HttpGet]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Get)]
    public async Task<AppResponseBase<List<NeuCharPivotUserPageSummary>>> List()
    {
        return await this.GetResponseAsync<List<NeuCharPivotUserPageSummary>>(async (_, _) =>
        {
            var userId = GetCurrentUserId();
            if (userId <= 0 || _tenantInfo?.MatchSuccess != true || _tenantInfo.Id <= 0)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var pages = await _pageService.GetOwnedListAsync(
                    NeuCharPivotPageOwnerType.User,
                    userId)
                .ConfigureAwait(false);
            return pages.Select(page => new NeuCharPivotUserPageSummary(
                page.Id,
                page.PageKey,
                page.Name,
                page.CurrentRevision,
                page.PublishedRevisionId.HasValue)).ToList();
        });
    }

    /// <summary>Loads one User-owned draft definition for continued editing.</summary>
    [HttpGet]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Get)]
    public async Task<AppResponseBase<NeuCharPivotUserPageDraftDetail>> GetDraft(
        string pageKey,
        int revision = 0)
    {
        return await this.GetResponseAsync<NeuCharPivotUserPageDraftDetail>(async (_, _) =>
        {
            var userId = GetCurrentUserId();
            if (userId <= 0 || _tenantInfo?.MatchSuccess != true || _tenantInfo.Id <= 0)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var page = await _pageService.GetOwnedByPageKeyAsync(
                    pageKey,
                    NeuCharPivotPageOwnerType.User,
                    userId)
                .ConfigureAwait(false);
            if (page == null)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var requestedRevision = revision > 0 ? revision : page.CurrentRevision;
            var pageRevision = await _pageService.GetOwnedRevisionAsync(
                    page.Id,
                    requestedRevision,
                    NeuCharPivotPageOwnerType.User,
                    userId,
                    CancellationToken)
                .ConfigureAwait(false);
            if (pageRevision == null)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            return new NeuCharPivotUserPageDraftDetail(
                page.Id,
                page.PageKey,
                page.Name,
                pageRevision.Revision,
                pageRevision.Status.ToString(),
                pageRevision.DefinitionJson,
                pageRevision.ChangeSetId);
        });
    }

    /// <summary>
    /// Lists FunctionRender capabilities that the current user may safely place
    /// in a page without requiring unbound mandatory parameters.
    /// </summary>
    [HttpGet]
    [ApiBind(ApiRequestMethod = CO2NET.WebApi.ApiRequestMethod.Get)]
    public async Task<AppResponseBase<List<NeuCharPivotUserFunctionCapability>>> GetCapabilities()
    {
        return await this.GetResponseAsync<List<NeuCharPivotUserFunctionCapability>>(async (_, _) =>
        {
            var userId = GetCurrentUserId();
            if (userId <= 0 || _tenantInfo?.MatchSuccess != true || _tenantInfo.Id <= 0)
            {
                throw new NcfExceptionBase(_localizer["Admin.PivotPage.NotFound"]);
            }

            var catalog = await _functionService.GetCatalogAsync(
                    moduleUid: null,
                    loadParameterOptions: false,
                    CancellationToken)
                .ConfigureAwait(false);
            var capabilities = new List<NeuCharPivotUserFunctionCapability>();
            foreach (var descriptor in catalog)
            {
                if (!descriptor.ModuleAvailable
                    || !descriptor.AllowGlobalPivot
                    || !descriptor.PivotPageScope.HasFlag(PivotPageScope.Tenant)
                    || descriptor.PivotPageScope.HasFlag(PivotPageScope.Owner)
                    || descriptor.PivotPageScope.HasFlag(PivotPageScope.Object)
                    || (descriptor.Parameters?.Any(item => item.IsRequired) ?? true))
                {
                    continue;
                }

                var authorization = await _userAuthorizationService
                    .EvaluateAsync(descriptor, CancellationToken)
                    .ConfigureAwait(false);
                if (authorization.Allowed)
                {
                    capabilities.Add(new NeuCharPivotUserFunctionCapability(
                        descriptor.ModuleUid,
                        descriptor.FunctionKey,
                        descriptor.Name,
                        descriptor.Description));
                }
            }

            return capabilities
                .OrderBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
        });
    }

    private async Task<IReadOnlySet<string>> GetAllowedUserFunctionKeysAsync(
        CancellationToken cancellationToken)
    {
        var catalog = await _functionService.GetCatalogAsync(
                moduleUid: null,
                loadParameterOptions: false,
                cancellationToken)
            .ConfigureAwait(false);
        var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var descriptor in catalog)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!descriptor.ModuleAvailable
                || !descriptor.AllowGlobalPivot
                || !descriptor.PivotPageScope.HasFlag(PivotPageScope.Tenant)
                || descriptor.PivotPageScope.HasFlag(PivotPageScope.Owner)
                || descriptor.PivotPageScope.HasFlag(PivotPageScope.Object))
            {
                continue;
            }

            var authorization = await _userAuthorizationService
                .EvaluateAsync(descriptor, cancellationToken)
                .ConfigureAwait(false);
            if (authorization.Allowed)
            {
                allowed.Add($"{descriptor.ModuleUid.Trim()}|{descriptor.FunctionKey.Trim()}");
            }
        }

        return allowed;
    }

    private int GetCurrentUserId()
    {
        var principal = _httpContextAccessor.HttpContext?.User;
        var rawUserId = principal?.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal?.FindFirstValue("sub");
        return int.TryParse(rawUserId, out var userId) ? userId : 0;
    }

    private void ThrowValidationFailure(
        IReadOnlyList<PivotPageValidationError> errors)
    {
        var codes = string.Join(
            ",",
            errors.Select(error => error.Code)
                .Where(code => !string.IsNullOrWhiteSpace(code))
                .Distinct());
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

public sealed record NeuCharPivotUserPageSummary(
    int PageId,
    string PageKey,
    string Name,
    int CurrentRevision,
    bool IsPublished);

public sealed record NeuCharPivotUserPageDraftDetail(
    int PageId,
    string PageKey,
    string Name,
    int Revision,
    string Status,
    string DefinitionJson,
    Guid? ChangeSetId);

public sealed record NeuCharPivotUserFunctionCapability(
    string ModuleUid,
    string FunctionKey,
    string Name,
    string Description);
