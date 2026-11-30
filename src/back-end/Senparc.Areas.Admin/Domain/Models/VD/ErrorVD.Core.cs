/*----------------------------------------------------------------
    Copyright (C) 2026 Senparc

    File name: ErrorVD.Core.cs
    File description: ErrorVD.Core related implementation

    Created by: Senparc - 20241028

    Modified by: Senparc - 20261119
    Change description: v0.12.29 Localized administration, chat, and workflow surfaces

    Modified by: Senparc - 20261127
    Change description: v0.12.30 Added StartChatToolTask for admin-driven chat-tool runs with async task monitoring

    Modified by: Senparc - 20261129
    Change description: v1.0.0-preview.1 fix: align NeuChar dynamic API routes

----------------------------------------------------------------*/


using System;

namespace Senparc.Areas.Admin.Domain.Models.VD
{
    /// <summary>
    /// Defines the common view-data contract for administration error pages.
    /// </summary>
    public interface IError_BaseVD : IBaseVD
    {
        ///// <summary>
        ///Legacy comment translated to English.
        ///// </summary>
        //HandleErrorInfo HandleErrorInfo { get; set; }

        /// <summary>
        /// Gets or sets the URL associated with the failed request.
        /// </summary>
        string Url { get; set; }
    }


    /// <summary>
    /// Provides the base view data shared by administration error responses.
    /// </summary>
    public class Error_BaseVD : BaseVD, IError_BaseVD
    {
        /// <summary>
        /// Gets or sets the URL associated with the failed request.
        /// </summary>
        //public HandleErrorInfo HandleErrorInfo { get; set; }

        /// <summary>
        ///Legacy comment translated to English.
        /// </summary>
        public string Url { get; set; }
    }

    /// <summary>
    /// Carries an exception and display message for an administration error view.
    /// </summary>
    public class Error_ExceptionVD : Error_BaseVD
    {
        public string Message { get; set; }
        public Exception Exception { get; set; }
    }


    /// <summary>
    /// Represents view data for an administration 404 response.
    /// </summary>
    public class Error_Error404VD : Error_BaseVD
    {
    }
}
