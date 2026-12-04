/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPageService.cs
    File description: Tenant and owner scoped Pivot page revision service

    Created by: Senparc - 20261201

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Senparc.Areas.Admin.ACL;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Enums;
using Senparc.Ncf.Shared.Abstractions.Looping;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Provides owner-scoped persistence operations for safe Pivot pages.
/// Every query includes the current administrator owner predicate in addition
/// to the tenant-aware repository filter inherited from NCF.
/// </summary>
public sealed class NeuCharPivotPageService : BaseClientService<NeuCharPivotPage>
{
    private readonly INeuCharPivotPageRepository _pageRepository;
    private readonly NeuCharPivotPageRevisionService _revisionService;

    public NeuCharPivotPageService(
        INeuCharPivotPageRepository pageRepository,
        NeuCharPivotPageRevisionService revisionService,
        IServiceProvider serviceProvider)
        : base(pageRepository, serviceProvider)
    {
        _pageRepository = pageRepository;
        _revisionService = revisionService;
    }

    /// <summary>Loads a legacy Admin-owned page through the Admin owner namespace.</summary>
    public Task<NeuCharPivotPage> GetOwnedAsync(int pageId, int adminUserId) =>
        GetOwnedAsync(pageId, NeuCharPivotPageOwnerType.Admin, adminUserId);

    /// <summary>Loads a legacy Admin-owned page by normalized key.</summary>
    public Task<NeuCharPivotPage> GetOwnedByPageKeyAsync(string pageKey, int adminUserId) =>
        GetOwnedByPageKeyAsync(pageKey, NeuCharPivotPageOwnerType.Admin, adminUserId);

    /// <summary>Loads a page through its tenant-local namespaced owner boundary.</summary>
    public Task<NeuCharPivotPage> GetOwnedAsync(
        int pageId,
        NeuCharPivotPageOwnerType ownerType,
        int ownerId) =>
        GetObjectAsync(page =>
            page.Id == pageId &&
            page.OwnerType == ownerType &&
            (page.OwnerId == ownerId ||
             (ownerType == NeuCharPivotPageOwnerType.Admin &&
              page.OwnerId == null &&
              page.AdminUserId == ownerId)));

    /// <summary>Loads a page by key through its tenant-local namespaced owner boundary.</summary>
    public Task<NeuCharPivotPage> GetOwnedByPageKeyAsync(
        string pageKey,
        NeuCharPivotPageOwnerType ownerType,
        int ownerId) =>
        GetObjectAsync(page =>
            page.PageKey == NeuCharPivotPage.NormalizePageKey(pageKey) &&
            page.OwnerType == ownerType &&
            (page.OwnerId == ownerId ||
             (ownerType == NeuCharPivotPageOwnerType.Admin &&
              page.OwnerId == null &&
              page.AdminUserId == ownerId)));

    /// <summary>
    /// Loads the enabled published page for the current tenant without crossing an administrator owner boundary.
    /// The repository's tenant filter remains authoritative for the tenant scope.
    /// </summary>
    public async Task<(NeuCharPivotPage Page, NeuCharPivotPageRevision Revision)> GetPublishedAsync(
        string pageKey,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var page = await GetObjectAsync(item =>
                item.PageKey == NeuCharPivotPage.NormalizePageKey(pageKey)
                && item.IsEnabled
                && item.PublishedRevisionId.HasValue)
            .ConfigureAwait(false);
        if (page?.PublishedRevisionId is not int revisionId)
        {
            return (null, null);
        }

        var revision = await _revisionService.GetObjectAsync(item =>
                item.Id == revisionId
                && item.PageId == page.Id
                && item.Status == NeuCharPivotPageRevisionStatus.Published)
            .ConfigureAwait(false);
        return revision == null ? (null, null) : (page, revision);
    }

    /// <summary>Persists an owner-checked page after a state transition.</summary>
    public Task SavePageAsync(NeuCharPivotPage page) => SaveObjectAsync(page);

    /// <summary>Creates a tenant-bound page identity from server-provided owner data.</summary>
    public async Task<NeuCharPivotPage> CreateAsync(
        string pageKey,
        string name,
        int adminUserId)
        => await CreateOwnedAsync(
            pageKey,
            name,
            NeuCharPivotPageOwnerType.Admin,
            adminUserId).ConfigureAwait(false);

    /// <summary>Creates a page with an explicit server-owned namespace and identity.</summary>
    public async Task<NeuCharPivotPage> CreateOwnedAsync(
        string pageKey,
        string name,
        NeuCharPivotPageOwnerType ownerType,
        int ownerId)
    {
        var page = new NeuCharPivotPage(pageKey, name, ownerType, ownerId);
        await SaveObjectAsync(page).ConfigureAwait(false);
        return page;
    }

    /// <summary>Lists pages in the current tenant and namespaced owner scope.</summary>
    public async Task<IReadOnlyList<NeuCharPivotPage>> GetOwnedListAsync(
        NeuCharPivotPageOwnerType ownerType,
        int ownerId)
    {
        var pages = await GetFullListAsync(
                page =>
                    page.OwnerType == ownerType &&
                    (page.OwnerId == ownerId ||
                     (ownerType == NeuCharPivotPageOwnerType.Admin &&
                      page.OwnerId == null &&
                      page.AdminUserId == ownerId)),
                page => page.PageKey,
                OrderingType.Ascending)
            .ConfigureAwait(false);
        return pages?.ToList() ?? new List<NeuCharPivotPage>();
    }

