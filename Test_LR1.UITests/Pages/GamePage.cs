using Microsoft.Playwright;

namespace Test_LR1.UITests.Pages;

public sealed class GamePage : BasePage
{
    public GamePage(IPage page) : base(page)
    {
    }

    public override string Path => "/";

    public ILocator Canvas => Page.Locator("#game-canvas");

    public ILocator ConnectionStatus => Page.Locator("#connection-status");

    public ILocator JoinOverlay => Page.Locator("#join-overlay");

    public ILocator RoomsButton => Page.Locator("#btn-rooms");

    public ILocator RoomModal => Page.Locator("#room-modal");

    public ILocator RoomList => Page.Locator("#room-list");

    public ILocator RoomItems => Page.Locator("#room-list .room-item");

    public ILocator EmptyRooms => Page.Locator("#room-list .room-empty");

    public ILocator RoomLabel => Page.Locator("#room-label");

    public ILocator Leaderboard => Page.Locator("#leaderboard-list");

    public ILocator UserName => Page.Locator(".user-name");

    public ILocator Brand => Page.Locator(".brand");

    public ILocator LogoutButton => Page.Locator("form.logout-form button[type='submit']");

    public async Task WaitForOnlineAsync(float timeoutMs = 20_000)
    {
        await WaitForVisibleAsync(Canvas, timeoutMs);
        await Page.WaitForSelectorAsync("#connection-status[data-state='online']", new PageWaitForSelectorOptions
        {
            Timeout = timeoutMs
        });
        await JoinOverlay.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Hidden,
            Timeout = timeoutMs
        });
    }

    public async Task OpenRoomsAsync()
    {
        await RoomsButton.ClickAsync();
        await WaitForVisibleAsync(RoomModal);

        await Page.WaitForFunctionAsync(
            "() => document.querySelectorAll('#room-list .room-item, #room-list .room-empty').length > 0",
            null,
            new PageWaitForFunctionOptions { Timeout = 10_000 });
    }

    public async Task CreateRoomAsync()
    {
        await Page.Locator("#btn-create").ClickAsync();
        await RoomModal.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Hidden,
            Timeout = 15_000
        });
    }

    public async Task<IReadOnlyList<string>> GetRoomNamesAsync()
    {
        return await Page.Locator("#room-list .room-item-name").AllTextContentsAsync();
    }

    public async Task<LandingPage> LogoutAsync()
    {
        await LogoutButton.ClickAsync();
        await WaitForPathAsync("/");
        await Page.Locator(".auth-screen").WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = 15_000
        });
        return new LandingPage(Page);
    }
}
