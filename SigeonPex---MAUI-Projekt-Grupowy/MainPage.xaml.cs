using System.Collections.ObjectModel;
using System.Net.WebSockets;
using SigeonPex___MAUI_Projekt_Grupowy.Services;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public record RuleRow(string Symbol, string Text);

public partial class MainPage : ContentPage
{
    private const string DefaultServer = "http://localhost:8080";

    private readonly ObservableCollection<RuleRow> _mainRules = new();
    private readonly ObservableCollection<RuleRow> _sandboxRules = new();
    private GameClient? _client;
    private CancellationTokenSource? _wordleCts;

    public MainPage()
    {
        InitializeComponent();
        BindableLayout.SetItemsSource(MainRules, _mainRules);
        BindableLayout.SetItemsSource(SandboxRules, _sandboxRules);
        ServerEntry.Text = Preferences.Default.Get("server", DefaultServer);
        RoomEntry.Text = Preferences.Default.Get("room", "");
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _wordleCts = new CancellationTokenSource();
        _ = WordleLoopAsync(_wordleCts.Token);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _wordleCts?.Cancel();
    }

    private async void OnConnectClicked(object? sender, EventArgs e)
    {
        var room = RoomEntry.Text?.Trim().ToLowerInvariant() ?? "";
        if (!HasServer() || room.Length == 0)
        {
            await DisplayAlert("Brakuje danych", "Podaj adres serwera i kod pokoju.", "OK");
            return;
        }

        Preferences.Default.Set("server", ServerEntry.Text!.Trim());
        Preferences.Default.Set("room", room);

        ConnectButton.IsEnabled = false;
        StatusLabel.Text = "Łączenie…";
        try
        {
            var client = GetClient();
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await client.ConnectAsync(room, timeout.Token);
            StatusLabel.Text = $"Połączono z pokojem „{room}”";
            SetMainButton.IsEnabled = true;
        }
        catch (Exception ex) when (ex is WebSocketException or HttpRequestException or UriFormatException or OperationCanceledException)
        {
            StatusLabel.Text = $"Nie udało się połączyć: {ex.Message}";
        }
        finally
        {
            ConnectButton.IsEnabled = true;
        }
    }

    private async void OnSetMainClicked(object? sender, EventArgs e)
    {
        try
        {
            await RequireClient().SetMainAsync(MainEditor.Text ?? "", CancellationToken.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or WebSocketException)
        {
            await DisplayAlert("Nie zapisano", ex.Message, "OK");
        }
    }

    private async void OnSandboxCheckClicked(object? sender, EventArgs e)
    {
        if (!HasServer())
        {
            await DisplayAlert("Brakuje adresu", "Podaj adres serwera.", "OK");
            return;
        }

        try
        {
            var result = await GetClient().CheckAsync(SandboxEntry.Text ?? "", CancellationToken.None);
            FillRules(_sandboxRules, result);
        }
        catch (HttpRequestException ex)
        {
            await DisplayAlert("Brak odpowiedzi serwera", ex.Message, "OK");
        }
    }

    private async void OnSandboxPromoteClicked(object? sender, EventArgs e)
    {
        try
        {
            await RequireClient().SetMainAsync(SandboxEntry.Text ?? "", CancellationToken.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or WebSocketException)
        {
            await DisplayAlert("Nie zastąpiono", ex.Message, "OK");
        }
    }

    private void ApplyState(StateMessage state)
    {
        if (!MainEditor.IsFocused)
        {
            MainEditor.Text = state.Password;
        }

        FillRules(_mainRules, state.Check);
        MainVerdict.Text = state.Check.Valid
            ? "Hasło główne spełnia wszystkie reguły."
            : "Kolejne reguły pojawią się, gdy spełnicie te wyżej.";
    }

    private void OnDisconnected()
    {
        SetMainButton.IsEnabled = false;
        StatusLabel.Text = "Rozłączono z pokojem";
    }

    private async Task WordleLoopAsync(CancellationToken ct)
    {
        try
        {
            while (true)
            {
                if (!HasServer())
                {
                    WordleLabel.Text = "Wordle: podaj adres serwera";
                    await Task.Delay(TimeSpan.FromSeconds(2), ct);
                    continue;
                }

                WordleInfo info;
                try
                {
                    info = await GetClient().GetWordleAsync(ct);
                }
                catch (Exception) when (!ct.IsCancellationRequested)
                {
                    WordleLabel.Text = "Wordle: brak połączenia";
                    await Task.Delay(TimeSpan.FromSeconds(3), ct);
                    continue;
                }

                for (var left = info.SecondsLeft; left >= 0; left--)
                {
                    WordleLabel.Text = $"Wordle: {info.Answer.ToUpperInvariant()}";
                    WordleTimerLabel.Text = $"Nowe słowo za {left / 60}:{left % 60:00}";
                    await Task.Delay(TimeSpan.FromSeconds(1), ct);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }

    private bool HasServer() => !string.IsNullOrWhiteSpace(ServerEntry.Text);

    private GameClient GetClient()
    {
        var server = ServerEntry.Text!.Trim().TrimEnd('/');
        if (_client is null || _client.BaseUrl != server)
        {
            _client?.Dispose();
            _client = new GameClient(server);
            _client.StateReceived += ApplyState;
            _client.Disconnected += OnDisconnected;
        }

        return _client;
    }

    private GameClient RequireClient()
    {
        if (_client is not { IsConnected: true })
        {
            throw new InvalidOperationException("Najpierw połącz się z pokojem.");
        }

        return _client;
    }

    private static void FillRules(ObservableCollection<RuleRow> rows, CheckResponse check)
    {
        rows.Clear();
        foreach (var rule in check.Rules)
        {
            rows.Add(new RuleRow(rule.Passed ? "✓" : "✗", rule.Text));
        }
    }
}
