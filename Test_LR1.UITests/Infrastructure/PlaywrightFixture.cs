using Microsoft.Playwright;

namespace Test_LR1.UITests.Infrastructure;

public sealed class PlaywrightFixture : IAsyncLifetime
{
    private IPlaywright? _playwright;

    public IBrowser Browser { get; private set; } = null!;

    public string BrowserName => TestSettings.BrowserName;

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();

        Browser = BrowserName switch
        {
            "firefox" => await _playwright.Firefox.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = TestSettings.Headless
            }),
            "webkit" => await _playwright.Webkit.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = TestSettings.Headless
            }),
            "chromium" => await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Headless = TestSettings.Headless
            }),
            "chrome" => await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Channel = "chrome",
                Headless = TestSettings.Headless
            }),
            "msedge" => await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions
            {
                Channel = "msedge",
                Headless = TestSettings.Headless
            }),
            _ => throw new InvalidOperationException(
                $"Неизвестный браузер '{BrowserName}'. Допустимы chromium, chrome, msedge, firefox и webkit.")
        };
    }

    public async Task DisposeAsync()
    {
        await Browser.DisposeAsync();
        _playwright?.Dispose();
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class BrowserCollection : ICollectionFixture<PlaywrightFixture>
{
    public const string Name = "playwright-browser";
}
