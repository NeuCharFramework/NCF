/*----------------------------------------------------------------

    Copyright (C) 2026 Senparc

    File name: User.cshtml.cs
    File description: Senparc.Areas.Admin.Areas.Admin.Pages.NeuCharPivot related implementation

    Created by: Senparc - 20261203

    Modified by: Senparc - 20261203
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

    Modified by: Senparc - 20261204
    Change description: v1.0.0-preview.2 Improve source documentation, headers, and module metadata consistency.

----------------------------------------------------------------*/

using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Localization;
using Senparc.Areas.Admin.OHS.Local.AppService;
using Senparc.Ncf.Core.MultiTenant;
using Senparc.Xncf.AreaBase.Admin.Filters;
using System.Threading.Tasks;

namespace Senparc.Areas.Admin.Areas.Admin.Pages.NeuCharPivot;

/// <summary>
/// Provides the ordinary-user no-code Pivot draft editor. This page never
/// publishes or executes a Function.
/// </summary>
[ApiAuthorize]
public sealed class UserModel : PageModel
{
    private readonly NeuCharPivotUserPageAppService _pageService;
    private readonly IStringLocalizer<AdminResource> _localizer;
    private readonly RequestTenantInfo _tenantInfo;

    public UserModel(
        NeuCharPivotUserPageAppService pageService,
        IStringLocalizer<AdminResource> localizer,
        RequestTenantInfo tenantInfo)
    {
        _pageService = pageService;
        _localizer = localizer;
        _tenantInfo = tenantInfo;
    }

    public int CurrentTenantId => _tenantInfo?.Id ?? 0;

    public int CurrentUserId
    {
        get
        {
            var rawUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? User.FindFirstValue("sub");
            return int.TryParse(rawUserId, out var userId) ? userId : 0;
        }
    }

    public string Text(string key) => _localizer[key].Value;

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnGetListAsync()
    {
        return new JsonResult(await _pageService.List());
    }

    public async Task<IActionResult> OnGetDraftAsync(
        [FromQuery] string pageKey,
        [FromQuery] int revision = 0)
    {
        return new JsonResult(await _pageService.GetDraft(pageKey, revision));
    }

    public async Task<IActionResult> OnGetCapabilitiesAsync()
    {
        return new JsonResult(await _pageService.GetCapabilities());
    }

    public async Task<IActionResult> OnPostSaveAsync(
        [FromBody] NeuCharPivotPageDraftRequest request)
    {
        return new JsonResult(await _pageService.CreateDraft(request));
    }

    public async Task<IActionResult> OnPostSubmitAsync(
        [FromQuery] string pageKey,
        [FromQuery] int revision = 0)
    {
        return new JsonResult(await _pageService.SubmitForReview(pageKey, revision));
    }

    public async Task<IActionResult> OnPostPublishAsync(
        [FromQuery] string pageKey,
        [FromQuery] int revision = 0)
    {
        return new JsonResult(await _pageService.PublishApproved(pageKey, revision));
    }

    public async Task<IActionResult> OnGetPreviewAsync(
        [FromQuery] string pageKey,
        [FromQuery] int revision)
    {
        return new JsonResult(await _pageService.Preview(pageKey, revision));
    }
}
