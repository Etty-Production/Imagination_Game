using Microsoft.Playwright;

namespace Test_LR1.UITests.Pages;

public sealed class LandingPage : BasePage
{
    public LandingPage(IPage page) : base(page)
    {
    }

    public override string Path => "/";

    public ILocator Root => Page.Locator(".auth-screen");

    public ILocator Brand => Page.Locator(".auth-card .brand-xl");

    public ILocator LoginLink => Page.Locator("a[href='/Registration/Login']");

    public ILocator RegisterLink => Page.Locator("a[href='/Registration/Register']");

    public ILocator Features => Page.Locator(".auth-features > div");

    public async Task<LoginPage> OpenLoginAsync()
    {
        await LoginLink.ClickAsync();
        await WaitForPathAsync("/Registration/Login");
        return new LoginPage(Page);
    }

    public async Task<RegisterPage> OpenRegisterAsync()
    {
        await RegisterLink.ClickAsync();
        await WaitForPathAsync("/Registration/Register");
        return new RegisterPage(Page);
    }

    public async Task AssertVisibleAsync()
    {
        await WaitForVisibleAsync(Root);
        await WaitForVisibleAsync(Brand);
        await WaitForVisibleAsync(LoginLink);
        await WaitForVisibleAsync(RegisterLink);
    }
}
