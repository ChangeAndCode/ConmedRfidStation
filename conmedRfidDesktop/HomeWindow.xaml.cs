using System.Windows;

namespace conmedRfidDesktop;

public partial class HomeWindow : Window
{
    public HomeWindow()
    {
        InitializeComponent();
    }

    private void Programming_Click(object sender, RoutedEventArgs e) =>
        OpenStation(StationKind.Write);

    private void Verification_Click(object sender, RoutedEventArgs e) =>
        OpenStation(StationKind.Verify);

    private void SupervisorLogin_Click(object sender, RoutedEventArgs e)
    {
        if (App.ShowLogin(this))
        {
            App.ShowAdminPanel(this);
        }
    }

    private void OpenStation(StationKind kind)
    {
        var station = new StationWindow(kind)
        {
            Owner = this,
        };
        station.ShowDialog();
    }
}
