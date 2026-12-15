/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: AdminSenparcEntities.cs
    File description: Related implementation.

    Created by: Senparc - 20241028

    Modified by: Senparc - 20260705
    Change description: v0.0.3 Updated module behavior and related support.

    Modified by: Senparc - 20260705
    Change description: v0.0.4 Updated module behavior and related support.

    Modified by: Senparc - 20260809
    Change description: Updated module behavior and related support.

    Modified by: Senparc - 20260813
    Change description: v0.5.0 Updated module behavior and related support.

    Modified by: Senparc - 20260822
    Change description: v0.6.0 Updated module behavior and related support.

    Modified by: Senparc - 20260829
    Change description: v0.7.0 Updated module behavior and related support.

    Modified by: Senparc - 20260915
    Change description: v0.8.0 Updated module behavior and related support.

    Modified by: Senparc - 20260916
    Change description: v0.9.0 Updated module behavior and related support.

    Modified by: Senparc - 20261005
    Change description: v0.10.1 0.10.1 Enhanced Senparc.Areas.Admin functionality and compatibility

    Modified by: Senparc - 20261102
    Change description: Updated module behavior and related support.

    Modified by: Senparc - 20261103
    Change description: v0.12.15 implement AdminChat memory storage and management system

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261215
    Change description: v1.2.0-preview.7 Add explicit development identity binding management.

----------------------------------------------------------------*/

using Microsoft.EntityFrameworkCore;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.XncfBase.Database;
using System;
using Senparc.Areas.Admin.Domain.Models.DatabaseModel;

namespace Senparc.Areas.Admin.Domain.Models
{
    /// <summary>
    /// The current Entities exist only to help SenparcEntities generate migration information and have no special operational purpose.
    /// </summary>
    public class AdminSenparcEntities : XncfDatabaseDbContext
    {
        public AdminSenparcEntities(DbContextOptions dbContextOptions) : base(dbContextOptions)
        {
        }

        #region Legacy section

        /// <summary>
        /// Gets or sets the system configs.
        /// </summary>
        public DbSet<AdminUserInfo> SystemConfigs { get; set; }

        /// <summary>
        /// Gets or sets the admin auth configs.
        /// </summary>
        public DbSet<AdminAuthConfig> AdminAuthConfigs { get; set; }

        /// <summary>
        /// Gets or sets the neu char pivot configurations.
        /// </summary>
        /// <summary>

        /// </summary>
        public DbSet<NeuCharPivotConfiguration> NeuCharPivotConfigurations { get; set; }

        /// <summary>
        /// Gets or sets the neu char pivot functions.
        /// </summary>
        public DbSet<NeuCharPivotFunction> NeuCharPivotFunctions { get; set; }

        /// <summary>
        /// Gets or sets the neu char pivot loop tasks.
        /// </summary>
        public DbSet<NeuCharPivotLoopTask> NeuCharPivotLoopTasks { get; set; }

        /// <summary>
        /// Gets or sets the neu char execution logs.
        /// </summary>
        public DbSet<NeuCharExecutionLog> NeuCharExecutionLogs { get; set; }

        /// <summary>
        /// Gets or sets the neu char pivot boards.
        /// </summary>
        public DbSet<NeuCharPivotBoard> NeuCharPivotBoards { get; set; }

        /// <summary>
        /// Gets the persisted safe Pivot page identities.
        /// </summary>
        public DbSet<NeuCharPivotPage> NeuCharPivotPages { get; set; }

        /// <summary>
        /// Gets the immutable safe Pivot page revisions.
        /// </summary>
        public DbSet<NeuCharPivotPageRevision> NeuCharPivotPageRevisions { get; set; }

        /// <summary>
        /// Gets or sets the neu bell web hooks.
        /// </summary>
        public DbSet<NeuBellWebHook> NeuBellWebHooks { get; set; }

        /// <summary>
        /// Gets or sets the neu bell web hook logs.
        /// </summary>
        public DbSet<NeuBellWebHookLog> NeuBellWebHookLogs { get; set; }

