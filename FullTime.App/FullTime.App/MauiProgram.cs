using Microsoft.Extensions.Logging;
using FullTime.App.Shared.Services;
using FullTime.App.Services;
using Plugin.FirebasePushNotifications;
using Plugin.MauiMtAdmob;

namespace FullTime.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .UseFirebasePushNotifications()
            .UseMauiMTAdmob()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            });

        // Add device-specific services used by the FullTime.App.Shared project
        builder.Services.AddSingleton<IFormFactor, FormFactor>();
        builder.Services.AddScoped<IJwtStore, MauiJwtStore>();
        builder.Services.AddScoped<ILocaleProvider, MauiLocaleProvider>();
        builder.Services.AddScoped<ISlipStore, MauiSlipStore>();
        builder.Services.AddScoped<IActiveContextStore, MauiActiveContextStore>();
        builder.Services.AddScoped<IPushRegistrar, MauiPushRegistrar>();
        builder.Services.AddSingleton<IAdsRemovalService, MauiAdsRemovalService>();
        builder.Services.AddSingleton<IInterstitialAdService, MauiInterstitialAdService>();
        builder.Services.AddScoped<IMatchLeaguePreferenceStore, MauiMatchLeaguePreferenceStore>();
        builder.Services.AddScoped<ICelebratedWinStore, MauiCelebratedWinStore>();
        builder.Services.AddSingleton<MauiAppLifecycle>();
        builder.Services.AddTransient<MauiInstallReporter>();
        builder.Services.AddSingleton<IAppLifecycle>(sp => sp.GetRequiredService<MauiAppLifecycle>());
        builder.Services.AddSingleton<FullTime.App.Shared.Services.IHapticFeedback, MauiHapticFeedback>();
        builder.Services.AddScoped<AuthState>();
        builder.Services.AddScoped<BetSlipState>();
        builder.Services.AddScoped<ActiveContextState>();
        builder.Services.AddScoped<MatchLeaguePreferences>();
        builder.Services.AddScoped<MatchUpdatesClient>();
        builder.Services.AddScoped<LiveMatchCountState>();
        builder.Services.AddScoped<MatchSummaryState>();
        builder.Services.AddScoped<StandingsState>();
        builder.Services.AddScoped<MatchAlertSubscriptions>();
        builder.Services.AddTransient<ApiNetworkErrorHandler>();
        builder.Services.AddHttpClient<ApiClient>(client => client.BaseAddress = new Uri(ApiConfig.BaseUrl))
            .AddHttpMessageHandler<ApiNetworkErrorHandler>();

        builder.Services.AddMauiBlazorWebView();

#if DEBUG
        // AddBlazorWebViewDeveloperTools() draws a native floating badge over the WebView (top-right,
        // same spot as our own nav toggle) to jump into Chrome DevTools — it was eating real taps on
        // our hamburger button underneath it. Not worth it for this app; leave it off.
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
