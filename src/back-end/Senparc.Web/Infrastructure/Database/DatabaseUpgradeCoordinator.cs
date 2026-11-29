/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: DatabaseUpgradeCoordinator.cs
    File description: Related implementation.

    Created by: Senparc - 20260803

    Modified by: Senparc - 20260804
    Change description: v0.35.0 Updated module behavior and related support.

    Modified by: Senparc - 20261103
    Change description: v0.39.5 Updated module behavior and related support.

    Modified by: Senparc - 20261119
    Change description: v0.39.9 Updated module behavior, localization metadata, and English source comments

    Modified by: Senparc - 20261127
    Change description: v0.39.10 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preivew.1 enhance workspace runtime capabilities in NeuChar

----------------------------------------------------------------*/

using Microsoft.EntityFrameworkCore;
using Senparc.CO2NET.Cache;
using Senparc.Ncf.Core.Config;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.Core.Utility;
using Senparc.Ncf.Database;
using Senparc.Ncf.XncfBase;
using System.Security.Cryptography;
using System.Text;

namespace Senparc.Web.Infrastructure.Database;

public sealed class DatabaseUpgradeCoordinator
{
    private const string XncfModuleManagerName = "Senparc.Xncf.XncfModuleManager";
    private const string SystemManagerName = "Senparc.Xncf.SystemManager";
    private const string WorkspaceName = "Senparc.Xncf.Workspace";
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly DatabaseRuntimeStateStore _stateStore;

    public DatabaseUpgradeCoordinator(
        IServiceScopeFactory scopeFactory,
        DatabaseRuntimeStateStore stateStore)
    {
        _scopeFactory = scopeFactory;
        _stateStore = stateStore;
    }

    /// <summary>
    /// Inspects installation state, core schema readiness, and pending migrations
    /// for critical and installed XNCF database modules.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel inspection.</param>
    /// <returns>The published runtime database state.</returns>
    public async Task<DatabaseRuntimeState> InspectAsync(CancellationToken cancellationToken = default)
    {
        var installFinished = SiteConfig.CheckInstallFinishedFileExisted();

        try
        {
            using var scope = _scopeFactory.CreateScope();
            HashSet<string> installedUids = null;

            if (!installFinished)
            {
                //Legacy comment translated to English.
                //Legacy comment translated to English.
                installedUids = await LoadInstalledModuleUidsAsync(scope.ServiceProvider, cancellationToken);
                if (installedUids.Count == 0)
                {
                    return SetState(DatabaseRuntimeState.Uninitialized("未发现已安装模块，系统需要初始化。"));
                }
            }

            //Legacy comment translated to English.
            var pendingModules = await InspectPendingMigrationsAsync(
                scope.ServiceProvider,
                SelectCriticalDatabaseModules(),
                cancellationToken);
            if (pendingModules.Count > 0)
            {
                return SetState(DatabaseRuntimeState.UpgradeRequired(
                    $"检测到 {pendingModules.Count} 个基础模块存在待执行的数据库迁移。",
                    pendingModules));
            }

            installedUids ??= await LoadInstalledModuleUidsAsync(scope.ServiceProvider, cancellationToken);
            pendingModules.AddRange(await InspectPendingMigrationsAsync(
                scope.ServiceProvider,
                SelectInstalledDatabaseModules(installedUids),
                cancellationToken));

            if (pendingModules.Count == 0)
            {
                //Legacy comment translated to English.
                //Legacy comment translated to English.
                await ValidateCoreSchemaAsync(scope.ServiceProvider, cancellationToken);
            }

            return pendingModules.Count > 0
                ? SetState(DatabaseRuntimeState.UpgradeRequired(
                    $"检测到 {pendingModules.Count} 个模块存在待执行的数据库迁移。",
                    pendingModules))
                : SetState(DatabaseRuntimeState.Ready());
        }
        catch (Exception ex) when (DatabaseInstallState.IsSchemaUpgradeRequired(ex))
        {
            return SetState(DatabaseRuntimeState.UpgradeRequired(
                "数据库存在，但架构落后于当前程序。",
                Array.Empty<DatabaseModuleMigration>(),
                ex));
        }
        catch (Exception ex) when (DatabaseInstallState.IsDatabaseUnavailableForInstallation(ex))
        {
            //Legacy comment translated to English.
            return installFinished
                ? SetState(DatabaseRuntimeState.Unavailable(
                    "已安装数据库当前不可用，请检查连接、权限和基础表完整性。",
                    ex))
                : SetState(DatabaseRuntimeState.Uninitialized("数据库尚未初始化。", ex));
        }
        catch (Exception ex)
        {
            return SetState(DatabaseRuntimeState.Unavailable("数据库状态检查失败。", ex));
        }
    }

