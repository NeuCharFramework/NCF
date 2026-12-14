/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPublishedFunctionUserAuthorizationService.cs
    File description: Claims-based ordinary-user Function authorization

    Created by: Senparc - 20261202

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Senparc.Ncf.Core.Config;
using Senparc.Ncf.Core.MultiTenant;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Describes the result of evaluating the current authenticated user's
/// role and permission claims against a published Function declaration.
/// </summary>
public sealed record NeuCharPivotPublishedFunctionUserAuthorizationResult(
    bool Allowed,
    string Code,
    string Reason);

/// <summary>
/// Resolves explicit ordinary-user role and permission claims for a published
/// Function. The resolver is intentionally fail-closed when a constrained
/// Function has no matching claim.
/// </summary>
public sealed class NeuCharPivotPublishedFunctionUserAuthorizationService
{
    private static readonly string[] PermissionClaimTypes =
    {
        "permission",
        "permissions"
    };

    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly RequestTenantInfo _tenantInfo;

    public NeuCharPivotPublishedFunctionUserAuthorizationService(
        IHttpContextAccessor httpContextAccessor,
        RequestTenantInfo tenantInfo)
    {
        _httpContextAccessor = httpContextAccessor;
        _tenantInfo = tenantInfo;
    }

    /// <summary>
    /// Gets the current authenticated principal for server-side capability
    /// providers. Callers must not replace it with request payload data.
    /// </summary>
    public ClaimsPrincipal? CurrentPrincipal =>
        _httpContextAccessor.HttpContext?.User;

    /// <summary>
    /// Evaluates the current authenticated principal against the Function's
    /// declared role and permission requirements.
    /// </summary>
    public Task<NeuCharPivotPublishedFunctionUserAuthorizationResult> EvaluateAsync(
        NeuCharFunctionDescriptor descriptor,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (descriptor == null)
        {
            return Task.FromResult(Deny(
                "function-descriptor-missing",
                "The published Function descriptor is missing."));
        }

        var principal = _httpContextAccessor.HttpContext?.User;
        if (principal?.Identity?.IsAuthenticated != true)
        {
            return Task.FromResult(Deny(
                "function-user-unauthenticated",
                "An authenticated user is required."));
        }

        var userId = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue("sub");
        if (!int.TryParse(userId, out var parsedUserId) || parsedUserId <= 0)
        {
            return Task.FromResult(Deny(
                "function-user-invalid",
                "The authenticated user identifier is invalid."));
        }

        if (SiteConfig.SenparcCoreSetting.EnableMultiTenant)
        {
            if (_tenantInfo == null
                || !_tenantInfo.MatchSuccess
                || _tenantInfo.Id <= 0
                || string.IsNullOrWhiteSpace(_tenantInfo.TenantKey))
            {
                return Task.FromResult(Deny(
                    "function-tenant-context-invalid",
                    "The current tenant context is invalid."));
            }

            var tenantClaims = principal.FindAll("TenantKey").ToArray();
            if (tenantClaims.Length != 1
                || !string.Equals(
                    tenantClaims[0].Value,
                    _tenantInfo.TenantKey,
                    StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult(Deny(
                    "function-tenant-claim-mismatch",
                    "The authenticated user is not bound to the current tenant."));
            }
        }

        var requiredRoles = Normalize(descriptor.GlobalPivotRoleCodes);
        var requiredPermissions = Normalize(descriptor.GlobalPivotPermissionCodes);
        var userRoles = ReadValues(principal, ClaimTypes.Role, "role", "roles");
        var userPermissions = ReadValues(principal, PermissionClaimTypes);

        if (requiredRoles.Count > 0
            && !requiredRoles.Any(userRoles.Contains))
        {
            return Task.FromResult(Deny(
                "function-user-role-denied",
                "The authenticated user does not have a required Function role."));
        }

        if (requiredPermissions.Count > 0
            && !requiredPermissions.Any(userPermissions.Contains))
        {
            return Task.FromResult(Deny(
                "function-user-permission-denied",
                "The authenticated user does not have a required Function permission."));
        }

        return Task.FromResult(new NeuCharPivotPublishedFunctionUserAuthorizationResult(
            true,
            "function-user-authorized",
            $"The authenticated user {parsedUserId} satisfied the published Function claim policy."));
    }

    private static HashSet<string> ReadValues(
        ClaimsPrincipal principal,
        params string[] claimTypes)
    {
        var typeSet = new HashSet<string>(
            claimTypes ?? Array.Empty<string>(),
            StringComparer.OrdinalIgnoreCase);
        return principal.Claims
            .Where(claim => typeSet.Contains(claim.Type))
            .SelectMany(claim => Split(claim.Value))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static HashSet<string> Normalize(IEnumerable<string> values) =>
        (values ?? Array.Empty<string>())
            .SelectMany(Split)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> Split(string value) =>
        (value ?? string.Empty)
            .Split(new[] { ',', ';', ' ', '\t', '\r', '\n' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    private static NeuCharPivotPublishedFunctionUserAuthorizationResult Deny(
        string code,
        string reason) =>
        new(false, code, reason);
}
