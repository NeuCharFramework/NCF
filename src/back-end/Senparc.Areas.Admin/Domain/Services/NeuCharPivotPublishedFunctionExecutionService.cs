/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPublishedFunctionExecutionService.cs
    File description: Bounded ordinary-user published Pivot Function execution

    Created by: Senparc - 20261202

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Senparc.Ncf.Shared.Abstractions.Pivot;
using Senparc.Ncf.Core.MultiTenant;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Services;

public sealed record NeuCharPivotPublishedFunctionExecutionResult(
    bool Success,
    string Code,
    string ErrorMessage,
    string Json,
    string CorrelationId);

/// <summary>
/// Executes only Functions that pass published-page policy, parameter binding, timeout,
/// and output sanitization gates.
/// </summary>
public sealed class NeuCharPivotPublishedFunctionExecutionService
{
    private static readonly TimeSpan ExecutionTimeout = TimeSpan.FromSeconds(5);
    private readonly NeuCharPivotPageService _pageService;
    private readonly NeuCharPivotPublishedFunctionPolicyService _policyService;
    private readonly NeuCharFunctionService _functionService;
    private readonly RequestTenantInfo _tenantInfo;
    private readonly ILogger<NeuCharPivotPublishedFunctionExecutionService> _logger;

    public NeuCharPivotPublishedFunctionExecutionService(
        NeuCharPivotPageService pageService,
        NeuCharPivotPublishedFunctionPolicyService policyService,
        NeuCharFunctionService functionService,
        RequestTenantInfo tenantInfo,
        ILogger<NeuCharPivotPublishedFunctionExecutionService> logger)
    {
        _pageService = pageService;
        _policyService = policyService;
        _functionService = functionService;
        _tenantInfo = tenantInfo;
        _logger = logger;
    }

    public async Task<NeuCharPivotPublishedFunctionExecutionResult> ExecuteAsync(
        string pageKey,
        string nodeId,
        int currentUserId,
        JsonElement suppliedParameters,
        CancellationToken cancellationToken = default)
    {
        var correlationId = Guid.NewGuid().ToString("N");
        var tenantId = _tenantInfo?.Id ?? 0;
        if (currentUserId <= 0)
            return Denied("user-invalid", "The authenticated user is invalid.",
                correlationId, tenantId, currentUserId, pageKey, nodeId);

        var page = await _pageService.GetPublishedAsync(pageKey, cancellationToken)
            .ConfigureAwait(false);
        if (page.Page == null || page.Revision == null)
            return Denied("page-not-found", "The published page does not exist.",
                correlationId, tenantId, currentUserId, pageKey, nodeId);

        var parsed = PivotPageDefinitionJsonCodec.Parse(
            page.Revision.DefinitionJson, tenantId, page.Page.AdminUserId);
        if (!parsed.IsValid)
            return Denied("page-invalid", "The published page is invalid.",
                correlationId, tenantId, currentUserId, pageKey, nodeId);

        var node = FindFunctionNode(parsed.Definition!.Nodes, nodeId);
        if (node == null)
            return Denied("function-node-missing", "The Function node does not exist.",
                correlationId, tenantId, currentUserId, pageKey, nodeId);

        var policy = await _policyService.EvaluateAsync(
            parsed.Definition,
            nodeId,
            tenantId,
            cancellationToken,
            suppliedParameters).ConfigureAwait(false);
        if (!policy.Allowed)
            return Denied(policy.Code, policy.Reason,
                correlationId, tenantId, currentUserId, pageKey, nodeId);

        var bound = NeuCharPivotPublishedFunctionParameterBinder.Bind(
            node, tenantId, currentUserId, suppliedParameters);
        if (!bound.Success)
            return Denied(bound.Code, bound.ErrorMessage,
                correlationId, tenantId, currentUserId, pageKey, nodeId);

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(ExecutionTimeout);
        NeuCharFunctionExecutionResult execution;
        try
        {
            execution = await _functionService.ExecuteAsync(
                policy.ModuleUid, policy.FunctionKey, bound.ParametersJson, timeout.Token)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Denied("function-timeout", "The Function execution timed out.",
                correlationId, tenantId, currentUserId, pageKey, nodeId);
        }
        catch (Exception)
        {
            return Denied("function-execution-failed", "The Function execution failed.",
                correlationId, tenantId, currentUserId, pageKey, nodeId);
        }

        if (!execution.Success)
            return Denied("function-execution-failed", "The Function execution failed.",
                correlationId, tenantId, currentUserId, pageKey, nodeId);

        var sanitized = NeuCharPivotPublishedFunctionOutputSanitizer.Sanitize(execution.Data);
        return sanitized.Success
            ? Succeeded(sanitized.Json, correlationId, tenantId, currentUserId, pageKey, nodeId)
            : Denied(sanitized.Code, sanitized.ErrorMessage,
                correlationId, tenantId, currentUserId, pageKey, nodeId);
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

    private NeuCharPivotPublishedFunctionExecutionResult Denied(
        string code,
        string message,
        string correlationId,
        int tenantId,
        int userId,
        string pageKey,
        string nodeId)
    {
        _logger.LogWarning(
            "Published Pivot Function execution denied. CorrelationId={CorrelationId} Code={Code} TenantId={TenantId} UserId={UserId} PageKey={PageKey} NodeId={NodeId}",
            correlationId, code, tenantId, userId, pageKey, nodeId);
        return new(false, code, message, "", correlationId);
    }

    private NeuCharPivotPublishedFunctionExecutionResult Succeeded(
        string json,
        string correlationId,
        int tenantId,
        int userId,
        string pageKey,
        string nodeId)
    {
        _logger.LogInformation(
            "Published Pivot Function execution succeeded. CorrelationId={CorrelationId} TenantId={TenantId} UserId={UserId} PageKey={PageKey} NodeId={NodeId}",
            correlationId, tenantId, userId, pageKey, nodeId);
        return new(true, "executed", "", json, correlationId);
    }
}
