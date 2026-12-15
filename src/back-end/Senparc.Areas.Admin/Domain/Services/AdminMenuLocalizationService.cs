/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: AdminMenuLocalizationService.cs
    File description: Related implementation.

    Created by: Senparc - 20261111

    Modified by: Senparc - 20261111
    Change description: v0.12.28 Updated module behavior and related support.

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

    Modified by: Senparc - 20261127
    Change description: v0.12.30 Added StartChatToolTask for admin-driven chat-tool runs with async task monitoring

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Microsoft.Extensions.Localization;
using Senparc.Areas.Admin;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.XncfBase;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Resolves built-in menu labels without changing user-defined menu data.
/// </summary>
public sealed class AdminMenuLocalizationService
{
    private static readonly IReadOnlyDictionary<string, string> BuiltInResourceKeys =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["1"] = "Common.系统管理",
            ["1.1"] = "SystemMenu.AdministratorManagement",
            ["1.2"] = "SystemMenu.RoleManagement",
            ["1.3"] = "Menu.管理",
            ["1.4"] = "SystemMenu.SystemInfo",
            ["1.5"] = "SystemMenu.TenantInfo",
            ["2"] = "SystemMenu.ExtensionModules",
            ["2.1"] = "SystemMenu.ModuleManagement"
        };

    private readonly IStringLocalizer<AdminResource> _localizer;

    public AdminMenuLocalizationService(IStringLocalizer<AdminResource> localizer)
    {
        _localizer = localizer;
    }

    /// <summary>
    /// Resolves a menu label from an XNCF register or built-in localization key,
    /// preserving the DTO label when no known mapping exists.
    /// </summary>
    /// <param name="menu">The menu DTO to resolve.</param>
    /// <returns>The localized or existing menu label.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="menu"/> is <see langword="null"/>.</exception>
    public string Resolve(SysMenuDto menu)
    {
        ArgumentNullException.ThrowIfNull(menu);

        var register = FindRegister(menu.Url);
        if (register is not null)
        {
            return register.MenuName;
        }

        var stableId = NormalizeBuiltInId(menu.Id);
        if (stableId is not null &&
            BuiltInResourceKeys.TryGetValue(stableId, out var resourceKey))
        {
            return _localizer[resourceKey].Value;
        }

        return menu.MenuName;
    }

    /// <summary>
    /// Resolves a menu label and writes the result back into the supplied DTO.
    /// </summary>
    /// <param name="menu">The menu DTO to update.</param>
    /// <returns>The same DTO instance after label resolution.</returns>
    public SysMenuDto ResolveInPlace(SysMenuDto menu)
    {
        menu.MenuName = Resolve(menu);
        return menu;
    }

    /// <summary>
    /// Finds the registered XNCF module whose UID appears in a menu URL.
    /// </summary>
    /// <param name="url">The menu URL to inspect.</param>
    /// <returns>The matching register, or <see langword="null"/> when no UID is present.</returns>
    private static IXncfRegister? FindRegister(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        return XncfRegisterManager.RegisterList.FirstOrDefault(register =>
            url.Contains($"uid={register.Uid}", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// Normalizes a built-in menu identifier and returns it only when it is in
    /// the known localization-key map.
    /// </summary>
    /// <param name="id">The raw menu identifier.</param>
    /// <returns>The normalized known identifier, or <see langword="null"/>.</returns>
    private static string? NormalizeBuiltInId(string? id)
    {
        if (string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        var candidate = id.Trim();
        return BuiltInResourceKeys.ContainsKey(candidate) ? candidate : null;
    }
}
