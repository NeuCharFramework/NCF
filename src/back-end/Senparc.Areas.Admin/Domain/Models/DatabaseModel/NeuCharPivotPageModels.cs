/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPageModels.cs
    File description: Tenant and owner scoped Pivot page persistence models

    Created by: Senparc - 20261201

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Senparc.Ncf.Core.Models;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Senparc.Areas.Admin.Domain.Models.DatabaseModel;

/// <summary>Identifies the lifecycle state of one persisted Pivot page revision.</summary>
public enum NeuCharPivotPageRevisionStatus
{
    Draft,
    Published,
    Retired
}

/// <summary>Identifies the identity namespace that owns a Pivot page.</summary>
public enum NeuCharPivotPageOwnerType
{
    Admin = 0,
    User = 1
}

/// <summary>
/// Stores the tenant and namespaced owner for one safe Pivot page identity.
/// Page content is stored in immutable revisions rather than being overwritten.
/// </summary>
[Table(Register.DATABASE_PREFIX + nameof(NeuCharPivotPage))]
[Serializable]
public class NeuCharPivotPage : EntityBase<int>
{
    [Required, MaxLength(100)]
    public string PageKey { get; private set; }

    [Required, MaxLength(200)]
    public string Name { get; private set; }

    public string Description { get; private set; }

    public int AdminUserId { get; private set; }

    /// <summary>
    /// Gets the owner identity namespace. The legacy AdminUserId remains for
    /// backward compatibility with pages created before owner namespaces existed.
    /// </summary>
    public NeuCharPivotPageOwnerType OwnerType { get; private set; }

    /// <summary>Gets the owner identifier in the selected identity namespace.</summary>
    public int? OwnerId { get; private set; }

    public int CurrentRevision { get; private set; }

    public int? PublishedRevisionId { get; private set; }

    public bool IsEnabled { get; private set; }

    private NeuCharPivotPage() { }

    /// <summary>Initializes a page identity with server-derived owner information.</summary>
    public NeuCharPivotPage(string pageKey, string name, int adminUserId)
    {
        PageKey = NormalizePageKey(pageKey);
        Name = string.IsNullOrWhiteSpace(name) ? PageKey : name.Trim();
        Description = string.Empty;
        AdminUserId = adminUserId;
        OwnerType = NeuCharPivotPageOwnerType.Admin;
        OwnerId = adminUserId;
        CurrentRevision = 0;
        IsEnabled = true;
    }

    /// <summary>
    /// Initializes a page with a namespaced owner. User-owned pages never reuse
    /// the legacy administrator identity column.
    /// </summary>
    public NeuCharPivotPage(
        string pageKey,
        string name,
        NeuCharPivotPageOwnerType ownerType,
        int ownerId)
    {
        if (ownerId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ownerId));
        }

        PageKey = NormalizePageKey(pageKey);
        Name = string.IsNullOrWhiteSpace(name) ? PageKey : name.Trim();
        Description = string.Empty;
        OwnerType = ownerType;
        OwnerId = ownerId;
        AdminUserId = ownerType == NeuCharPivotPageOwnerType.Admin ? ownerId : 0;
        CurrentRevision = 0;
        IsEnabled = true;
    }

    /// <summary>Determines whether this page belongs to the supplied owner namespace.</summary>
    public bool IsOwnedBy(NeuCharPivotPageOwnerType ownerType, int ownerId)
    {
        if (ownerId <= 0 || OwnerType != ownerType)
        {
            return false;
        }

        return OwnerId == ownerId
            || (ownerType == NeuCharPivotPageOwnerType.Admin
                && OwnerId == null
                && AdminUserId == ownerId);
    }

    /// <summary>Updates page metadata without changing the current published revision.</summary>
    public void UpdateInfo(string name, string description, bool isEnabled)
    {
        Name = string.IsNullOrWhiteSpace(name) ? Name : name.Trim();
        Description = description?.Trim() ?? string.Empty;
        IsEnabled = isEnabled;
        SetUpdateTime();
    }

    /// <summary>Records the next immutable draft revision number.</summary>
    public void AdvanceRevision()
    {
        CurrentRevision++;
        SetUpdateTime();
    }

    /// <summary>Marks an owned revision as published.</summary>
    public void SetPublishedRevision(int revisionId)
    {
        if (revisionId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(revisionId));
        }
        PublishedRevisionId = revisionId;
        SetUpdateTime();
    }

    /// <summary>Normalizes a page key for tenant-local lookup.</summary>
    public static string NormalizePageKey(string pageKey)
    {
        var normalized = (pageKey ?? string.Empty).Trim().ToLowerInvariant();
        return normalized.TrimStart('/').Trim();
    }
}

