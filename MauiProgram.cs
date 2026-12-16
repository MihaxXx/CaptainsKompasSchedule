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
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        builder.Services.AddSingleton(_ => new HttpClient(new SocketsHttpHandler { UseCookies = false })
        {
            BaseAddress = new Uri("https://captains-kompas.ru"),
            Timeout = TimeSpan.FromSeconds(30)
        });
        builder.Services.AddSingleton<SupabaseAuth>();
        builder.Services.AddSingleton<KompasApi>();
        builder.Services.AddSingleton<ScheduleStore>();
        builder.Services.AddSingleton<ScheduleSyncService>();
        builder.Services.AddTransient<MainPage>();
        builder.Services.AddTransient<LoginPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
