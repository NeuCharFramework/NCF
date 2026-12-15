/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: DevIdentityBindingService.cs
    File description: Explicit dev identity binding and lookup behavior.

    Modified by: Senparc - 20261215
    Change description: v1.2.0-preview.7 Add explicit development identity binding management.

----------------------------------------------------------------*/

using Senparc.Areas.Admin.ACL.Repository;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using System;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Validated identity claims received from a separately validated OIDC/device flow.
/// Token signature and issuer validation belong to the dev/OIDC client integration.
/// </summary>
public sealed record DevIdentityClaims(string Issuer, string Subject, string? TenantKey);

/// <summary>
/// Persists explicit dev identity bindings without changing the existing local login protocol.
/// </summary>
public sealed class DevIdentityBindingService : BaseClientService<DevIdentityBinding>
{
    public DevIdentityBindingService(
        IDevIdentityBindingRepository repository,
        IServiceProvider serviceProvider)
        : base(repository, serviceProvider)
    {
    }

    public async Task<DevIdentityBinding> BindAsync(
        DevIdentityClaims claims,
        int adminUserId)
    {
        var identity = Normalize(claims);
        if (adminUserId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(adminUserId));
        }

        var existing = await GetObjectAsync(item =>
            item.Issuer == identity.Issuer
            && item.Subject == identity.Subject
            && item.TenantKey == identity.TenantKey).ConfigureAwait(false);

        if (existing != null)
        {
            if (existing.AdminUserId != adminUserId && existing.RevokedAtUtc == null)
            {
                throw new InvalidOperationException("该 dev 身份已绑定其他本地管理员。");
            }

            if (existing.RevokedAtUtc != null)
            {
                throw new InvalidOperationException("该 dev 身份已撤销，请重新发起授权。");
            }

            return existing;
        }

        var adminBinding = await GetObjectAsync(item =>
            item.AdminUserId == adminUserId
            && item.Issuer == identity.Issuer
            && item.TenantKey == identity.TenantKey
            && item.RevokedAtUtc == null).ConfigureAwait(false);
        if (adminBinding != null && adminBinding.Subject != identity.Subject)
        {
            throw new InvalidOperationException("该本地管理员在此租户已有其他 dev 身份绑定。");
        }

        var binding = new DevIdentityBinding(
            identity.Issuer,
            identity.Subject,
            identity.TenantKey,
            adminUserId);
        await SaveObjectAsync(binding).ConfigureAwait(false);
        return binding;
    }

    public async Task<DevIdentityBinding?> FindActiveAsync(DevIdentityClaims claims)
    {
        var identity = Normalize(claims);
        return await GetObjectAsync(item =>
            item.Issuer == identity.Issuer
            && item.Subject == identity.Subject
            && item.TenantKey == identity.TenantKey
            && item.RevokedAtUtc == null).ConfigureAwait(false);
    }

    public async Task RevokeAsync(DevIdentityClaims claims, int adminUserId)
    {
        var binding = await FindActiveAsync(claims).ConfigureAwait(false);
        if (binding == null || binding.AdminUserId != adminUserId)
        {
            throw new InvalidOperationException("无权撤销该 dev 身份绑定。");
        }

        binding.Revoke();
        await SaveObjectAsync(binding).ConfigureAwait(false);
    }

    public static (string Issuer, string Subject, string TenantKey) Normalize(DevIdentityClaims claims)
    {
        if (claims == null)
        {
            throw new ArgumentNullException(nameof(claims));
        }

        var issuer = claims.Issuer?.Trim().TrimEnd('/');
        if (!Uri.TryCreate(issuer, UriKind.Absolute, out var issuerUri)
            || issuerUri.Scheme != Uri.UriSchemeHttps
            || !string.IsNullOrEmpty(issuerUri.Fragment)
            || !string.IsNullOrEmpty(issuerUri.Query))
        {
            throw new ArgumentException("issuer 必须是无查询和片段的 HTTPS 地址。", nameof(claims));
        }

        var subject = claims.Subject?.Trim();
        if (string.IsNullOrEmpty(subject) || subject.Length > 255)
        {
            throw new ArgumentException("subject 不能为空且长度不能超过 255。", nameof(claims));
        }

        var tenantKey = claims.TenantKey?.Trim() ?? string.Empty;
        if (tenantKey.Length > 128)
        {
            throw new ArgumentException("tenantKey 长度不能超过 128。", nameof(claims));
        }

        return (issuer!, subject, tenantKey);
    }
}
