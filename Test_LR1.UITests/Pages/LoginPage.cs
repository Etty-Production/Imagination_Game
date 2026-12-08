using Microsoft.Playwright;

namespace Test_LR1.UITests.Pages;

public sealed class LoginPage : BasePage
{
    public LoginPage(IPage page) : base(page)
    {
    }

    public override string Path => "/Registration/Login";

    public ILocator Title => Page.Locator("h2");

    public ILocator NameInput => Page.Locator("#Name");

    public ILocator PasswordInput => Page.Locator("#Password");

    public ILocator RememberMe => Page.Locator("#RememberMe");

    public ILocator SubmitButton => Page.Locator("button[type='submit']");

    public ILocator ValidationSummary => Page.Locator(".validation-summary-errors");

    public ILocator NavbarBrand => Page.Locator("a.navbar-brand");

    public async Task FillAsync(string name, string password)
    {
        await NameInput.FillAsync(name);
        await PasswordInput.FillAsync(password);
    }

    public async Task SubmitAsync()
    {
        await SubmitButton.ClickAsync();
    }

    public async Task<GamePage> LoginAsync(string name, string password)
    {
        await FillAsync(name, password);
        await SubmitAsync();
        await WaitForPathAsync("/");
        return new GamePage(Page);
    }

    public async Task AssertVisibleAsync()
    {
        await WaitForVisibleAsync(Title);
        await WaitForVisibleAsync(NameInput);
        await WaitForVisibleAsync(PasswordInput);
        await WaitForVisibleAsync(SubmitButton);
    }
}
