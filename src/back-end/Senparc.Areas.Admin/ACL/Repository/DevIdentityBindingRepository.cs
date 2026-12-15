/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: DevIdentityBindingRepository.cs
    File description: Repository for dev identity bindings.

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
