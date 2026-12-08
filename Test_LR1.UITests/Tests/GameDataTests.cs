using Microsoft.Playwright;
using Test_LR1.UITests.Infrastructure;
using Test_LR1.UITests.Pages;

namespace Test_LR1.UITests.Tests;

[Collection(BrowserCollection.Name)]
public sealed class GameDataTests : UiTestBase
{
    public GameDataTests(PlaywrightFixture fixture) : base(fixture)
    {
    }

    [Fact]
    public Task LongDisplayName_IsAcceptedAndDoesNotBreakHud() => RunAsync(async () =>
    {
        string suffix = Guid.NewGuid().ToString("N")[..8];
        string name = RepeatToLength($"qa4_{suffix}_", 50);
        string email = $"qa4_{suffix}@example.test";

        var register = new RegisterPage(Page);
        await register.OpenAsync();
        await register.RegisterAsync(email, name, "QaTask4!2026");

        var game = new GamePage(Page);
        await game.WaitForOnlineAsync();

        Assert.True(await game.UserName.IsVisibleAsync());
        Assert.Contains(name, await game.UserName.TextContentAsync());
        Assert.Equal("ellipsis", await game.UserName.EvaluateAsync<string>(
            "element => getComputedStyle(element).textOverflow"));
        await AssertNoHorizontalOverflowAsync();

        await SaveEvidenceAsync("game-long-name");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task ShortDisplayName_CanCreateAnotherRoom() => RunAsync(async () =>
    {
        string suffix = Guid.NewGuid().ToString("N")[..10];
        string name = $"q{suffix[..3]}";
        string email = $"qa4_{suffix}@example.test";

        var register = new RegisterPage(Page);
        await register.OpenAsync();
        await register.RegisterAsync(email, name, "QaTask4!2026");

        var game = new GamePage(Page);
        await game.WaitForOnlineAsync();
        await game.OpenRoomsAsync();

        Assert.True(await game.RoomItems.CountAsync() >= 1);
        string firstRoom = await game.RoomLabel.TextContentAsync() ?? string.Empty;

        await game.CreateRoomAsync();
        await game.OpenRoomsAsync();

        string secondRoom = await game.RoomLabel.TextContentAsync() ?? string.Empty;
        Assert.NotEqual(firstRoom, secondRoom);
        Assert.True(await game.RoomItems.CountAsync() >= 1);

        await SaveEvidenceAsync("game-room-modal");
        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });

    [Fact]
    public Task ManyRooms_AreRenderedAsScrollableList() => RunAsync(async () =>
    {
        var contexts = new List<IBrowserContext>();
        try
        {
            for (int index = 0; index < 8; index++)
            {
                IBrowserContext context = await Fixture.Browser.NewContextAsync(new BrowserNewContextOptions
                {
                    BaseURL = TestSettings.BaseUrl,
                    ViewportSize = new ViewportSize { Width = 1200, Height = 800 },
                    IgnoreHTTPSErrors = true,
                    Locale = "ru-RU"
                });
                contexts.Add(context);

                IPage page = await context.NewPageAsync();
                (string name, string email, string password) = CreateUserData($"qa4r{index}");
                var register = new RegisterPage(page);
                await register.OpenAsync();
                await register.RegisterAsync(email, name, password);

                var game = new GamePage(page);
                await game.WaitForOnlineAsync();
                await game.OpenRoomsAsync();
                await game.CreateRoomAsync();
            }

            IPage primaryPage = contexts[0].Pages[0];
            var primaryGame = new GamePage(primaryPage);
            await primaryGame.WaitForOnlineAsync();
            await primaryGame.OpenRoomsAsync();

            await primaryPage.WaitForFunctionAsync(
                "() => document.querySelectorAll('#room-list .room-item').length >= 8",
                null,
                new PageWaitForFunctionOptions { Timeout = 20_000 });

            IReadOnlyList<string> roomNames = await primaryGame.GetRoomNamesAsync();
            Assert.True(roomNames.Count >= 8);
            Assert.Equal(roomNames.Count, roomNames.Distinct(StringComparer.Ordinal).Count());
            Assert.False(await primaryGame.EmptyRooms.IsVisibleAsync());

            await primaryPage.WaitForFunctionAsync(
                "() => getComputedStyle(document.getElementById('room-modal')).opacity === '1'",
                null,
                new PageWaitForFunctionOptions { Timeout = 5_000 });
            await primaryPage.BringToFrontAsync();

            string evidenceDirectory = Path.Combine(TestSettings.ArtifactsDirectory, BrowserName);
            Directory.CreateDirectory(evidenceDirectory);
            await primaryPage.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(evidenceDirectory, "game-many-rooms.png"),
                FullPage = true
            });
        }
        finally
        {
            foreach (IBrowserContext context in contexts)
            {
                await context.CloseAsync();
            }
        }

        AssertNoConsoleErrors();
        AssertNoFailedRequests();
        AssertNoUnexpectedHttpErrors();
    });
}
