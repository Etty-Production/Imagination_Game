using Microsoft.Playwright;

namespace Test_LR1.UITests.Pages;

public sealed class RegisterPage : BasePage
{
    public RegisterPage(IPage page) : base(page)
    {
    }

    public override string Path => "/Registration/Register";

    public ILocator Title => Page.Locator("h2");

    public ILocator EmailInput => Page.Locator("#Email");

    public ILocator DisplayNameInput => Page.Locator("#DisplayName");

    public ILocator PasswordInput => Page.Locator("#Password");

    public ILocator ConfirmPasswordInput => Page.Locator("#ConfirmPassword");

    public ILocator SubmitButton => Page.Locator("button[type='submit']");

    public ILocator ValidationSummary => Page.Locator(".validation-summary-errors");

    public ILocator NavbarBrand => Page.Locator("a.navbar-brand");

    public async Task FillAsync(string email, string displayName, string password, string? confirmPassword = null)
    {
        await EmailInput.FillAsync(email);
        await DisplayNameInput.FillAsync(displayName);
        await PasswordInput.FillAsync(password);
        await ConfirmPasswordInput.FillAsync(confirmPassword ?? password);
    }

    public async Task SubmitAsync()
    {
        await SubmitButton.ClickAsync();
    }

    public async Task<GamePage> RegisterAsync(string email, string displayName, string password)
    {
        await FillAsync(email, displayName, password);
        await SubmitAsync();
        await WaitForPathAsync("/");
        return new GamePage(Page);
    }

    public async Task AssertVisibleAsync()
    {
        await WaitForVisibleAsync(Title);
        await WaitForVisibleAsync(EmailInput);
        await WaitForVisibleAsync(DisplayNameInput);
        await WaitForVisibleAsync(PasswordInput);
        await WaitForVisibleAsync(ConfirmPasswordInput);
        await WaitForVisibleAsync(SubmitButton);
    }
}
