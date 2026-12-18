using SigeonPex___MAUI_Projekt_Grupowy.Services;
using SigeonPex___MAUI_Projekt_Grupowy.ViewModels;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public partial class MultiplayerPage : ContentPage
{
    private readonly GameClient _game;
    private string? _hostCode;
    private bool _leaving;

    public MultiplayerPage(GameClient game)
    {
        InitializeComponent();
        _game = game;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _leaving = false;
        _game.Received += OnReceived;
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _game.Received -= OnReceived;
        if (!_leaving && _hostCode is not null)
        {
            _game.Disconnect();
            _hostCode = null;
        }
    }

    private async void OnCreateClicked(object? sender, EventArgs e)
    {
        var code = AppSettings.NewRoomCode();
        _hostCode = code;
        AddressLabel.Text = $"Adres IP: {AppSettings.LanAddress()}";
        RoomInfo.IsVisible = true;
        RoomCodeLabel.Text = $"Kod pokoju: {code}";
        WaitLabel.Text = "Łączenie z serwerem…";
        CreateButton.IsEnabled = false;
        ErrorLabel.Text = "";

        _game.UseServer(AppSettings.Server);
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _game.ConnectAsync(code, timeout.Token);
            WaitLabel.Text = "Czekam na drugiego gracza…";
        }
        catch (Exception ex)
        {
            WaitLabel.Text = MainViewModel.Describe(ex);
            CreateButton.IsEnabled = true;
            _hostCode = null;
        }
    }

    private void OnReceived(ServerMessage message)
    {
        if (message.Type == "presence" && _hostCode is not null && (message.Count ?? 0) >= 2)
        {
            _ = StartGameAsync(_hostCode);
        }
    }

    private async void OnJoinClicked(object? sender, EventArgs e)
    {
        var host = IpEntry.Text?.Trim() ?? "";
        var code = JoinCodeEntry.Text?.Trim().ToLowerInvariant() ?? "";
        if (host.Length == 0 || code.Length == 0)
        {
            ErrorLabel.Text = "Podaj adres IP i kod pokoju.";
            return;
        }

        AppSettings.SaveServer(AppSettings.ServerFromHost(host));
        await StartGameAsync(code);
    }

    private async Task StartGameAsync(string code)
    {
        if (_leaving)
        {
            return;
        }

        _leaving = true;
        _hostCode = null;
        await Navigation.PushAsync(new MainPage(_game, code));
        Navigation.RemovePage(this);
    }
}
