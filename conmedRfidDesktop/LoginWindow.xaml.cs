using System.Windows;
using System.Windows.Media;
using ConMedRfid.Infrastructure.Documents;
using ConMedRfid.Infrastructure.Services;

namespace conmedRfidDesktop;

public partial class LoginWindow : Window
{
    private readonly AuthService _auth = AppServices.Auth;
    private bool _isBootstrap;

    public LoginWindow()
    {
        InitializeComponent();
        RoleCombo.ItemsSource = new[] { UserRoles.Admin, UserRoles.Supervisor };
        RoleCombo.SelectedIndex = 0;
    }

    private async void LoginWindow_Loaded(object sender, RoutedEventArgs e)
    {
        try
        {
            _isBootstrap = !await _auth.HasUsersAsync();
            ConfigureMode();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message);
        }
    }

    private void ConfigureMode()
    {
        if (_isBootstrap)
        {
            Title = "ConMed RFID — Registro inicial";
            TitleTextBlock.Text = "Registrar administrador";
            HintTextBlock.Text = "No hay usuarios en MongoDB. Crea el primer administrador local.";
            SubmitButton.Content = "Crear y entrar";
            UsernameLabel.Visibility = Visibility.Visible;
            UsernameTextBox.Visibility = Visibility.Visible;
            RoleLabel.Visibility = Visibility.Collapsed;
            RoleCombo.Visibility = Visibility.Collapsed;
            return;
        }

        TitleTextBlock.Text = "Iniciar sesion";
        HintTextBlock.Text = "Usa el correo y contraseña del entorno ConMed RFID.";
        SubmitButton.Content = "Entrar";
        UsernameLabel.Visibility = Visibility.Collapsed;
        UsernameTextBox.Visibility = Visibility.Collapsed;
        RoleLabel.Visibility = Visibility.Collapsed;
        RoleCombo.Visibility = Visibility.Collapsed;
    }

    private async void Submit_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            SetStatus(string.Empty);

            if (_isBootstrap)
            {
                await RegisterBootstrapAsync();
                return;
            }

            var user = await _auth.LoginAsync(EmailTextBox.Text, PasswordBox.Password);
            AppSession.Set(user);
            DialogResult = true;
            Close();
        }
        catch (Exception ex)
        {
            SetStatus(ex.Message);
        }
    }

    private async Task RegisterBootstrapAsync()
    {
        await _auth.RegisterFirstAdminAsync(new RegisterUserInput(
            UsernameTextBox.Text,
            EmailTextBox.Text,
            PasswordBox.Password,
            UserRoles.Admin));

        var user = await _auth.LoginAsync(EmailTextBox.Text, PasswordBox.Password);
        AppSession.Set(user);
        DialogResult = true;
        Close();
    }

    private void SetStatus(string message)
    {
        StatusTextBlock.Text = message;
        StatusTextBlock.Foreground = string.IsNullOrWhiteSpace(message)
            ? Brushes.Transparent
            : Brushes.DarkRed;
    }
}
