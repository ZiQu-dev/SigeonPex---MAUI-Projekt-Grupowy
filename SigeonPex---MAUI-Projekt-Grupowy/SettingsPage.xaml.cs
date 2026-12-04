using SigeonPex___MAUI_Projekt_Grupowy.Services;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public partial class SettingsPage : ContentPage
{
    public SettingsPage()
    {
        InitializeComponent();
        ServerEntry.Text = AppSettings.Server;
    }

    private void OnSaveClicked(object? sender, EventArgs e)
    {
        AppSettings.SaveServer(ServerEntry.Text ?? AppSettings.DefaultServer);
        SaveLabel.Text = "Zapisano.";
    }

    private void OnClearClicked(object? sender, EventArgs e)
    {
        AppSettings.ClearResults();
        SaveLabel.Text = "Wyczyszczono zapamiętane wyniki.";
    }
}
