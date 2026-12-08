using Microsoft.Playwright;
using Test_LR1.UITests.Infrastructure;
using Test_LR1.UITests.Pages;

namespace Test_LR1.UITests.Tests;

[Collection(BrowserCollection.Name)]
public sealed class MobileEmulationTests : UiTestBase
{
    public MobileEmulationTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public Task MobileDeviceProfile_ShowsTouchControlsAndViewportMeta() => RunAsync(async () =>
    {
        // isMobile поддерживается Chromium; для Firefox и WebKit мобильный сценарий
        // покрывается тестом ResponsiveTests через ширину viewport.
        if (!string.Equals(BrowserName, "chromium", StringComparison.Ordinal)
            && !string.Equals(BrowserName, "chrome", StringComparison.Ordinal))
        {
            return;
        }

        IBrowserContext mobileContext = await Fixture.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = TestSettings.BaseUrl,
            ViewportSize = new ViewportSize { Width = 390, Height = 844 },
            DeviceScaleFactor = 3,
            IsMobile = true,
            HasTouch = true,
            IgnoreHTTPSErrors = true,
            Locale = "ru-RU",
            UserAgent = "Mozilla/5.0 (iPhone; CPU iPhone OS 17_0 like Mac OS X) " +
                        "AppleWebKit/605.1.15 (KHTML, like Gecko) Version/17.0 Mobile/15E148 Safari/604.1"
        });

        try
        {
            IPage page = await mobileContext.NewPageAsync();
            (string name, string email, string password) = CreateUserData("qa4m");

            var register = new RegisterPage(page);
            await register.OpenAsync();
            await register.RegisterAsync(email, name, password);

            var game = new GamePage(page);
            await game.WaitForOnlineAsync();

            string viewportMeta = await page.Locator("meta[name='viewport']").GetAttributeAsync("content") ?? string.Empty;
            Assert.Contains("width=device-width", viewportMeta);
            Assert.True(await page.Locator(".touch-controls").IsVisibleAsync());
            Assert.Equal(4, await page.Locator(".touch-button").CountAsync());

            string evidenceDirectory = Path.Combine(TestSettings.ArtifactsDirectory, BrowserName);
            Directory.CreateDirectory(evidenceDirectory);
            await page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(evidenceDirectory, "game-mobile-device-emulation.png"),
                FullPage = true
            });
        }
        finally
        {
            await mobileContext.CloseAsync();
        }
    });
}
