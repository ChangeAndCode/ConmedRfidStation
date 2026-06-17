using System.Windows;

namespace conmedRfidDesktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        if (TryResolveDirectStation(e.Args) is StationKind stationKind)
        {
            var stationWindow = new StationWindow(stationKind);
            MainWindow = stationWindow;
            stationWindow.Show();
            return;
        }

        var homeWindow = new HomeWindow();
        MainWindow = homeWindow;
        homeWindow.Show();
    }

    private static StationKind? TryResolveDirectStation(string[] args)
    {
        for (var i = 0; i < args.Length; i++)
        {
            var arg = args[i].Trim();
            if (arg.Equals("--station", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
            {
                return ParseStationKind(args[++i]);
            }

            if (arg.StartsWith("--station=", StringComparison.OrdinalIgnoreCase))
            {
                return ParseStationKind(arg["--station=".Length..]);
            }
        }

        return null;
    }

    private static StationKind? ParseStationKind(string? value) =>
        value?.Trim().ToLowerInvariant() switch
        {
            "write" => StationKind.Write,
            "verify" => StationKind.Verify,
            _ => null,
        };

    internal static bool ShowLogin(Window? owner = null)
    {
        var login = new LoginWindow();
        if (owner is not null)
        {
            login.Owner = owner;
        }

        return login.ShowDialog() == true && AppSession.Current is not null;
    }

    internal static void ShowAdminPanel(Window? owner = null)
    {
        if (AppSession.Current is null && !ShowLogin(owner))
        {
            return;
        }

        var mainWindow = new MainWindow();
        if (owner is not null)
        {
            mainWindow.Owner = owner;
        }

        mainWindow.ShowDialog();
    }
}
