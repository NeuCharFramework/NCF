/*----------------------------------------------------------------
    Copyright (C) 2026 Senparc

    File name: AdminChatSessionModule.cs
    File description: AdminChatSessionModule related implementation

    Created by: Senparc - 20260325

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

----------------------------------------------------------------*/

using Senparc.Ncf.Core.Models;
using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Senparc.Areas.Admin.Domain.Models.DatabaseModel
{
    /// <summary>
    /// Represents the Admin Chat Session Module.
    /// </summary>
    [Table(Register.DATABASE_PREFIX + nameof(AdminChatSessionModule))]
    [Serializable]
    public class AdminChatSessionModule : EntityBase<int>
    {
        /// <summary>
        /// Gets or sets the session id.
        /// </summary>
        [Required]
        public int SessionId { get; private set; }

        /// <summary>
        /// Gets or sets the xncf module uid.
        /// </summary>
        [Required, MaxLength(200)]
        public string XncfModuleUid { get; private set; }

        /// <summary>
        /// Gets or sets the module name.
        /// </summary>
        [Required, MaxLength(200)]
        public string ModuleName { get; private set; }

        /// <summary>
        /// Gets or sets the module version.
        /// </summary>
        [MaxLength(50)]
        public string ModuleVersion { get; private set; }

        /// <summary>
        /// Gets or sets the added time.
        /// </summary>
        [Required]
        public DateTime AddedTime { get; private set; }

        /// <summary>
        /// Gets or sets the session.
        /// </summary>
        [ForeignKey(nameof(SessionId))]
        public virtual AdminChatSession Session { get; private set; }

        /// <summary>
        /// Initializes an empty session-module association for persistence.
        /// </summary>
        private AdminChatSessionModule() { }

        /// <summary>
        /// Initializes the module association for a chat session.
        /// </summary>
        public AdminChatSessionModule(int sessionId, string xncfModuleUid, string moduleName, string moduleVersion)
        {
            SessionId = sessionId;
            XncfModuleUid = xncfModuleUid ?? throw new ArgumentNullException(nameof(xncfModuleUid));
            ModuleName = moduleName ?? "未知模块";
            ModuleVersion = moduleVersion;
            AddedTime = DateTime.Now;
        }
    }
}