    /// <summary>
    /// Executes the inspected pending migrations under a process/file/cache lock,
    /// updates module versions, and re-inspects until ready or a safety limit is reached.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel the upgrade.</param>
    /// <returns>The upgrade outcome, final state, and operation details.</returns>
    public async Task<DatabaseUpgradeResult> UpgradeAsync(CancellationToken cancellationToken = default)
    {
        var before = await InspectAsync(cancellationToken).ConfigureAwait(false);
        if (before.Status == DatabaseRuntimeStatus.Ready)
        {
            return DatabaseUpgradeResult.Success("数据库无需升级。", before, Array.Empty<string>());
        }

        if (before.Status != DatabaseRuntimeStatus.UpgradeRequired || before.Modules.Count == 0)
        {
            return DatabaseUpgradeResult.Failure(
                "没有取得可安全执行的待迁移模块列表；未修改数据库。",
                before,
                Array.Empty<string>());
        }

        var messages = new List<string>();
        try
        {
            await using var fileLock = await AcquireFileLockAsync(cancellationToken).ConfigureAwait(false);
            var cache = CacheStrategyFactory.GetObjectCacheStrategyInstance();
            using (await cache.BeginCacheLockAsync("NCF.DatabaseUpgrade", "Global").ConfigureAwait(false))
            {
                //Legacy comment translated to English.
                var current = await InspectAsync(cancellationToken).ConfigureAwait(false);
                for (var batch = 0; batch < 32; batch++)
                {
                    if (current.Status == DatabaseRuntimeStatus.Ready)
                    {
                        return DatabaseUpgradeResult.Success("数据库升级完成。", current, messages);
                    }

                    if (current.Status != DatabaseRuntimeStatus.UpgradeRequired || current.Modules.Count == 0)
                    {
                        return DatabaseUpgradeResult.Failure(
                            "没有取得可安全执行的待迁移模块列表；未继续修改数据库。",
                            current,
                            messages);
                    }

                    foreach (var module in OrderModules(current.Modules))
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        using var scope = _scopeFactory.CreateScope();
                        var register = XncfRegisterManager.RegisterList
                            .First(item => string.Equals(item.Uid, module.Uid, StringComparison.OrdinalIgnoreCase));
                        var databaseRegister = (IXncfDatabase)register;
                        var dbContext = ResolveDbContext(scope.ServiceProvider, databaseRegister);

                        messages.Add($"开始升级 {module.Name}: {string.Join(", ", module.PendingMigrations)}");
                        await dbContext.Database.MigrateAsync(cancellationToken).ConfigureAwait(false);

                        //Legacy comment translated to English.
                        await register.InstallOrUpdateAsync(
                                scope.ServiceProvider,
                                Senparc.Ncf.Core.Enums.InstallOrUpdate.Update)
                            .ConfigureAwait(false);
                        await UpdateStoredModuleVersionAsync(scope.ServiceProvider, register, cancellationToken)
                            .ConfigureAwait(false);
                        messages.Add($"完成升级 {module.Name} -> {module.Version}");
                    }

                    //Legacy comment translated to English.
                    current = await InspectAsync(cancellationToken).ConfigureAwait(false);
                }

                return DatabaseUpgradeResult.Failure(
                    "数据库升级批次超过安全上限，已停止继续执行。",
                    _stateStore.Current,
                    messages);
            }
        }
        catch (Exception ex)
        {
            var failedState = DatabaseRuntimeState.UpgradeRequired(
                "数据库升级执行失败；网站仍保持维护模式。",
                _stateStore.Current.Modules,
                ex);
            SetState(failedState);
            return DatabaseUpgradeResult.Failure("数据库升级失败。", failedState, messages);
        }
    }

    /// <summary>
    /// Publishes a state to the process-wide runtime state store and returns it.
    /// </summary>
    /// <param name="state">The state to publish.</param>
    /// <returns>The same published state.</returns>
    private DatabaseRuntimeState SetState(DatabaseRuntimeState state)
    {
        _stateStore.Set(state);
        return state;
    }

    /// <summary>
    /// Loads non-deleted installed module UIDs from the core database.
    /// </summary>
    /// <param name="serviceProvider">The scoped service provider.</param>
    /// <param name="cancellationToken">Token used to cancel the query.</param>
    /// <returns>Case-insensitive installed module UIDs.</returns>
    private static async Task<HashSet<string>> LoadInstalledModuleUidsAsync(
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var dataContext = serviceProvider.GetRequiredService<SenparcEntitiesBase>();
        var uids = await dataContext.Set<XncfModule>()
            .AsNoTracking()
            .Where(module => !module.Flag)
            .Select(module => module.Uid)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);
        return uids.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Performs a minimal core schema query to verify that required system tables are readable.
    /// </summary>
    /// <param name="serviceProvider">The scoped service provider.</param>
    /// <param name="cancellationToken">Token used to cancel the query.</param>
    private static async Task ValidateCoreSchemaAsync(
        IServiceProvider serviceProvider,
        CancellationToken cancellationToken)
    {
        var dataContext = serviceProvider.GetRequiredService<SenparcEntitiesBase>();
        _ = await dataContext.Set<SystemConfig>()
            .AsNoTracking()
            .FirstOrDefaultAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    /// <summary>
    /// Inspects each target database context and returns modules with pending migrations.
    /// </summary>
    /// <param name="serviceProvider">The scoped service provider.</param>
    /// <param name="targets">The registered database targets to inspect.</param>
    /// <param name="cancellationToken">Token used to cancel migration queries.</param>
    /// <returns>Pending migration descriptors.</returns>
    private static async Task<List<DatabaseModuleMigration>> InspectPendingMigrationsAsync(
        IServiceProvider serviceProvider,
        IEnumerable<DatabaseModuleTarget> targets,
        CancellationToken cancellationToken)
    {
        var pendingModules = new List<DatabaseModuleMigration>();
        foreach (var target in targets)
        {
            var dbContext = ResolveDbContext(serviceProvider, target.DatabaseRegister);
            var pendingMigrations = (await dbContext.Database
                    .GetPendingMigrationsAsync(cancellationToken)
                    .ConfigureAwait(false))
                .ToArray();
            if (pendingMigrations.Length == 0)
            {
                continue;
            }

            pendingModules.Add(new DatabaseModuleMigration(
                target.Register.Uid,
                target.Register.Name,
                target.Register.Version,
                dbContext.GetType(),
                pendingMigrations));
        }

        return pendingModules;
    }

    /// <summary>
    /// Selects the foundational database modules that must be checked before optional modules.
    /// </summary>
    /// <returns>Critical database targets in dependency order.</returns>
    private static IEnumerable<DatabaseModuleTarget> SelectCriticalDatabaseModules()
    {
        return XncfRegisterManager.RegisterList
            .Where(register => register is IXncfDatabase && IsCriticalModule(register.Name))
            .Select(register => new DatabaseModuleTarget(register, (IXncfDatabase)register))
            .OrderBy(target => GetModulePriority(target.Register.Name));
    }

    /// <summary>
    /// Selects non-critical database modules that are installed in the core database.
    /// </summary>
    /// <param name="installedUids">The installed module UID set.</param>
    /// <returns>Installed optional database targets in deterministic order.</returns>
    private static IEnumerable<DatabaseModuleTarget> SelectInstalledDatabaseModules(
        IReadOnlySet<string> installedUids)
    {
        return XncfRegisterManager.RegisterList
            .Where(register => register is IXncfDatabase)
            .Where(register => !IsCriticalModule(register.Name) && installedUids.Contains(register.Uid))
            .Select(register => new DatabaseModuleTarget(register, (IXncfDatabase)register))
            .OrderBy(target => GetModulePriority(target.Register.Name))
            .ThenBy(target => target.Register.Name, StringComparer.Ordinal);
    }

    /// <summary>
    /// Determines whether a module is part of the foundational upgrade chain.
    /// </summary>
    /// <param name="moduleName">The module name.</param>
    /// <returns><see langword="true"/> for module-manager, system-manager, or workspace.</returns>
    private static bool IsCriticalModule(string moduleName) =>
        string.Equals(moduleName, XncfModuleManagerName, StringComparison.Ordinal)
        || string.Equals(moduleName, SystemManagerName, StringComparison.Ordinal)
        || string.Equals(moduleName, WorkspaceName, StringComparison.Ordinal);

    /// <summary>
    /// Orders pending migrations by dependency priority and ordinal module name.
    /// </summary>
    /// <param name="modules">The pending migration descriptors.</param>
    /// <returns>The ordered migration sequence.</returns>
    private static IEnumerable<DatabaseModuleMigration> OrderModules(
        IEnumerable<DatabaseModuleMigration> modules)
    {
        return modules
            .OrderBy(module => GetModulePriority(module.Name))
            .ThenBy(module => module.Name, StringComparer.Ordinal);
    }

    /// <summary>
    /// Returns the upgrade priority for a module name.
    /// </summary>
    /// <param name="moduleName">The module name.</param>
    /// <returns>A lower value for earlier upgrade execution.</returns>
    private static int GetModulePriority(string moduleName) => moduleName switch
    {
        XncfModuleManagerName => 0,
        SystemManagerName => 1,
        _ => 10
    };

    /// <summary>
    /// Resolves the registered XNCF database context and rejects missing registrations.
    /// </summary>
    /// <param name="serviceProvider">The scoped service provider.</param>
    /// <param name="databaseRegister">The XNCF database registration.</param>
    /// <returns>The resolved Entity Framework database context.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the context cannot be resolved.</exception>
    private static DbContext ResolveDbContext(IServiceProvider serviceProvider, IXncfDatabase databaseRegister)
    {
        var dbContextType = databaseRegister.TryGetXncfDatabaseDbContextType;
        return serviceProvider.GetService(dbContextType) as DbContext
            ?? throw new InvalidOperationException($"无法创建数据库上下文：{dbContextType.FullName}");
    }

    /// <summary>
    /// Updates the persisted module version and display metadata after migration succeeds.
    /// </summary>
    /// <param name="serviceProvider">The scoped service provider.</param>
    /// <param name="register">The module registration containing current metadata.</param>
    /// <param name="cancellationToken">Token used to cancel persistence.</param>
    private static async Task UpdateStoredModuleVersionAsync(
        IServiceProvider serviceProvider,
        IXncfRegister register,
        CancellationToken cancellationToken)
    {
        var dataContext = serviceProvider.GetRequiredService<SenparcEntitiesBase>();
        var module = await dataContext.Set<XncfModule>()
            .FirstOrDefaultAsync(item => item.Uid == register.Uid, cancellationToken)
            .ConfigureAwait(false);
        if (module == null || string.Equals(module.Version, register.Version, StringComparison.Ordinal))
        {
            return;
        }

        module.UpdateVersion(register.Version, register.MenuName, register.Description);
        await dataContext.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Acquires an exclusive database-identity lock file, retrying for up to 30 seconds.
    /// </summary>
    /// <param name="cancellationToken">Token used to cancel lock acquisition.</param>
    /// <returns>The held exclusive lock stream.</returns>
    /// <exception cref="IOException">Thrown when the lock remains unavailable past the deadline.</exception>
    private async Task<FileStream> AcquireFileLockAsync(CancellationToken cancellationToken)
    {
        //Legacy comment translated to English.
        //Legacy comment translated to English.
        var databaseIdentity = $"{SiteConfig.SenparcCoreSetting?.DatabaseType}:{SiteConfig.SenparcCoreSetting?.DatabaseName}";
        var identityHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(databaseIdentity)))[..24];
        var lockDirectory = Path.Combine(Path.GetTempPath(), "ncf-database-upgrade-locks");
        Directory.CreateDirectory(lockDirectory);
        var path = Path.Combine(lockDirectory, $"{identityHash}.lock");
        var deadline = DateTime.UtcNow.AddSeconds(30);

        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                return new FileStream(path, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            }
            catch (IOException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(250), cancellationToken).ConfigureAwait(false);
            }
        }
    }

    private sealed record DatabaseModuleTarget(IXncfRegister Register, IXncfDatabase DatabaseRegister);
}

public sealed record DatabaseUpgradeResult(
    bool Succeeded,
    string Message,
    DatabaseRuntimeState State,
    IReadOnlyList<string> Details)
{
    /// <summary>
    /// Creates a successful database upgrade result.
    /// </summary>
    /// <param name="message">The user-facing result message.</param>
    /// <param name="state">The final runtime state.</param>
    /// <param name="details">The operation detail messages.</param>
    /// <returns>A successful result.</returns>
    public static DatabaseUpgradeResult Success(
        string message,
        DatabaseRuntimeState state,
        IReadOnlyList<string> details) => new(true, message, state, details);

    /// <summary>
    /// Creates a failed database upgrade result.
    /// </summary>
    /// <param name="message">The user-facing failure message.</param>
    /// <param name="state">The latest runtime state.</param>
    /// <param name="details">The operation detail messages collected before failure.</param>
    /// <returns>A failed result.</returns>
    public static DatabaseUpgradeResult Failure(
        string message,
        DatabaseRuntimeState state,
        IReadOnlyList<string> details) => new(false, message, state, details);
}
