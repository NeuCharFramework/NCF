/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: InstallerAdminBootstrapService.cs
    File description: Admin implementation of the shared installer bootstrap contract.

    Created by: Copilot - 20261216

----------------------------------------------------------------*/

using Senparc.Ncf.Shared.Abstractions.Installation;
using Senparc.Areas.Admin.Domain;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Domain.Services
{
    /// <summary>
    /// Exposes Admin account operations to the installer without requiring a reverse module dependency.
    /// </summary>
    public class InstallerAdminBootstrapService : IInstallerAdminBootstrapService
    {
        private readonly AdminUserInfoService _adminUserInfoService;

        public InstallerAdminBootstrapService(AdminUserInfoService adminUserInfoService)
        {
            _adminUserInfoService = adminUserInfoService;
        }

        /// <inheritdoc/>
        public async Task<bool> HasAdminAsync()
        {
            return await _adminUserInfoService.GetObjectAsync(z => true) != null;
        }

        /// <inheritdoc/>
        public async Task<InstallerAdminInitializationResult> CreateInitialAdminAsync(string userName)
        {
            var result = await _adminUserInfoService.InitAsync(userName);
            if (result.AdminUserInfo == null)
            {
                return null;
            }

            return new InstallerAdminInitializationResult(
                result.AdminUserInfo.Id,
                result.AdminUserInfo.UserName,
                result.Password);
        }
    }
}
