using Ins4ImageStudio.Pages.Account;
using Ins4ImageStudio.Pages.Admin;
using Microsoft.AspNetCore.Authorization;
using Xunit;

namespace Ins4ImageStudio.Tests;

public sealed class RolePolicyTests
{
    [Theory]
    [InlineData(typeof(SettingsModel))]
    [InlineData(typeof(UsersModel))]
    [InlineData(typeof(UsageModel))]
    public void Administrative_pages_require_the_Admin_role(Type pageModel)
    {
        var authorization = pageModel.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
            .Cast<AuthorizeAttribute>().SingleOrDefault();
        Assert.NotNull(authorization);
        Assert.Equal("Admin", authorization!.Roles);
    }

    [Fact]
    public void Public_registration_does_not_require_an_admin_session()
    {
        Assert.NotNull(typeof(RegisterModel).GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true).SingleOrDefault());
    }

    [Fact]
    public void Error_page_is_anonymous_to_prevent_authentication_redirect_loops()
    {
        Assert.NotNull(typeof(Ins4ImageStudio.Pages.ErrorModel).GetCustomAttributes(typeof(AllowAnonymousAttribute), inherit: true).SingleOrDefault());
    }
}
