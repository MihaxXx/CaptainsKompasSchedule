using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

public partial class LoginPage : ContentPage
{
    private readonly SupabaseAuth auth;

    public LoginPage(SupabaseAuth auth)
    {
        this.auth = auth;
        InitializeComponent();
    }

    private void OnSignInClicked(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(SignInAsync);
    }

    private void OnPasswordCompleted(object? sender, EventArgs e)
    {
        _ = this.RunSafelyAsync(SignInAsync);
    }

    private async Task SignInAsync()
    {
        string email = EmailEntry.Text?.Trim() ?? "";
        string password = PasswordEntry.Text ?? "";
        if (email.Length == 0 || password.Length == 0)
        {
            ShowError("Введите почту и пароль");
            return;
        }

        SignInButton.IsEnabled = false;
        try
        {
            await auth.SignInAsync(email, password);
            PasswordEntry.Text = "";
            await Navigation.PopAsync();
        }
        catch (AuthRequiredException exception)
        {
            ShowError(exception.Message);
        }
        catch (HttpRequestException)
        {
            ShowError("Нет соединения с сайтом");
        }
        finally
        {
            SignInButton.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}
