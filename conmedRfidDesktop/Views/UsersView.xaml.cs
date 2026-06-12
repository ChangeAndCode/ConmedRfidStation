using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop.Views;

public partial class UsersView : UserControl
{
    private readonly AuthService _auth = AppServices.Auth;
    private readonly UserManagementService _users = AppServices.UserManagement;
    private string? _selectedUserId;

    public UsersView()
    {
        InitializeComponent();
        NewRoleCombo.ItemsSource = new[] { UserRoles.Admin, UserRoles.Supervisor };
        NewRoleCombo.SelectedIndex = 1;
    }

    private async void UsersView_Loaded(object sender, RoutedEventArgs e) =>
        await ReloadAsync();

    private async void Refresh_Click(object sender, RoutedEventArgs e) =>
        await ReloadAsync();

    private void UsersGrid_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedUserId = (UsersGrid.SelectedItem as PublicUser)?.Id;
    }

    private async void CreateUser_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var actor = RequireActor();
            await _auth.RegisterAsync(
                actor,
                new RegisterUserInput(
                    NewUsernameTextBox.Text,
                    NewEmailTextBox.Text,
                    NewPasswordBox.Password,
                    NewRoleCombo.SelectedItem as string ?? UserRoles.Supervisor));

            NewUsernameTextBox.Clear();
            NewEmailTextBox.Clear();
            NewPasswordBox.Clear();
            SetStatus("Usuario creado", Brushes.DarkGreen);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void EnableUser_Click(object sender, RoutedEventArgs e) =>
        await SetActiveAsync(true);

    private async void DisableUser_Click(object sender, RoutedEventArgs e) =>
        await SetActiveAsync(false);

    private async Task SetActiveAsync(bool isActive)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_selectedUserId))
            {
                throw new InvalidOperationException("Selecciona un usuario");
            }

            await _users.SetActiveAsync(RequireActor(), _selectedUserId, isActive);
            SetStatus(isActive ? "Usuario habilitado" : "Usuario deshabilitado", Brushes.DarkGreen);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async void DeleteUser_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_selectedUserId))
            {
                throw new InvalidOperationException("Selecciona un usuario");
            }

            await _users.DeleteAsync(RequireActor(), _selectedUserId);
            _selectedUserId = null;
            SetStatus("Usuario eliminado", Brushes.DarkGreen);
            await ReloadAsync();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private async Task ReloadAsync()
    {
        try
        {
            var actor = RequireActor();
            UsersGrid.ItemsSource = await _users.ListAsync(actor);
            SetStatus($"{UsersGrid.Items.Count} usuarios", Brushes.Black);
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message, Brushes.DarkRed);
        }
    }

    private static AuthUser RequireActor() =>
        AppSession.Current ?? throw new InvalidOperationException("No hay sesion activa");

    private void SetStatus(string message, Brush foreground)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = foreground;
    }
}
