using Microsoft.Playwright;

namespace Test_LR1.UITests.Pages;

public abstract class BasePage
{
    protected BasePage(IPage page)
    {
        Page = page;
    }

    protected IPage Page { get; }

    public abstract string Path { get; }

    public virtual async Task OpenAsync()
    {
        await Page.GotoAsync(Path, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.Load
        });
    }

    public async Task<bool> HasHorizontalOverflowAsync()
    {
        return await Page.EvaluateAsync<bool>(
            """
            () => {
                const documentElement = document.documentElement;
                const body = document.body;
                return documentElement.scrollWidth > documentElement.clientWidth + 1
                    || body.scrollWidth > body.clientWidth + 1;
            }
            """);
    }

    protected async Task WaitForVisibleAsync(ILocator locator, float timeoutMs = 15_000)
    {
        await locator.WaitForAsync(new LocatorWaitForOptions
        {
            State = WaitForSelectorState.Visible,
            Timeout = timeoutMs
        });
    }

    protected async Task WaitForPathAsync(string absolutePath, float timeoutMs = 15_000)
    {
        await Page.WaitForURLAsync(
            url => string.Equals(new Uri(url).AbsolutePath, absolutePath, StringComparison.OrdinalIgnoreCase),
            new PageWaitForURLOptions { Timeout = timeoutMs });
    }
}
