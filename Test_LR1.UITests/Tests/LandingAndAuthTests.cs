using Microsoft.Playwright;
using Test_LR1.UITests.Infrastructure;
using Test_LR1.UITests.Pages;

namespace Test_LR1.UITests.Tests;

[Collection(BrowserCollection.Name)]
public sealed class LandingAndAuthTests : UiTestBase
{
    public LandingAndAuthTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public Task AuthLanding_ShowsIntegralLayoutAndLoginEntryPoints() => RunAsync(async () =>
    {
        var landing = new LandingPage(Page);
        await landing.OpenAsync();
        await landing.AssertVisibleAsync();

        Assert.Equal("RIDER//ONLINE", (await landing.Brand.TextContentAsync())?.Trim());
        Assert.Equal(4, await landing.Features.CountAsync());
        Assert.Equal("/Registration/Login", await landing.LoginLink.GetAttributeAsync("href"));
        Assert.Equal("/Registration/Register", await landing.RegisterLink.GetAttributeAsync("href"));
        await AssertNoHorizontalOverflowAsync();

        await SaveEvidenceAsync("landing-desktop");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task AuthPages_NavbarLogoReturnsHomeAndFaviconIsServed() => RunAsync(async () =>
    {
        var landing = new LandingPage(Page);
        await landing.OpenAsync();
        LoginPage login = await landing.OpenLoginAsync();
        await login.AssertVisibleAsync();

        await login.NavbarBrand.ClickAsync();
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/");
        await landing.AssertVisibleAsync();

        RegisterPage register = await landing.OpenRegisterAsync();
        await register.AssertVisibleAsync();
        await register.NavbarBrand.ClickAsync();
        await Page.WaitForURLAsync(url => new Uri(url).AbsolutePath == "/");
        await landing.AssertVisibleAsync();

        IAPIResponse favicon = await Context.APIRequest.GetAsync($"{TestSettings.BaseUrl}/favicon.ico");
        Assert.Equal(200, favicon.Status);
        Assert.True((await favicon.BodyAsync()).Length > 0);
        Assert.StartsWith("image/", favicon.Headers["content-type"]);

        await SaveEvidenceAsync("login-logo-home");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task LoginForm_FieldsReceiveFocusAndButtonReactsToHover() => RunAsync(async () =>
    {
        var landing = new LandingPage(Page);
        await landing.OpenAsync();
        LoginPage login = await landing.OpenLoginAsync();
        await login.AssertVisibleAsync();

        await login.NameInput.ClickAsync();
        Assert.Equal("Name", await Page.EvaluateAsync<string>("() => document.activeElement?.id"));

        await login.PasswordInput.ClickAsync();
        Assert.Equal("Password", await Page.EvaluateAsync<string>("() => document.activeElement?.id"));

        await login.SubmitButton.HoverAsync();
        Assert.True(await login.SubmitButton.EvaluateAsync<bool>("element => element.matches(':hover')"));
        Assert.Equal("pointer", await login.SubmitButton.EvaluateAsync<string>(
            "element => getComputedStyle(element).cursor"));

        await SaveEvidenceAsync("login-focus-hover");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });
}
