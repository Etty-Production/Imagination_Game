using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Playwright;

namespace Test_LR1.UITests.Infrastructure;

public abstract class UiTestBase : IAsyncLifetime
{
    private readonly List<string> _consoleErrors = new();
    private readonly List<string> _failedRequests = new();
    private readonly List<string> _httpErrors = new();

    protected UiTestBase(PlaywrightFixture fixture)
    {
        Fixture = fixture;
    }

    protected PlaywrightFixture Fixture { get; }

    protected IBrowserContext Context { get; private set; } = null!;

    protected IPage Page { get; private set; } = null!;

    protected string BrowserName => Fixture.BrowserName;

    protected IReadOnlyList<string> ConsoleErrors => _consoleErrors;

    protected IReadOnlyList<string> FailedRequests => _failedRequests;

    protected IReadOnlyList<string> HttpErrors => _httpErrors;

    public async Task InitializeAsync()
    {
        Context = await Fixture.Browser.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = TestSettings.BaseUrl,
            ViewportSize = new ViewportSize { Width = 1440, Height = 900 },
            IgnoreHTTPSErrors = true,
            Locale = "ru-RU"
        });

        Page = await Context.NewPageAsync();
        Page.Console += (_, message) =>
        {
            if (string.Equals(message.Type, "error", StringComparison.OrdinalIgnoreCase))
            {
                _consoleErrors.Add(message.Text);
            }
        };
        Page.RequestFailed += (_, request) =>
        {
            _failedRequests.Add($"{request.Method} {request.Url}: {request.Failure}");
        };
        Page.Response += (_, response) =>
        {
            if (response.Status >= 400)
            {
                _httpErrors.Add($"{response.Status} {response.Request.Method} {response.Url}");
            }
        };
    }

    public async Task DisposeAsync()
    {
        await Context.CloseAsync();
    }

    protected async Task RunAsync(Func<Task> test, [CallerMemberName] string testName = "")
    {
        try
        {
            await test();
        }
        catch
        {
            await SaveFailureEvidenceAsync(testName);
            throw;
        }
    }

    protected async Task NavigateAsync(string path = "/")
    {
        await Page.GotoAsync(path, new PageGotoOptions
        {
            WaitUntil = WaitUntilState.Load
        });
    }

    protected async Task SaveEvidenceAsync(string name, bool fullPage = true)
    {
        string directory = Path.Combine(TestSettings.ArtifactsDirectory, BrowserName);
        Directory.CreateDirectory(directory);

        await Page.ScreenshotAsync(new PageScreenshotOptions
        {
            Path = Path.Combine(directory, $"{Sanitize(name)}.png"),
            FullPage = fullPage
        });
    }

    protected async Task AssertNoHorizontalOverflowAsync()
    {
        bool overflow = await Page.EvaluateAsync<bool>(
            """
            () => {
                const documentElement = document.documentElement;
                const body = document.body;
                return documentElement.scrollWidth > documentElement.clientWidth + 1
                    || body.scrollWidth > body.clientWidth + 1;
            }
            """);

        Assert.False(overflow,
            $"Горизонтальная прокрутка на {BrowserName}: " +
            $"documentWidth={await Page.EvaluateAsync<int>("() => document.documentElement.scrollWidth")}, " +
            $"viewportWidth={await Page.EvaluateAsync<int>("() => document.documentElement.clientWidth")}");
    }

    protected void AssertNoConsoleErrors()
    {
        Assert.True(_consoleErrors.Count == 0,
            $"Ошибки в консоли ({BrowserName}):{Environment.NewLine}{string.Join(Environment.NewLine, _consoleErrors)}");
    }

    protected void AssertNoFailedRequests(params string[] allowedUrlParts)
    {
        string[] unexpected = _failedRequests
            .Where(failure => !allowedUrlParts.Any(part =>
                failure.Contains(part, StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        Assert.True(unexpected.Length == 0,
            $"Неуспешные запросы ({BrowserName}):{Environment.NewLine}{string.Join(Environment.NewLine, unexpected)}");
    }

    protected void AssertNoUnexpectedHttpErrors(params int[] allowedStatuses)
    {
        string[] unexpected = _httpErrors
            .Where(error =>
            {
                string statusText = error[..3];
                return !int.TryParse(statusText, out int status) || !allowedStatuses.Contains(status);
            })
            .ToArray();

        Assert.True(unexpected.Length == 0,
            $"HTTP-ошибки ({BrowserName}):{Environment.NewLine}{string.Join(Environment.NewLine, unexpected)}");
    }

    protected static (string Name, string Email, string Password) CreateUserData(string prefix = "qa4")
    {
        string suffix = Guid.NewGuid().ToString("N")[..12];
        return ($"{prefix}_{suffix}", $"{prefix}_{suffix}@example.test", "QaTask4!2026");
    }

    protected static string RepeatToLength(string value, int length)
    {
        var builder = new StringBuilder(length);
        while (builder.Length < length)
        {
            builder.Append(value);
        }

        return builder.ToString(0, length);
    }

    private async Task SaveFailureEvidenceAsync(string testName)
    {
        string directory = Path.Combine(TestSettings.ArtifactsDirectory, BrowserName, "failures");
        Directory.CreateDirectory(directory);

        string stamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        string baseName = $"{Sanitize(testName)}-{stamp}";

        try
        {
            await Page.ScreenshotAsync(new PageScreenshotOptions
            {
                Path = Path.Combine(directory, $"{baseName}.png"),
                FullPage = true
            });
        }
        catch
        {
            // Страница могла быть уже закрыта. Основное исключение теста важнее.
        }

        var log = new StringBuilder();
        log.AppendLine($"browser: {BrowserName}");
        log.AppendLine($"url: {Page.Url}");
        log.AppendLine("console errors:");
        log.AppendLine(_consoleErrors.Count == 0 ? "  (none)" : string.Join(Environment.NewLine, _consoleErrors.Select(error => $"  {error}")));
        log.AppendLine("failed requests:");
        log.AppendLine(_failedRequests.Count == 0 ? "  (none)" : string.Join(Environment.NewLine, _failedRequests.Select(error => $"  {error}")));
        log.AppendLine("http errors:");
        log.AppendLine(_httpErrors.Count == 0 ? "  (none)" : string.Join(Environment.NewLine, _httpErrors.Select(error => $"  {error}")));

        await File.WriteAllTextAsync(Path.Combine(directory, $"{baseName}.txt"), log.ToString());
    }

    private static string Sanitize(string value)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(value.Select(character => invalid.Contains(character) ? '_' : character).ToArray());
    }
}
