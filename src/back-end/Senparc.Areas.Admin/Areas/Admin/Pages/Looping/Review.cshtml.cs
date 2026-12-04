/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: Review.cshtml.cs
    File description: Senparc.Areas.Admin.Areas.Admin.Pages.Looping related implementation

    Created by: Senparc - 20261203

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using Senparc.Areas.Admin;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Ncf.Core.Authorization;
using Senparc.Xncf.AreaBase.Admin.Filters;
using Senparc.Xncf.SystemManager.OHS.Local.AppService;
using Senparc.Ncf.Shared.Abstractions.Looping;

namespace Senparc.Areas.Admin.Areas.Admin.Pages.Looping;

/// <summary>
/// Provides the protected reviewer surface for pending ChangeSets.
/// </summary>
[AdminAuthorize(NcfAuthorizationPolicyNames.AdminOnly)]
public sealed class ReviewModel : PageModel
{
    private readonly LoopingChangeSetAppService _changeSets;
    private readonly IStringLocalizer<AdminResource> _localizer;

    public ReviewModel(
        LoopingChangeSetAppService changeSets,
        IStringLocalizer<AdminResource> localizer)
    {
        _changeSets = changeSets;
        _localizer = localizer;
    }

    public string Text(string key) => _localizer[key].Value;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnGetPendingAsync()
    {
        return new JsonResult(await _changeSets.GetPendingApprovals());
    }

    public async Task<IActionResult> OnPostApproveAsync(Guid changeSetId)
    {
        return new JsonResult(await _changeSets.Transition(
            new LoopingChangeSetTransitionRequest
            {
                ChangeSetId = changeSetId,
                Status = ChangeSetStatus.Approved
            }));
    }
}
