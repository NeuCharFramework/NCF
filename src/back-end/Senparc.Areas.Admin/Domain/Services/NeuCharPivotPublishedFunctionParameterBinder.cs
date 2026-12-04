/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPublishedFunctionParameterBinder.cs
    File description: Safe published Pivot Function parameter binding

    Created by: Senparc - 20261202

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Senparc.Ncf.Shared.Abstractions.Pivot;
using System;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Senparc.Areas.Admin.Domain.Services;

public sealed record NeuCharPivotFunctionParameterBindingResult(
    bool Success,
    string Code,
    string ErrorMessage,
    string ParametersJson);

/// <summary>
/// Binds only page-declared Function values for ordinary-user execution.
/// </summary>
public static class NeuCharPivotPublishedFunctionParameterBinder
{
    public static NeuCharPivotFunctionParameterBindingResult Bind(
        PivotPageNode node,
        int tenantId,
        int currentUserId,
        JsonElement suppliedParameters)
    {
        if (node == null || node.Type != PivotPageNodeType.Function)
            return Denied("function-node-invalid", "A Function node is required.");
        if (tenantId < 0)
            return Denied("tenant-invalid", "The current tenant is invalid.");
        if (suppliedParameters.ValueKind != JsonValueKind.Object)
            return Denied("parameters-object-required", "Function parameters must be a JSON object.");
        if (node.Bindings.Keys.Any(key => string.IsNullOrWhiteSpace(key)))
            return Denied("binding-name-invalid", "A Function binding name is invalid.");

        var declared = node.Bindings.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (suppliedParameters.EnumerateObject()
            .Any(property => !declared.Contains(property.Name)))
        {
            return Denied("undeclared-parameter", "The request contains an undeclared Function parameter.");
        }

        var output = new JsonObject();
        foreach (var binding in node.Bindings)
        {
            JsonNode? value;
            switch (binding.Value.Source)
            {
                case PivotPageValueSource.Literal:
                    if (binding.Value.Value == null)
                        return Denied("literal-missing", "A literal binding has no value.");
                    value = JsonValue.Create(binding.Value.Value);
                    break;
                case PivotPageValueSource.CurrentTenantId:
                    value = JsonValue.Create(tenantId);
                    break;
                case PivotPageValueSource.CurrentUserId:
                    if (currentUserId <= 0)
                        return Denied("user-invalid", "The current authenticated user is invalid.");
                    value = JsonValue.Create(currentUserId);
                    break;
                case PivotPageValueSource.PageParameter:
                    if (string.IsNullOrWhiteSpace(binding.Value.Value)
                        || !suppliedParameters.TryGetProperty(
                            binding.Value.Value, out var parameter))
                    {
                        return Denied("page-parameter-missing",
                            $"The page parameter '{binding.Value.Value}' is required.");
                    }
                    value = JsonNode.Parse(parameter.GetRawText());
                    break;
                case PivotPageValueSource.CurrentOwnerId:
                    return Denied("owner-binding-forbidden",
                        "Ordinary-user published Functions cannot bind the authoring owner.");
                default:
                    return Denied("binding-source-unsupported", "The Function binding source is unsupported.");
            }

            output[binding.Key] = value;
        }

        var json = output.ToJsonString();
        return json.Length > 1_000_000
            ? Denied("parameters-too-large", "Bound Function parameters exceed the size limit.")
            : new(true, "bound", "", json);
    }

    private static NeuCharPivotFunctionParameterBindingResult Denied(
        string code,
        string message) =>
        new(false, code, message, "");
}
