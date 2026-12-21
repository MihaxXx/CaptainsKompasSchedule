using System.Net.Http.Headers;
using CaptainsKompasSchedule.Services;
using Microsoft.Extensions.Logging;

namespace CaptainsKompasSchedule;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        MauiAppBuilder builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

#if ANDROID
        Microsoft.Maui.Handlers.EntryHandler.Mapper.AppendToMapping("NoUnderline", (handler, _) =>
        {
            handler.PlatformView.Background = null;
            handler.PlatformView.SetPadding(0, 0, 0, 0);
        });
#endif

        builder.Services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler { UseCookies = false, AllowAutoRedirect = false })
        {
            BaseAddress = new Uri("https://captains-kompas.ru"),
            Timeout = TimeSpan.FromSeconds(30),
            DefaultRequestHeaders = { UserAgent = { new ProductInfoHeaderValue("CaptainsKompasSchedule", "1.0") } }
        });
        builder.Services.AddSingleton<SupabaseAuth>();
        builder.Services.AddSingleton<KompasApi>();
        builder.Services.AddSingleton<ScheduleStore>();
        builder.Services.AddSingleton<ScheduleSyncService>();
        builder.Services.AddSingleton<GroupSelection>();
        builder.Services.AddSingleton<AppSettings>();
        builder.Services.AddSingleton<ResourceCatalog>();
        builder.Services.AddSingleton<ScheduleRefresher>();
#if ANDROID
        builder.Services.AddSingleton<ICalendarSync, AndroidCalendarSync>();
        builder.Services.AddSingleton<IBackgroundSync, AndroidBackgroundSync>();
#elif IOS
        builder.Services.AddSingleton<ICalendarSync, IosCalendarSync>();
        builder.Services.AddSingleton<IBackgroundSync, UnsupportedBackgroundSync>();
#else
        builder.Services.AddSingleton<ICalendarSync, UnsupportedCalendarSync>();
        builder.Services.AddSingleton<IBackgroundSync, UnsupportedBackgroundSync>();
#endif
        builder.Services.AddTransient<MainPage>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<SettingsPage>();
        builder.Services.AddTransient<ResourcePage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
