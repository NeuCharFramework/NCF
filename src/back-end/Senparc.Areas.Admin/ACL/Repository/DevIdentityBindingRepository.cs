/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: DevIdentityBindingRepository.cs
    File description: Repository for dev identity bindings.

    Modified by: Senparc - 20261215
    Change description: v1.2.0-preview.7 Add explicit development identity binding management.

----------------------------------------------------------------*/

using Senparc.Areas.Admin.Domain.Models.DatabaseModel;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Repository;

namespace Senparc.Areas.Admin.ACL.Repository;

public interface IDevIdentityBindingRepository : IClientRepositoryBase<DevIdentityBinding>
{
}

public sealed class DevIdentityBindingRepository
    : ClientRepositoryBase<DevIdentityBinding>, IDevIdentityBindingRepository
{
    private DevIdentityBindingRepository() : base(null)
    {
    }

    public DevIdentityBindingRepository(INcfDbData ncfDbData) : base(ncfDbData)
    {
    }
}
