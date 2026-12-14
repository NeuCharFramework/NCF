using System.Reflection;
using Senparc.Areas.Admin.OHS.Local.AppService;
using Senparc.Areas.Admin.Areas.Admin.Pages.NeuCharPivot;
using Senparc.CO2NET;
using Senparc.CO2NET.ApiBind;
using Senparc.Ncf.AreaBase.Admin.Filters;
using Senparc.Xncf.AreaBase.Admin.Filters;

namespace Senparc.Areas.Admin.Tests.Domain.Services;

[TestClass]
public class NeuCharPivotUserPageAppServiceTests
{
    [TestMethod]
    public void UserPageDraftApi_UsesApiAuthorizationWithoutAdminOnlyPolicy()
    {
        var type = typeof(NeuCharPivotUserPageAppService);
        var apiAuthorize = type.GetCustomAttribute<ApiAuthorizeAttribute>();

        Assert.IsNotNull(apiAuthorize);
        Assert.IsNull(type.GetCustomAttribute<AdminAuthorizeAttribute>());

        var method = type.GetMethod(nameof(
            NeuCharPivotUserPageAppService.CreateDraft));
        Assert.IsNotNull(method);
        Assert.IsNotNull(method.GetCustomAttribute<ApiBindAttribute>());
        Assert.AreEqual(
            CO2NET.WebApi.ApiRequestMethod.Post,
            method.GetCustomAttribute<ApiBindAttribute>()!.ApiRequestMethod);
        Assert.IsNotNull(type.GetMethod(nameof(
            NeuCharPivotUserPageAppService.Preview)));
        Assert.IsNotNull(type.GetMethod(nameof(
            NeuCharPivotUserPageAppService.List)));
        Assert.IsNotNull(type.GetMethod(nameof(
            NeuCharPivotUserPageAppService.GetDraft)));
        Assert.IsNotNull(type.GetMethod(nameof(
            NeuCharPivotUserPageAppService.GetCapabilities)));
    }

    [TestMethod]
    public void UserPivotPage_UsesApiAuthorizationWithoutAdminOnlyAttribute()
    {
        var authorization = typeof(UserModel)
            .GetCustomAttribute<ApiAuthorizeAttribute>();

        Assert.IsNotNull(authorization);
        Assert.IsNull(typeof(UserModel)
            .GetCustomAttribute<AdminAuthorizeAttribute>());
    }
}
