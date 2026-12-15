/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: DevIdentityBinding.cs
    File description: Stores an explicit dev identity to local administrator binding.

    Modified by: Senparc - 20261215
    Change description: v1.2.0-preview.7 Add explicit development identity binding management.

----------------------------------------------------------------*/

using Senparc.Ncf.Core.Models;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Senparc.Areas.Admin.Domain.Models.DatabaseModel;

/// <summary>
/// Maps one stable OIDC identity to one local administrator and tenant.
/// </summary>
[Table(Register.DATABASE_PREFIX + nameof(DevIdentityBinding) + "s")]
public sealed class DevIdentityBinding : EntityBase<int>
{
    [Required, MaxLength(512)]
    public string Issuer { get; private set; } = string.Empty;

    [Required, MaxLength(255)]
    public string Subject { get; private set; } = string.Empty;

    [Required, MaxLength(128)]
    public string TenantKey { get; private set; } = string.Empty;

    public int AdminUserId { get; private set; }

    public DateTime BoundAtUtc { get; private set; }

    public DateTime? RevokedAtUtc { get; private set; }

    private DevIdentityBinding()
    {
    }

    public DevIdentityBinding(string issuer, string subject, string tenantKey, int adminUserId)
    {
        Issuer = issuer;
        Subject = subject;
        TenantKey = tenantKey;
        AdminUserId = adminUserId;
        BoundAtUtc = DateTime.UtcNow;
    }

    public bool IsActive => !RevokedAtUtc.HasValue;

    public void Revoke()
    {
        RevokedAtUtc ??= DateTime.UtcNow;
    }
}
