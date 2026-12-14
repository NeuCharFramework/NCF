/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: NeuCharPivotPublishedFunctionOutputSanitizer.cs
    File description: Bounded and redacted published Pivot Function output

    Created by: Senparc - 20261202

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Senparc.Areas.Admin.Domain.Services;

public sealed record NeuCharPivotPublishedFunctionOutputResult(
    bool Success,
    string Code,
    string ErrorMessage,
    string Json);

/// <summary>
/// Serializes Function output into bounded JSON and removes secret-looking fields.
/// </summary>
public static class NeuCharPivotPublishedFunctionOutputSanitizer
{
    private const int MaxOutputBytes = 256 * 1024;
    private static readonly Regex SecretText = new(
        @"(?i)\bbearer\s+[a-z0-9._~+/=-]{12,}",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    private static readonly HashSet<string> SecretNames = new(
        StringComparer.OrdinalIgnoreCase)
    {
        "apiKey", "accessToken", "token", "secret", "password",
        "connectionString", "authorization", "cookie", "credential"
    };

    public static NeuCharPivotPublishedFunctionOutputResult Sanitize(object? data)
    {
        JsonNode? node;
        try
        {
            node = JsonSerializer.SerializeToNode(data);
        }
        catch (Exception)
        {
            return new(false, "output-not-json", "Function output is not JSON serializable.", "");
        }

        Redact(node);
        var json = node?.ToJsonString() ?? "null";
        if (System.Text.Encoding.UTF8.GetByteCount(json) > MaxOutputBytes)
        {
            return new(false, "output-too-large", "Function output exceeds the size limit.", "");
        }

        return new(true, "sanitized", "", json);
    }

    private static void Redact(JsonNode? node)
    {
        switch (node)
        {
            case JsonObject objectNode:
                foreach (var property in objectNode.ToList())
                {
                    if (SecretNames.Contains(property.Key))
                    {
                        objectNode[property.Key] = "[REDACTED]";
                    }
                    else
                    {
                        Redact(property.Value);
                    }
                }
                break;
            case JsonArray arrayNode:
                foreach (var item in arrayNode)
                    Redact(item);
                break;
            case JsonValue valueNode when valueNode.TryGetValue<string>(out var text)
                && SecretText.IsMatch(text):
                valueNode.ReplaceWith(SecretText.Replace(text, "Bearer [REDACTED]"));
                break;
        }
    }
}
