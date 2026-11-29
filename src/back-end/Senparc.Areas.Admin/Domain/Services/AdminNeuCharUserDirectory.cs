/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: AdminNeuCharUserDirectory.cs
    File description: Senparc.Areas.Admin.Domain.Services related implementation

    Created by: Senparc - 20261128

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preivew.1 fix: align NeuChar dynamic API routes

----------------------------------------------------------------*/

using Senparc.Xncf.NeuChar.Domain.Services;
using System.Collections.Generic;
using System.Linq;

namespace Senparc.Areas.Admin.Domain.Services;

/// <summary>
/// Adapts Admin account records to the optional NeuChar user-directory contract.
/// </summary>
public sealed class AdminNeuCharUserDirectory : INeuCharUserDirectory
{
    private readonly AdminUserInfoService _users;

    public AdminNeuCharUserDirectory(AdminUserInfoService users)
    {
        _users = users;
    }

    public IReadOnlyList<NeuCharUserProfile> GetUsers(IReadOnlyCollection<int> userIds)
    {
        if (userIds == null || userIds.Count == 0)
        {
            return System.Array.Empty<NeuCharUserProfile>();
        }

        return _users.GetAdminUserInfo(userIds.ToList())
            .Select(user => new NeuCharUserProfile(user.Id, user.UserName, user.RealName))
            .ToList();
    }
}
