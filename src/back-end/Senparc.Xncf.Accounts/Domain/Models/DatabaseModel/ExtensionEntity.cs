/*----------------------------------------------------------------
    Copyright (C) 2026 Senparc

    File name: ExtensionEntity.cs
    File description: ExtensionEntity related implementation

    Created by: Senparc - 20241028

    Modified by: Senparc - 20261119
    Change description: v0.3.14 Updated module behavior, localization metadata, and English source comments

    Modified by: Senparc - 20261127
    Change description: v0.3.14.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using Senparc.CO2NET.Extensions;
using Senparc.Ncf.Core.Models;
using Senparc.Ncf.Core.Utility;
using System;
using System.Collections.Generic;
using System.Text;

namespace Senparc.Xncf.Accounts.Domain.Models
{

    /// <summary>
    /// Cached account activity and identity fields shared by the full-account projection.
    /// </summary>
    [Serializable]
    public partial class FullAccountBase : BaseFullEntity<Account>
    {
        public override string Key => UserName;

        [AutoSetCache]
        public int Id { get; set; }

        [AutoSetCache]
        public string UserName { get; set; }
        public DateTime LastActiveTime { get; set; }
        public DateTime LastOpenPageTime { get; set; }
        public string LastOpenPageUrl { get; set; }
        public string LastActiveUserAgent { get; set; }
        ///// <summary>
        /// Gets or sets whether the cached account should be forcibly signed out.
        ///// </summary>
        //public IDevice LastActiveDevice
        //{
        //    get
        //    {
        //        if (!LastActiveUserAgent.IsNullOrEmpty())
        //        {
        //            var wurflManager = WurflUtility.WurflManager;
        //            var device = wurflManager.GetDeviceForRequest(LastActiveUserAgent);
        //            return device;
        //        }
        //        return null;
        //    }
        //}

        public bool IsLogined => Id > 0 && !UserName.IsNullOrEmpty() && (DateTime.Now - LastActiveTime).TotalMinutes < 2;

        /// <summary>
        /// Gets or sets the number of unread messages.
        /// </summary>
        public bool ForceLogout { get; set; }

        /// <summary>
        /// Gets or sets whether the current verification-code check passed.
        /// </summary>
        public int UnReadMessageCount { get; set; }

        /// <summary>
        /// Gets the image path representing the current online/offline state.
        /// </summary>
        public bool CheckCodePassed { get; set; }

        /// <summary>
        ///Legacy comment translated to English.
        /// </summary>
        public string OnlineImg => $"/Content/Images/{(IsLogined ? "online" : "offline")}.png";

        public FullAccountBase()
        {
            LastActiveTime = DateTime.MinValue;
            LastOpenPageTime = DateTime.MinValue;
        }
    }

    [Serializable]
    public class FullAccount : FullAccountBase
    {
        [AutoSetCache]
        public string Password { get; set; }

        [AutoSetCache]
        public string PasswordSalt { get; set; }

        [AutoSetCache]
        public string NickName { get; set; }

        [AutoSetCache]
        public string RealName { get; set; }

        [AutoSetCache]
        public string Email { get; set; }

        [AutoSetCache]
        public bool? EmailChecked { get; set; }

        [AutoSetCache]
        public string Phone { get; set; }

        [AutoSetCache]
        public bool? PhoneChecked { get; set; }

        [AutoSetCache]
        public string WeixinOpenId { get; set; }

        [AutoSetCache]
        public string PicUrl { get; set; }

        [AutoSetCache]
        public string HeadImgUrl { get; set; }

        [AutoSetCache]
        public decimal Package { get; set; }

        [AutoSetCache]
        public decimal Balance { get; set; }

        [AutoSetCache]
        public decimal LockMoney { get; set; }

        [AutoSetCache]
        public byte Sex { get; set; }

        [AutoSetCache]
        public string QQ { get; set; }

        [AutoSetCache]
        public string Country { get; set; }

        [AutoSetCache]
        public string Province { get; set; }

        [AutoSetCache]
        public string City { get; set; }

        [AutoSetCache]
        public string District { get; set; }

        [AutoSetCache]
        public string Address { get; set; }

        [AutoSetCache]
        public string Note { get; set; }

        [AutoSetCache]
        public System.DateTime ThisLoginTime { get; set; }

        [AutoSetCache]
        public string ThisLoginIp { get; set; }

        [AutoSetCache]
        public System.DateTime LastLoginTime { get; set; }

        [AutoSetCache]
        public string LastLoginIP { get; set; }

        [AutoSetCache]
        public System.DateTime AddTime { get; set; }

        [AutoSetCache]
        public decimal Points { get; set; }

        [AutoSetCache]
        public DateTime? LastWeixinSignInTime { get; set; }

        [AutoSetCache]
        public int WeixinSignTimes { get; set; }

        [AutoSetCache]
        public string WeixinUnionId { get; set; }

        /// <summary>
        /// Gets the preferred display name, falling back to the user name.
        /// </summary>
        public string DisplayName => NickName ?? UserName;

        /// <inheritdoc />
        public override void CreateEntity(Account entity)
        {
            base.CreateEntity(entity);
        }

    }

}
