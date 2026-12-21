using CaptainsKompasSchedule.Services;

namespace CaptainsKompasSchedule;

public partial class LoginPage : ContentPage
{
    private readonly SupabaseAuth auth;

    public LoginPage(SupabaseAuth auth)
    {
        this.auth = auth;
        InitializeComponent();
        EmailEntry.HandlerChanged += (_, _) => MarkForAutofill(EmailEntry, isPassword: false);
        PasswordEntry.HandlerChanged += (_, _) => MarkForAutofill(PasswordEntry, isPassword: true);
    }

    private static void MarkForAutofill(Entry entry, bool isPassword)
    {
#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(26) && entry.Handler?.PlatformView is Android.Views.View view)
        {
            view.ImportantForAutofill = Android.Views.ImportantForAutofill.Yes;
            view.SetAutofillHints(isPassword ? Android.Views.View.AutofillHintPassword : Android.Views.View.AutofillHintEmailAddress);
        }
#elif IOS
        if (entry.Handler?.PlatformView is UIKit.UITextField field)
        {
            field.TextContentType = isPassword ? UIKit.UITextContentType.Password : UIKit.UITextContentType.Username;
        }
#endif
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        SetDarkStatusBarIcons(true);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        SetDarkStatusBarIcons(false);
    }

    private static void SetDarkStatusBarIcons(bool dark)
    {
#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(30)
            && Platform.CurrentActivity?.Window?.InsetsController is { } controller)
        {
            const Android.Views.WindowInsetsControllerAppearance LightStatusBars =
                Android.Views.WindowInsetsControllerAppearance.LightStatusBars;
            controller.SetSystemBarsAppearance(dark ? (int)LightStatusBars : 0, (int)LightStatusBars);
        }
#endif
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
