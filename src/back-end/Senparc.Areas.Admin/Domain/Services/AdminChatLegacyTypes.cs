/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: AdminChatLegacyTypes.cs
    File description: Senparc.Areas.Admin.Domain.Services related implementation

    Created by: Senparc - 20261128

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

----------------------------------------------------------------*/

using System;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Legacy value types retained so historical Admin migration snapshots remain
/// source-compatible after NeuChar became the runtime owner.
/// </summary>
public enum AdminChatMode
{
    Simple = 0,
    Plan = 1,
    Harness = Plan,
    Execute = 2
}

public enum AdminChatMemoryMode
{
    Off = 0,
    ReadOnly = 1,
    Learn = 2
}

public sealed class AdminChatHarnessOptions
{
    public int MaxIterations { get; set; } = 32;
    public int MaxOutputTokens { get; set; } = 4000;
    public bool DisableTodoProvider { get; set; }
    public bool DisableCompaction { get; set; }
    public bool EnableFileMemory { get; set; }
    public bool EnableAgentSkillsProvider { get; set; }
    public bool EnableWebSearch { get; set; }

    public static AdminChatHarnessOptions Normalize(
        AdminChatHarnessOptions options,
        int fallbackIterations = 32,
        int fallbackOutputTokens = 4000)
    {
        options ??= new AdminChatHarnessOptions();
        return new AdminChatHarnessOptions
        {
            MaxIterations = Math.Clamp(
                options.MaxIterations > 0 ? options.MaxIterations : fallbackIterations,
                1,
                64),
            MaxOutputTokens = Math.Clamp(
                options.MaxOutputTokens > 0 ? options.MaxOutputTokens : fallbackOutputTokens,
                256,
                8000),
            DisableTodoProvider = options.DisableTodoProvider,
            DisableCompaction = options.DisableCompaction,
            EnableFileMemory = options.EnableFileMemory,
            EnableAgentSkillsProvider = options.EnableAgentSkillsProvider,
            EnableWebSearch = options.EnableWebSearch
        };
    }
}
