using Microsoft.Playwright;
using Test_LR1.UITests.Infrastructure;
using Test_LR1.UITests.Pages;

namespace Test_LR1.UITests.Tests;

[Collection(BrowserCollection.Name)]
public sealed class SecurityUiTests : UiTestBase
{
    public SecurityUiTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public Task AnonymousDirectAccess_ShowsLandingAndRejectsHubNegotiation() => RunAsync(async () =>
    {
        var landing = new LandingPage(Page);
        await landing.OpenAsync();
        await landing.AssertVisibleAsync();

        Assert.Equal(0, await Page.Locator("#game-canvas").CountAsync());
        IAPIResponse negotiate = await Context.APIRequest.PostAsync(
            $"{TestSettings.BaseUrl}/GameHub/negotiate?negotiateVersion=1");

        Assert.Equal(401, negotiate.Status);
        Assert.DoesNotContain("connectionToken", await negotiate.TextAsync());

        await SaveEvidenceAsync("security-anonymous-landing");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task LoginErrors_DoNotRevealWhetherUserExists() => RunAsync(async () =>
    {
        (string name, string email, string password) = CreateUserData();
        var landing = new LandingPage(Page);
        await landing.OpenAsync();
        RegisterPage register = await landing.OpenRegisterAsync();
        await register.RegisterAsync(email, name, password);

        var game = new GamePage(Page);
        await game.WaitForOnlineAsync();
        await game.LogoutAsync();

        LoginPage login = await landing.OpenLoginAsync();
        await login.FillAsync(name, "WrongPassword!2026");
        Task<IResponse> firstLoginResponse = Page.WaitForResponseAsync(
            response => response.Url.Contains("/Registration/Login", StringComparison.Ordinal)
                && string.Equals(response.Request.Method, "POST", StringComparison.Ordinal));
        await login.SubmitAsync();
        await firstLoginResponse;
        await login.ValidationSummary.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000
        });
        string existingUserError = (await login.ValidationSummary.TextContentAsync())?.Trim() ?? string.Empty;
        Assert.Contains("Неверное имя или пароль", existingUserError);

        await login.FillAsync($"missing_{Guid.NewGuid():N}", "WrongPassword!2026");
        Task<IResponse> secondLoginResponse = Page.WaitForResponseAsync(
            response => response.Url.Contains("/Registration/Login", StringComparison.Ordinal)
                && string.Equals(response.Request.Method, "POST", StringComparison.Ordinal));
        await login.SubmitAsync();
        await secondLoginResponse;
        await login.ValidationSummary.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 10_000
        });
        string missingUserError = (await login.ValidationSummary.TextContentAsync())?.Trim() ?? string.Empty;
        Assert.Equal(existingUserError, missingUserError);
        Assert.DoesNotContain("not found", missingUserError, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("не найден", missingUserError, StringComparison.OrdinalIgnoreCase);

        await SaveEvidenceAsync("security-login-error");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task ErrorPages_DoNotExposeStackPathsOrSql() => RunAsync(async () =>
    {
        await NavigateAsync("/Home/Error");
        string errorBody = await Page.Locator("body").InnerTextAsync();
        Assert.Contains("Request ID", errorBody);
        Assert.DoesNotContain("Npgsql", errorBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SqlException", errorBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("at Test_LR1", errorBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("D:\\", errorBody, StringComparison.Ordinal);
        Assert.DoesNotContain("C:\\", errorBody, StringComparison.Ordinal);

        IAPIResponse missingApi = await Context.APIRequest.GetAsync(
            $"{TestSettings.BaseUrl}/api/does-not-exist-{Guid.NewGuid():N}");
        Assert.Equal(404, missingApi.Status);
        string missingBody = await missingApi.TextAsync();
        Assert.DoesNotContain("Npgsql", missingBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("SqlException", missingBody, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(" at Test_LR1", missingBody, StringComparison.OrdinalIgnoreCase);

        await SaveEvidenceAsync("security-error-page");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors(404);
    });

    [Fact]
    public Task IdentitySpoofing_IsIgnoredByLegacySignalRHub() => RunAsync(async () =>
    {
        (string name, string email, string password) = CreateUserData();

        var register = new RegisterPage(Page);
        await register.OpenAsync();
        await register.RegisterAsync(email, name, password);

        var game = new GamePage(Page);
        await game.WaitForOnlineAsync();

        string broadcast = await Page.EvaluateAsync<string>(
            """
            async ({ spoofed }) => {
                const connection = new signalR.HubConnectionBuilder()
                    .withUrl('/MouseControllerHub')
                    .configureLogging(signalR.LogLevel.None)
                    .build();

                let received = '';
                connection.on('ReceiveMousePosition', (userId, x, y) => {
                    received = `${userId}|${x}|${y}`;
                });

                await connection.start();
                await connection.invoke('SendMousePosition', spoofed, 12, 34);

                const deadline = Date.now() + 5000;
                while (!received && Date.now() < deadline) {
                    await new Promise(resolve => setTimeout(resolve, 50));
                }

                await connection.stop();
                return received;
            }
            """,
            new { spoofed = "spoofed-user" });

        Assert.StartsWith($"{name}|12|34", broadcast);
        Assert.DoesNotContain("spoofed-user", broadcast, StringComparison.OrdinalIgnoreCase);

        await SaveEvidenceAsync("security-identity-spoofing");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task AuthenticatedHubNegotiation_IgnoresSpoofedUserIdentifier() => RunAsync(async () =>
    {
        (string name, string email, string password) = CreateUserData();

        var register = new RegisterPage(Page);
        await register.OpenAsync();
        await register.RegisterAsync(email, name, password);

        var game = new GamePage(Page);
        await game.WaitForOnlineAsync();

        IAPIResponse negotiate = await Context.APIRequest.PostAsync(
            $"{TestSettings.BaseUrl}/GameHub/negotiate?negotiateVersion=1&userId=spoofed-user");

        Assert.Equal(200, negotiate.Status);
        string body = await negotiate.TextAsync();
        Assert.Contains("connectionToken", body);
        Assert.DoesNotContain("spoofed-user", body, StringComparison.OrdinalIgnoreCase);

        await SaveEvidenceAsync("security-hub-negotiate");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });
}
