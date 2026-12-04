/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPageChangeSetTargetHandler.cs
    File description: ChangeSet promotion and rollback bridge for Pivot pages

    Created by: Senparc - 20261201

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Senparc.Ncf.Shared.Abstractions.Looping;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Applies a ChangeSet to a tenant and owner scoped Pivot page only after
/// generic evidence and approval gates have passed.
/// </summary>
public sealed class NeuCharPivotPageChangeSetTargetHandler :
    IChangeSetTargetHandler,
    IChangeSetTargetPromoter
{
    private readonly NeuCharPivotPageService _pages;

    public NeuCharPivotPageChangeSetTargetHandler(NeuCharPivotPageService pages)
    {
        _pages = pages;
    }

    public ChangeSetTargetType TargetType => ChangeSetTargetType.PivotPage;

    public async Task<ChangeSetTargetState?> GetCurrentAsync(
        int tenantId,
        int ownerId,
        string targetId,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseTargetId(
                targetId,
                out var ownerType,
                out var pageKey))
        {
            return null;
        }

        var page = await _pages.GetOwnedByPageKeyAsync(
                pageKey,
                ownerType,
                ownerId)
            .ConfigureAwait(false);
        if (page == null || (tenantId > 0 && page.TenantId != tenantId))
        {
            return null;
        }

        var publishedRevision = page.PublishedRevisionId is int publishedId
            ? await _pages.GetOwnedRevisionByIdAsync(
                    page.Id,
                    publishedId,
                    ownerType,
                    ownerId,
                    cancellationToken)
                .ConfigureAwait(false)
            : null;

        return new ChangeSetTargetState(
            page.PageKey,
            publishedRevision?.Revision.ToString() ?? "0",
            page.PublishedRevisionId is int rollbackRevisionId
                ? $"pivot-page-revision:{rollbackRevisionId}"
                : null);
    }

    public async Task<ChangeSetTargetOperationResult> PromoteAsync(
        int tenantId,
        int ownerId,
        string targetId,
        string proposedRevision,
        string changeSetId,
        CancellationToken cancellationToken = default)
    {
        if (!int.TryParse(proposedRevision, out var revisionNumber) || revisionNumber <= 0)
        {
            return new(false, "The Pivot page proposed revision is invalid.");
        }
        if (!Guid.TryParse(changeSetId, out var parsedChangeSetId))
        {
            return new(false, "The ChangeSet id is invalid.");
        }

        if (!TryParseTargetId(
                targetId,
                out var ownerType,
                out var pageKey))
        {
            return new(false, "The Pivot page target is invalid.");
        }

        var page = await _pages.GetOwnedByPageKeyAsync(
                pageKey,
                ownerType,
                ownerId)
            .ConfigureAwait(false);
        if (page == null || (tenantId > 0 && page.TenantId != tenantId))
        {
            return new(false, "The Pivot page was not found in the current scope.");
        }
        if (page.CurrentRevision != revisionNumber)
        {
            return new(false, "The Pivot page revision is stale.");
        }

        var revision = await _pages.GetOwnedRevisionAsync(
                page.Id,
                revisionNumber,
                ownerType,
                ownerId,
                cancellationToken)
            .ConfigureAwait(false);
        if (revision == null ||
            revision.Status != NeuCharPivotPageRevisionStatus.Draft ||
            revision.ChangeSetId != parsedChangeSetId)
        {
            return new(false, "The Pivot page draft is missing or is not bound to the ChangeSet.");
        }

        if (page.PublishedRevisionId is int previousRevisionId &&
            previousRevisionId != revision.Id)
        {
            var previous = await _pages.GetOwnedRevisionByIdAsync(
                    page.Id,
                    previousRevisionId,
                    ownerId,
                    cancellationToken)
                .ConfigureAwait(false);
            if (previous != null)
            {
                previous.MarkRetired();
                await _pages.SaveRevisionAsync(previous).ConfigureAwait(false);
            }
        }

        revision.MarkPublished();
        await _pages.SaveRevisionAsync(revision).ConfigureAwait(false);
        page.SetPublishedRevision(revision.Id);
        await _pages.SavePageAsync(page).ConfigureAwait(false);

        return new(true, NewRevision: revision.Revision.ToString());
    }

    public async Task<ChangeSetTargetOperationResult> RollbackAsync(
        int tenantId,
        int ownerId,
        string targetId,
        string rollbackReference,
        CancellationToken cancellationToken = default)
    {
        if (!TryParseRevisionReference(rollbackReference, out var revisionId))
        {
            return new(false, "The Pivot page rollback reference is invalid.");
        }

        if (!TryParseTargetId(
                targetId,
                out var ownerType,
                out var pageKey))
        {
            return new(false, "The Pivot page target is invalid.");
        }

        var page = await _pages.GetOwnedByPageKeyAsync(
                pageKey,
                ownerType,
                ownerId)
            .ConfigureAwait(false);
        if (page == null || (tenantId > 0 && page.TenantId != tenantId))
        {
            return new(false, "The Pivot page was not found in the current scope.");
        }

        var target = await _pages.GetOwnedRevisionByIdAsync(
                page.Id,
                revisionId,
                ownerType,
                ownerId,
                cancellationToken)
            .ConfigureAwait(false);
        if (target == null)
        {
            return new(false, "The Pivot page rollback revision was not found.");
        }

        if (page.PublishedRevisionId is int previousRevisionId &&
            previousRevisionId != target.Id)
        {
            var previous = await _pages.GetOwnedRevisionByIdAsync(
                    page.Id,
                    previousRevisionId,
                    ownerId,
                    cancellationToken)
                .ConfigureAwait(false);
            if (previous != null)
            {
                previous.MarkRetired();
                await _pages.SaveRevisionAsync(previous).ConfigureAwait(false);
            }
        }

        target.MarkPublished();
        await _pages.SaveRevisionAsync(target).ConfigureAwait(false);
        page.SetPublishedRevision(target.Id);
        await _pages.SavePageAsync(page).ConfigureAwait(false);
        return new(true, NewRevision: target.Revision.ToString());
    }

    private static bool TryParseRevisionReference(string value, out int revisionId)
    {
        revisionId = 0;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        const string prefix = "pivot-page-revision:";
        return value.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) &&
               int.TryParse(value[prefix.Length..], out revisionId) &&
               revisionId > 0;
    }

    private static bool TryParseTargetId(
        string value,
        out NeuCharPivotPageOwnerType ownerType,
        out string pageKey)
    {
        ownerType = NeuCharPivotPageOwnerType.Admin;
        pageKey = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim();
        const string userPrefix = "User:";
        if (normalized.StartsWith(userPrefix, StringComparison.OrdinalIgnoreCase))
        {
            ownerType = NeuCharPivotPageOwnerType.User;
            pageKey = normalized[userPrefix.Length..].Trim();
        }
        else
        {
            pageKey = normalized;
        }

        return !string.IsNullOrWhiteSpace(pageKey);
    }
}
