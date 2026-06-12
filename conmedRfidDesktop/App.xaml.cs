using System.Windows;

namespace conmedRfidDesktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        var homeWindow = new HomeWindow();
        MainWindow = homeWindow;
        homeWindow.Show();
    }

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
