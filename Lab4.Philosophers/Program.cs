using System.Globalization;

namespace Lab4.Philosophers;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var culture = CultureInfo.GetCultureInfo("ru-RU");
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