        /// <summary>
        /// Gets or sets the weixin claw admin bindings.
        /// </summary>
        public DbSet<WeixinClawAdminBinding> WeixinClawAdminBindings { get; set; }

        /// <summary>
        /// Gets or sets the neu char function provit accesses.
        /// </summary>
        public DbSet<NeuCharFunctionProvitAccess> NeuCharFunctionProvitAccesses { get; set; }

        /// <summary>Gets the existing AdminChat persistence entities retained by this database context.</summary>
        public DbSet<AdminChatSession> AdminChatSessions { get; set; }
        public DbSet<AdminChatMessage> AdminChatMessages { get; set; }
        public DbSet<AdminChatSessionModule> AdminChatSessionModules { get; set; }
        public DbSet<AdminChatSessionWorkflow> AdminChatSessionWorkflows { get; set; }
        public DbSet<AdminChatTrajectory> AdminChatTrajectories { get; set; }
        public DbSet<AdminChatTrajectoryEvent> AdminChatTrajectoryEvents { get; set; }
        public DbSet<AdminChatMemoryState> AdminChatMemoryStates { get; set; }

        /// <summary>
        /// Gets the explicit dev identity bindings.
        /// </summary>
        public DbSet<DevIdentityBinding> DevIdentityBindings { get; set; }

        //DOT REMOVE OR MODIFY THIS LINE - Entities Point

        #endregion

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            modelBuilder.Entity<NeuCharPivotConfiguration>()
                .HasIndex(z => z.ModuleUid)
                .IsUnique();
            modelBuilder.Entity<NeuCharPivotFunction>()
                .HasIndex(z => new { z.PivotId, z.FunctionKey })
                .IsUnique();
            modelBuilder.Entity<NeuCharPivotFunction>()
                .HasIndex(z => z.ModuleUid);
            modelBuilder.Entity<NeuCharPivotLoopTask>()
                .HasIndex(z => z.FunctionId)
                .IsUnique();
            modelBuilder.Entity<NeuCharPivotLoopTask>()
                .HasIndex(z => new { z.Enabled, z.NextRunAt });
            modelBuilder.Entity<NeuCharPivotLoopTask>()
                .HasIndex(z => z.WorkflowId);
            modelBuilder.Entity<NeuCharExecutionLog>()
                .HasIndex(z => z.CorrelationId);
            modelBuilder.Entity<NeuCharExecutionLog>()
                .HasIndex(z => new { z.SourceType, z.SourceId });
            modelBuilder.Entity<NeuCharPivotBoard>()
                .HasIndex(z => z.PageKey);
            modelBuilder.Entity<NeuCharPivotPage>()
                .HasIndex(z => new { z.PageKey, z.OwnerType, z.OwnerId, z.AdminUserId })
                .IsUnique();
            modelBuilder.Entity<NeuCharPivotPage>()
                .Property(z => z.OwnerType)
                .HasDefaultValue(NeuCharPivotPageOwnerType.Admin);
            modelBuilder.Entity<NeuCharPivotPage>()
                .Property(z => z.OwnerId)
                .IsRequired(false);
            modelBuilder.Entity<NeuCharPivotPageRevision>()
                .HasIndex(z => new { z.PageId, z.Revision })
                .IsUnique();
            modelBuilder.Entity<NeuCharPivotPageRevision>()
                .Property(z => z.OwnerType)
                .HasDefaultValue(NeuCharPivotPageOwnerType.Admin);
            modelBuilder.Entity<NeuCharPivotPageRevision>()
                .Property(z => z.OwnerId)
                .IsRequired(false);
            modelBuilder.Entity<NeuBellWebHook>()
                .HasIndex(z => z.ProviderFilter);
            modelBuilder.Entity<NeuBellWebHook>()
                .Property(z => z.HttpMethod)
                .HasDefaultValue(NeuBellWebHook.MethodPost);
            modelBuilder.Entity<NeuBellWebHookLog>()
                .HasIndex(z => z.AddTime);
            modelBuilder.Entity<WeixinClawAdminBinding>()
                .HasIndex(z => new { z.AccountId, z.FromUserId, z.GroupId })
                .IsUnique();
            modelBuilder.Entity<WeixinClawAdminBinding>()
                .HasIndex(z => new { z.Enabled, z.EnableNeuBell });
            modelBuilder.Entity<NeuCharFunctionProvitAccess>()
                .HasIndex(z => new { z.ModuleUid, z.FunctionKey })
                .IsUnique();
            modelBuilder.Entity<DevIdentityBinding>()
                .HasIndex(z => new { z.Issuer, z.Subject, z.TenantKey })
                .IsUnique();
            modelBuilder.Entity<DevIdentityBinding>()
                .HasIndex(z => new { z.AdminUserId, z.Issuer, z.TenantKey })
                .IsUnique();

