using Android.App;
using Android.Content.PM;
using Android.Content.Res;
using Android.OS;
using AndroidX.Core.View;

namespace CaptainsKompasSchedule;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        StyleNavigationBar();
    }

    public override void OnConfigurationChanged(Configuration newConfig)
    {
        base.OnConfigurationChanged(newConfig);
        StyleNavigationBar();
    }

    /// <summary>
    /// Lets the page colour show through the system navigation bar and picks dark or light button icons to
    /// match, instead of the translucent dark scrim some devices draw behind a transparent bar.
    /// </summary>
    private void StyleNavigationBar()
    {
        bool dark = (Resources!.Configuration!.UiMode & UiMode.NightMask) == UiMode.NightYes;
        WindowCompat.GetInsetsController(Window!, Window!.DecorView)!.AppearanceLightNavigationBars = !dark;
        if (OperatingSystem.IsAndroidVersionAtLeast(29))
        {
            Window.NavigationBarContrastEnforced = false;
        }
    }
}
