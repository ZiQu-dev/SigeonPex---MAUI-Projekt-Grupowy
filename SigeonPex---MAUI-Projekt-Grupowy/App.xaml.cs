using Microsoft.Extensions.DependencyInjection;
using Microsoft.Maui;
using SigeonPex___MAUI_Projekt_Grupowy.Services;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var services = IPlatformApplication.Current!.Services;
        var nav = new NavigationPage(services.GetRequiredService<HomePage>());
        services.GetRequiredService<GameClient>().Disconnected += () => OnConnectionLost(nav);
        return new Window(nav);
    }

    private static async void OnConnectionLost(NavigationPage nav)
    {
        if (nav.Navigation.NavigationStack.Count <= 1)
        {
            return;
        }

        await nav.CurrentPage.DisplayAlert(
            "Zerwano połączenie",
            "Połączenie z pokojem zostało zerwane. Wracasz do strony głównej.",
            "OK");
        await nav.PopToRootAsync();
    }
}
