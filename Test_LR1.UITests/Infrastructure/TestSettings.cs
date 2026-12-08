namespace Test_LR1.UITests.Infrastructure;

public static class TestSettings
{
    public static string BaseUrl =>
        (Environment.GetEnvironmentVariable("RIDER_BASE_URL") ?? "http://127.0.0.1:7000").TrimEnd('/');

    public static string BrowserName =>
        (Environment.GetEnvironmentVariable("PLAYWRIGHT_BROWSER") ?? "chromium").Trim().ToLowerInvariant();

    public static bool Headless =>
        !string.Equals(Environment.GetEnvironmentVariable("PLAYWRIGHT_HEADED"), "1", StringComparison.Ordinal);

    public static string ArtifactsDirectory
    {
        get
        {
            string? configured = Environment.GetEnvironmentVariable("RIDER_UI_ARTIFACTS");
            if (!string.IsNullOrWhiteSpace(configured))
            {
                return Path.GetFullPath(configured);
            }

            string root = FindRepositoryRoot();
            return Path.Combine(root, "docs", "testing-task-4", "evidence", "ui");
        }
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "Test_LR1.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        return AppContext.BaseDirectory;
    }
}
