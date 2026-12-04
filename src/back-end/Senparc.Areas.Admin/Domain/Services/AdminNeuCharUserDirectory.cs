/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: AdminNeuCharUserDirectory.cs
    File description: Senparc.Areas.Admin.Domain.Services related implementation

    Created by: Senparc - 20261128

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Senparc.Xncf.NeuCharChat.Domain.Services;
using System.Collections.Generic;
using System.Linq;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Adapts Admin account records to the optional NeuChar user-directory contract.
/// </summary>
public sealed class AdminNeuCharUserDirectory : INeuCharChatUserDirectory
{
    private readonly AdminUserInfoService _users;

    public AdminNeuCharUserDirectory(AdminUserInfoService users)
    {
        _users = users;
    }

    public IReadOnlyList<NeuCharChatUserProfile> GetUsers(IReadOnlyCollection<int> userIds)
    {
        if (userIds == null || userIds.Count == 0)
        {
            return System.Array.Empty<NeuCharChatUserProfile>();
        }

        return _users.GetAdminUserInfo(userIds.ToList())
            .Select(user => new NeuCharChatUserProfile(user.Id, user.UserName, user.RealName))
            .ToList();
    }
}
