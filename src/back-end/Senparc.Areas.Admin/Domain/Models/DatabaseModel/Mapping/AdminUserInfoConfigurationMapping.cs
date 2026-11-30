/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: AdminUserInfoConfigurationMapping.cs
    File description: Senparc.Areas.Admin.Models related implementation

    Created by: Senparc - 20241028

    Modified by: Senparc - 20261127
    Change description: v0.12.30 Added StartChatToolTask for admin-driven chat-tool runs with async task monitoring

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

----------------------------------------------------------------*/

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Senparc.Areas.Admin.Domain.Models;
using Senparc.Ncf.Core.Models.DataBaseModel;
using Senparc.Ncf.XncfBase.Attributes;

namespace Senparc.Areas.Admin.Models
{
    [XncfAutoConfigurationMapping]
    public class AdminUserInfoConfigurationMapping : ConfigurationMappingWithIdBase<AdminUserInfo, int>
    {
        /// <inheritdoc/>
        public override void Configure(EntityTypeBuilder<AdminUserInfo> builder)
        {
            builder.Property(e => e.LastLoginIp)
                //.HasColumnName("LastLoginIP")
                .HasMaxLength(50)
                .IsUnicode(false);

            //builder.Property(e => e.LastLoginTime).HasColumnType("datetime");

            builder.Property(e => e.Password).HasMaxLength(250);

            builder.Property(e => e.PasswordSalt)
                .HasMaxLength(100)
                .IsUnicode(false);

            builder.Property(e => e.Phone)
                .HasMaxLength(20)
                .IsUnicode(false);

            builder.Property(e => e.RealName).HasMaxLength(50);

            builder.Property(e => e.ThisLoginIp)
                //.HasColumnName("ThisLoginIP")
                .HasMaxLength(20)
                .IsUnicode(false);

            //builder.Property(e => e.ThisLoginTime).HasColumnType("datetime");

            builder.Property(e => e.UserName).HasMaxLength(50);
        }
    }
}