    /// <summary>
    /// Creates an immutable draft revision after the caller has validated the DSL.
    /// The page and revision are both checked against the current administrator.
    /// </summary>
    public async Task<NeuCharPivotPageRevision> CreateDraftRevisionAsync(
        int pageId,
        string definitionJson,
        int schemaVersion,
        int adminUserId,
        Guid? changeSetId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var page = await GetOwnedAsync(pageId, adminUserId).ConfigureAwait(false)
            ?? throw new KeyNotFoundException("The Pivot page does not exist.");
        page.AdvanceRevision();
        await SaveObjectAsync(page).ConfigureAwait(false);

        var revision = new NeuCharPivotPageRevision(
            page.Id,
            page.CurrentRevision,
            schemaVersion,
            definitionJson,
            adminUserId,
            changeSetId);
        await _revisionService.SaveAsync(revision).ConfigureAwait(false);
        return revision;
    }

    /// <summary>
    /// Creates an immutable draft revision for a namespaced owner.
    /// </summary>
    public async Task<NeuCharPivotPageRevision> CreateOwnedDraftRevisionAsync(
        int pageId,
        string definitionJson,
        int schemaVersion,
        NeuCharPivotPageOwnerType ownerType,
        int ownerId,
        Guid? changeSetId = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var page = await GetOwnedAsync(pageId, ownerType, ownerId).ConfigureAwait(false)
            ?? throw new KeyNotFoundException("The Pivot page does not exist.");
        page.AdvanceRevision();
        await SaveObjectAsync(page).ConfigureAwait(false);

        var revision = new NeuCharPivotPageRevision(
            page.Id,
            page.CurrentRevision,
            schemaVersion,
            definitionJson,
            ownerType,
            ownerId,
            changeSetId);
        await _revisionService.SaveAsync(revision).ConfigureAwait(false);
        return revision;
    }

    /// <summary>Loads an owned revision through both page and owner boundaries.</summary>
    public async Task<NeuCharPivotPageRevision> GetOwnedRevisionAsync(
        int pageId,
        int revision,
        int adminUserId,
        CancellationToken cancellationToken = default)
        => await GetOwnedRevisionAsync(
            pageId,
            revision,
            NeuCharPivotPageOwnerType.Admin,
            adminUserId,
            cancellationToken).ConfigureAwait(false);

    /// <summary>Loads a revision through the namespaced page owner boundary.</summary>
    public async Task<NeuCharPivotPageRevision> GetOwnedRevisionAsync(
        int pageId,
        int revision,
        NeuCharPivotPageOwnerType ownerType,
        int ownerId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var page = await GetOwnedAsync(pageId, ownerType, ownerId).ConfigureAwait(false);
        if (page == null)
        {
            return null;
        }

        return await _revisionService.GetObjectAsync(
            item => item.PageId == page.Id &&
                    item.Revision == revision &&
                    item.OwnerType == ownerType &&
                    (item.OwnerId == ownerId ||
                     (ownerType == NeuCharPivotPageOwnerType.Admin &&
                      item.OwnerId == null &&
                      item.AdminUserId == ownerId))).ConfigureAwait(false);
    }

    /// <summary>Loads one revision by id through its owner page boundary.</summary>
    public async Task<NeuCharPivotPageRevision> GetOwnedRevisionByIdAsync(
        int pageId,
        int revisionId,
        int adminUserId,
        CancellationToken cancellationToken = default)
        => await GetOwnedRevisionByIdAsync(
            pageId,
            revisionId,
            NeuCharPivotPageOwnerType.Admin,
            adminUserId,
            cancellationToken).ConfigureAwait(false);

    /// <summary>Loads a revision by ID through the namespaced page owner boundary.</summary>
    public async Task<NeuCharPivotPageRevision> GetOwnedRevisionByIdAsync(
        int pageId,
        int revisionId,
        NeuCharPivotPageOwnerType ownerType,
        int ownerId,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var page = await GetOwnedAsync(pageId, ownerType, ownerId).ConfigureAwait(false);
        if (page == null)
        {
            return null;
        }

        return await _revisionService.GetObjectAsync(
            item => item.Id == revisionId &&
                    item.PageId == page.Id &&
                    item.OwnerType == ownerType &&
                    (item.OwnerId == ownerId ||
                     (ownerType == NeuCharPivotPageOwnerType.Admin &&
                      item.OwnerId == null &&
                      item.AdminUserId == ownerId))).ConfigureAwait(false);
    }

    /// <summary>Persists a revision after a publish or rollback state transition.</summary>
    public Task SaveRevisionAsync(NeuCharPivotPageRevision revision) =>
        _revisionService.SaveAsync(revision);
}

/// <summary>Persists page revisions while retaining the repository tenant filter.</summary>
public sealed class NeuCharPivotPageRevisionService : BaseClientService<NeuCharPivotPageRevision>
{
    public NeuCharPivotPageRevisionService(
        INeuCharPivotPageRevisionRepository repository,
        IServiceProvider serviceProvider)
        : base(repository, serviceProvider)
    {
    }

    /// <summary>Saves a revision created by the page service.</summary>
    public Task SaveAsync(NeuCharPivotPageRevision revision) =>
        SaveObjectAsync(revision);
}
