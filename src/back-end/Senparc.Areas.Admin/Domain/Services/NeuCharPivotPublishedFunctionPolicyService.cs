/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPublishedFunctionPolicyService.cs
    File description: Ordinary-user published Pivot Function preflight policy

    Created by: Senparc - 20261202

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Senparc.Ncf.Shared.Abstractions.Pivot;
using System.Text.Json;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Services;

public sealed record NeuCharPivotPublishedFunctionPolicyResult(
    bool Allowed,
    string Code,
    string Reason,
    string ModuleUid = "",
    string FunctionKey = "");

/// <summary>
/// Applies a conservative ordinary-user policy before any published page Function can execute.
/// </summary>
public sealed class NeuCharPivotPublishedFunctionPolicyService
{
    private readonly NeuCharFunctionService _functionService;
    private readonly NeuCharFunctionProvitAccessService _accessPolicyService;
    private readonly NeuCharPivotPublishedFunctionUserAuthorizationService _userAuthorizationService;
    private readonly IReadOnlyList<IPivotObjectAuthorizationProvider> _objectProviders;

    public NeuCharPivotPublishedFunctionPolicyService(
        NeuCharFunctionService functionService,
        NeuCharFunctionProvitAccessService accessPolicyService,
        NeuCharPivotPublishedFunctionUserAuthorizationService userAuthorizationService,
        IEnumerable<IPivotObjectAuthorizationProvider> objectProviders)
    {
        _functionService = functionService;
        _accessPolicyService = accessPolicyService;
        _userAuthorizationService = userAuthorizationService;
        _objectProviders = objectProviders?.ToArray()
            ?? Array.Empty<IPivotObjectAuthorizationProvider>();
    }

    public async Task<NeuCharPivotPublishedFunctionPolicyResult> EvaluateAsync(
        PivotPageDefinition definition,
        string nodeId,
        int currentTenantId,
        CancellationToken cancellationToken = default,
        JsonElement? suppliedParameters = null)
    {
        if (definition == null || definition.TenantId != currentTenantId)
            return Denied("tenant-mismatch", "The published page does not belong to the current tenant.");

        var node = FindFunctionNode(definition.Nodes, nodeId);
        if (node == null)
            return Denied("function-node-missing", "The requested published Function node does not exist.");
        var requiresObject = node.RequiredScope.HasFlag(PivotPageScope.Object);
        if (node.RequiredScope.HasFlag(PivotPageScope.Owner)
            || !node.RequiredScope.HasFlag(PivotPageScope.Tenant))
        {
            return Denied("function-scope-not-public", "The Function requires an owner or object scope.");
        }

        var descriptor = (await _functionService.GetCatalogAsync(
                node.ModuleUid, false, cancellationToken).ConfigureAwait(false))
            .FirstOrDefault(item => string.Equals(
                item.FunctionKey, node.FunctionKey, StringComparison.OrdinalIgnoreCase));
        if (descriptor == null || !descriptor.ModuleAvailable)
            return Denied("function-unavailable", "The Function is unavailable.");
        if (!descriptor.AllowGlobalPivot
            || !descriptor.PivotPageScope.HasFlag(PivotPageScope.Tenant)
            || descriptor.PivotPageScope.HasFlag(PivotPageScope.Owner)
            || descriptor.PivotPageScope.HasFlag(PivotPageScope.Object) != requiresObject)
        {
            return Denied("function-not-public", "The Function is not declared for ordinary-user Pivot access.");
        }

        var policy = _accessPolicyService.GetPolicy(
            descriptor.ModuleUid, descriptor.FunctionKey);
        if (policy is { AccessMode: NeuCharFunctionProvitAccess.AccessModeDeny
            or NeuCharFunctionProvitAccess.AccessModeRestricted })
        {
            return Denied("function-policy-denied", "The persisted Function policy does not allow ordinary-user access.");
        }
        if ((descriptor.GlobalPivotRoleCodes?.Count ?? 0) > 0
            || (descriptor.GlobalPivotPermissionCodes?.Count ?? 0) > 0)
        {
            var userAuthorization = await _userAuthorizationService
                .EvaluateAsync(descriptor, cancellationToken)
                .ConfigureAwait(false);
            if (!userAuthorization.Allowed)
            {
                return Denied(userAuthorization.Code, userAuthorization.Reason);
            }
        }

        if (requiresObject)
        {
            if (!TryReadObjectId(node, suppliedParameters, out var objectId, out var objectError))
            {
                return Denied("function-object-context-required", objectError);
            }

            var provider = _objectProviders.FirstOrDefault(item =>
                item.Supports(descriptor.ModuleUid, descriptor.FunctionKey));
            if (provider == null)
            {
                return Denied(
                    "function-object-policy-provider-missing",
                    "No business-object authorization provider is registered for this Function.");
            }

            var objectDecision = await provider.AuthorizeAsync(
                new PivotObjectAuthorizationRequest(
                    currentTenantId,
                    ReadCurrentUserId(),
                    descriptor.ModuleUid,
                    descriptor.FunctionKey,
                    objectId),
                cancellationToken).ConfigureAwait(false);
            if (!objectDecision.Allowed)
            {
                return Denied(objectDecision.Code, objectDecision.Reason);
            }
        }

        return new(true, "allowed", "The Function passed the ordinary-user published-page preflight.",
            descriptor.ModuleUid, descriptor.FunctionKey);
    }

    private static bool TryReadObjectId(
        PivotPageNode node,
        JsonElement? suppliedParameters,
        out string objectId,
        out string error)
    {
        objectId = "";
        error = "An Object-scoped Function requires a validated objectId parameter.";
        if (!node.Bindings.TryGetValue("objectId", out var binding)
            || binding.Source != PivotPageValueSource.PageParameter
            || !string.Equals(binding.Value, "objectId", StringComparison.OrdinalIgnoreCase)
            || suppliedParameters is not JsonElement parameters
            || parameters.ValueKind != JsonValueKind.Object
            || !parameters.TryGetProperty("objectId", out var value)
            || value.ValueKind != JsonValueKind.String)
        {
            return false;
        }

        objectId = value.GetString()?.Trim() ?? "";
        if (objectId.Length == 0 || objectId.Length > 256)
        {
            error = "The objectId parameter is empty or exceeds the size limit.";
            return false;
        }

        return true;
    }

    private int ReadCurrentUserId()
    {
        var principal = _userAuthorizationService.CurrentPrincipal;
        var value = principal?.FindFirst(
                        System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
                    ?? principal?.FindFirst("sub")?.Value;
        return int.TryParse(value, out var userId) ? userId : 0;
    }

    private static PivotPageNode? FindFunctionNode(
        System.Collections.Generic.IReadOnlyList<PivotPageNode> nodes,
        string nodeId)
    {
        foreach (var node in nodes ?? Array.Empty<PivotPageNode>())
        {
            if (node.Type == PivotPageNodeType.Function
                && string.Equals(node.Id, nodeId, StringComparison.Ordinal))
                return node;
            var child = FindFunctionNode(node.Children, nodeId);
            if (child != null)
                return child;
        }
        return null;
    }

    private static NeuCharPivotPublishedFunctionPolicyResult Denied(string code, string reason) =>
        new(false, code, reason);
}
