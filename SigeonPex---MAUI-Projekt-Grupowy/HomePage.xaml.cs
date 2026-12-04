using SigeonPex___MAUI_Projekt_Grupowy.Services;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public partial class HomePage : ContentPage
{
    private readonly GameClient _game;

    public HomePage(GameClient game)
    {
        InitializeComponent();
        _game = game;
    }

    private async void OnSoloClicked(object? sender, EventArgs e)
    {
        _game.Disconnect();
        await Navigation.PushAsync(new MainPage(_game, AppSettings.NewSoloRoom()));
    }

    private async void OnMultiplayerClicked(object? sender, EventArgs e) =>
        await Navigation.PushAsync(new MultiplayerPage(_game));

    private async void OnSettingsClicked(object? sender, EventArgs e) =>
        await Navigation.PushAsync(new SettingsPage());
}
