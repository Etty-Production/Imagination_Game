using Test_LR1.UITests.Infrastructure;
using Test_LR1.UITests.Pages;

namespace Test_LR1.UITests.Tests;

[Collection(BrowserCollection.Name)]
public sealed class ResponsiveTests : UiTestBase
{
    public ResponsiveTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public Task AuthLanding_RemainsUsableAtDesktopTabletAndMobileWidths() => RunAsync(async () =>
    {
        var landing = new LandingPage(Page);

        (int Width, int Height, string Name)[] viewports =
        {
            (1920, 1080, "1920x1080"),
            (1440, 900, "1440x900"),
            (768, 1024, "768x1024"),
            (390, 844, "390x844")
        };

        foreach ((int width, int height, string name) in viewports)
        {
            await Page.SetViewportSizeAsync(width, height);
            await landing.OpenAsync();
            await landing.AssertVisibleAsync();
            await AssertNoHorizontalOverflowAsync();
            await SaveEvidenceAsync($"landing-{name}");
        }

        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task AuthLanding_SurvivesPageZoomEmulation() => RunAsync(async () =>
    {
        var landing = new LandingPage(Page);
        await landing.OpenAsync();
        await landing.AssertVisibleAsync();

        await Page.EvaluateAsync("document.documentElement.style.zoom = '1.5'");
        await landing.AssertVisibleAsync();
        await AssertNoHorizontalOverflowAsync();

        await SaveEvidenceAsync("landing-zoom-150");
        await Page.EvaluateAsync("document.documentElement.style.zoom = '1'");

        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task AuthenticatedGame_UsesMobileHudWithoutOverflow() => RunAsync(async () =>
    {
        (string name, string email, string password) = CreateUserData();

        var register = new RegisterPage(Page);
        await register.OpenAsync();
        await register.AssertVisibleAsync();
        await register.RegisterAsync(email, name, password);

        var game = new GamePage(Page);
        await game.WaitForOnlineAsync();

        await Page.SetViewportSizeAsync(390, 844);
        await game.WaitForOnlineAsync();

        Assert.True(await game.Canvas.IsVisibleAsync());
        Assert.True(await Page.Locator(".touch-controls").IsVisibleAsync());
        Assert.False(await Page.Locator(".controls-hint").IsVisibleAsync());
        Assert.Equal(4, await Page.Locator(".touch-button").CountAsync());
        await AssertNoHorizontalOverflowAsync();

        var speedBox = await Page.Locator("#speed-panel").BoundingBoxAsync();
        var touchBox = await Page.Locator(".touch-controls").BoundingBoxAsync();
        Assert.NotNull(speedBox);
        Assert.NotNull(touchBox);
        Assert.True(speedBox!.Y + speedBox.Height <= touchBox!.Y + 1,
            $"Панель скорости перекрывает сенсорные кнопки: " +
            $"speed.bottom={speedBox.Y + speedBox.Height:F1}, touch.top={touchBox.Y:F1}");

        await SaveEvidenceAsync("game-mobile-390x844");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });
}