            // Preserve historical AdminChat indexes so new migrations remain scoped
            // to the requested feature instead of rewriting existing query contracts.
            modelBuilder.Entity<AdminChatSessionWorkflow>()
                .HasIndex(z => new { z.SessionId, z.WorkflowId })
                .IsUnique();
            modelBuilder.Entity<AdminChatTrajectory>()
                .HasIndex(z => new { z.SessionId, z.UserId, z.AddTime });
            modelBuilder.Entity<AdminChatTrajectoryEvent>()
                .HasIndex(z => new { z.TrajectoryId, z.Sequence })
                .IsUnique();

            var providerName = Database.ProviderName ?? string.Empty;
            var largeTextType = providerName.Contains("Oracle", StringComparison.OrdinalIgnoreCase)
                ? "NCLOB"
                : providerName.Contains("Dm", StringComparison.OrdinalIgnoreCase)
                    ? "NVARCHAR2(32767)"
                    : providerName.Contains("MySql", StringComparison.OrdinalIgnoreCase)
                        ? "longtext"
                        : providerName.Contains("SqlServer", StringComparison.OrdinalIgnoreCase)
                            ? "nvarchar(max)"
                            : "TEXT";

            SetLargeText<NeuCharPivotConfiguration>(modelBuilder, largeTextType,
                nameof(NeuCharPivotConfiguration.UserRequirement),
                nameof(NeuCharPivotConfiguration.LayoutSchemaJson),
                nameof(NeuCharPivotConfiguration.LastError));
            SetLargeText<NeuCharPivotFunction>(modelBuilder, largeTextType,
                nameof(NeuCharPivotFunction.Description),
                nameof(NeuCharPivotFunction.UiSchemaJson),
                nameof(NeuCharPivotFunction.DefaultParametersJson));
            SetLargeText<NeuCharPivotLoopTask>(modelBuilder, largeTextType,
                nameof(NeuCharPivotLoopTask.ParametersJson),
                nameof(NeuCharPivotLoopTask.LastError));
            SetLargeText<NeuCharExecutionLog>(modelBuilder, largeTextType,
                nameof(NeuCharExecutionLog.ResultSummary),
                nameof(NeuCharExecutionLog.Error));
            SetLargeText<NeuCharPivotBoard>(modelBuilder, largeTextType,
                nameof(NeuCharPivotBoard.Description),
                nameof(NeuCharPivotBoard.BlocksJson));
            SetLargeText<NeuCharPivotPage>(modelBuilder, largeTextType,
                nameof(NeuCharPivotPage.Description));
            SetLargeText<NeuCharPivotPageRevision>(modelBuilder, largeTextType,
                nameof(NeuCharPivotPageRevision.DefinitionJson));
            SetLargeText<NeuBellWebHook>(modelBuilder, largeTextType,
                nameof(NeuBellWebHook.BodyTemplate));
            SetLargeText<NeuBellWebHookLog>(modelBuilder, largeTextType,
                nameof(NeuBellWebHookLog.Payload));
        }

        private static void SetLargeText<TEntity>(
            ModelBuilder modelBuilder,
            string columnType,
            params string[] propertyNames)
            where TEntity : class
        {
            var entity = modelBuilder.Entity<TEntity>();
            foreach (var propertyName in propertyNames)
            {
                entity.Property<string>(propertyName).HasColumnType(columnType);
            }
        }
    }
}