/// <summary>
/// Stores one immutable JSON page definition, namespaced owner and publish state.
/// </summary>
[Table(Register.DATABASE_PREFIX + nameof(NeuCharPivotPageRevision))]
[Serializable]
public class NeuCharPivotPageRevision : EntityBase<int>
{
    public int PageId { get; private set; }

    public int Revision { get; private set; }

    public int SchemaVersion { get; private set; }

    [Required]
    public string DefinitionJson { get; private set; }

    public NeuCharPivotPageRevisionStatus Status { get; private set; }

    public int AdminUserId { get; private set; }

    /// <summary>Gets the owner identity namespace for this revision.</summary>
    public NeuCharPivotPageOwnerType OwnerType { get; private set; }

    /// <summary>Gets the owner identifier in the selected identity namespace.</summary>
    public int? OwnerId { get; private set; }

    public Guid? ChangeSetId { get; private set; }

    private NeuCharPivotPageRevision() { }

    /// <summary>Creates a draft revision from already validated page JSON.</summary>
    public NeuCharPivotPageRevision(
        int pageId,
        int revision,
        int schemaVersion,
        string definitionJson,
        int adminUserId,
        Guid? changeSetId = null)
    {
        if (pageId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageId));
        }
        if (revision <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(revision));
        }
        if (schemaVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        }
        if (string.IsNullOrWhiteSpace(definitionJson))
        {
            throw new ArgumentException("A page definition is required.", nameof(definitionJson));
        }

        PageId = pageId;
        Revision = revision;
        SchemaVersion = schemaVersion;
        DefinitionJson = definitionJson.Trim();
        AdminUserId = adminUserId;
        OwnerType = NeuCharPivotPageOwnerType.Admin;
        OwnerId = adminUserId;
        ChangeSetId = changeSetId;
        Status = NeuCharPivotPageRevisionStatus.Draft;
    }

    /// <summary>Creates a revision for a namespaced owner.</summary>
    public NeuCharPivotPageRevision(
        int pageId,
        int revision,
        int schemaVersion,
        string definitionJson,
        NeuCharPivotPageOwnerType ownerType,
        int ownerId,
        Guid? changeSetId = null)
    {
        if (pageId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(pageId));
        }
        if (revision <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(revision));
        }
        if (schemaVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(schemaVersion));
        }
        if (ownerId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(ownerId));
        }
        if (string.IsNullOrWhiteSpace(definitionJson))
        {
            throw new ArgumentException("A page definition is required.", nameof(definitionJson));
        }

        PageId = pageId;
        Revision = revision;
        SchemaVersion = schemaVersion;
        DefinitionJson = definitionJson.Trim();
        OwnerType = ownerType;
        OwnerId = ownerId;
        AdminUserId = ownerType == NeuCharPivotPageOwnerType.Admin ? ownerId : 0;
        ChangeSetId = changeSetId;
        Status = NeuCharPivotPageRevisionStatus.Draft;
    }

    /// <summary>Marks this revision as published.</summary>
    public void MarkPublished()
    {
        Status = NeuCharPivotPageRevisionStatus.Published;
        SetUpdateTime();
    }

    /// <summary>Retires this revision after a later revision is published.</summary>
    public void MarkRetired()
    {
        Status = NeuCharPivotPageRevisionStatus.Retired;
        SetUpdateTime();
    }
}
