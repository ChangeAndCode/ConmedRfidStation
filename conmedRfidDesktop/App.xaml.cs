using System.Windows;

namespace conmedRfidDesktop;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        if (!ShowLogin())
        {
            Shutdown();
            return;
        }

        var mainWindow = new MainWindow();
        MainWindow = mainWindow;
        ShutdownMode = ShutdownMode.OnMainWindowClose;
        mainWindow.Show();
    }

    internal static bool ShowLogin()
    {
        var login = new LoginWindow();
        return login.ShowDialog() == true && AppSession.Current is not null;
    }
}
