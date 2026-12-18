using System.Collections.ObjectModel;
using System.Net.WebSockets;
using SigeonPex___MAUI_Projekt_Grupowy.Services;
using SigeonPex___MAUI_Projekt_Grupowy.ViewModels;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public record RuleRow(string Symbol, string Text);

public partial class MainPage : ContentPage
{
    private static readonly TimeSpan TypingHold = TimeSpan.FromSeconds(2.5);
    private static readonly TimeSpan TypingEvery = TimeSpan.FromSeconds(1.5);

    private readonly GameClient _game;
    private readonly string _room;
    private readonly MainViewModel _vm = new();
    private readonly ObservableCollection<RuleRow> _mainRules = new();
    private readonly ObservableCollection<RuleRow> _sandboxRules = new();
    private readonly WordleBoard _board;
    private readonly DateTime _startedAt = DateTime.UtcNow;
    private IDispatcherTimer? _timer;
    private WordleView? _wordle;
    private DateTime _wordleAt;
    private DateTime _typingWordleUntil;
    private DateTime _typingPasswordUntil;
    private DateTime _lastTypingSent;
    private bool _applyingRemote;
    private int _ruleTotal = 46;
    private int _count = 1;

    public MainPage(GameClient game, string room)
    {
        InitializeComponent();
        _game = game;
        _room = room;
        BindingContext = _vm;
        _board = new WordleBoard(BoardHost, KeyboardHost, OnKey);

        var settings = new ToolbarItem
        {
            Text = "Ustawienia",
            IconImageSource = "ion_settings_outline.png",
            Order = ToolbarItemOrder.Primary,
            Priority = 0,
        };
        settings.Clicked += async (_, _) => await Navigation.PushAsync(new SettingsPage());
        ToolbarItems.Add(settings);

        BindableLayout.SetItemsSource(MainRules, _mainRules);
        BindableLayout.SetItemsSource(SandboxRules, _sandboxRules);
        RenderWordle();
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        _game.Received += OnReceived;
        _game.Disconnected += OnDisconnected;
        _ = LoadRuleTotalAsync();
        if (_game.IsConnected && _game.Room == _room)
        {
            _ = TrySendAsync(c => c.RequestSyncAsync(CancellationToken.None));
        }
        else
        {
            _ = ConnectRoomAsync();
        }

        if (_timer is null)
        {
            _timer = Dispatcher.CreateTimer();
            _timer.Interval = TimeSpan.FromMilliseconds(250);
            _timer.Tick += (_, _) => RefreshClock();
        }

        _timer.Start();
        UpdateStatus();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _game.Received -= OnReceived;
        _game.Disconnected -= OnDisconnected;
        _timer?.Stop();
    }

    private async Task ConnectRoomAsync()
    {
        _game.UseServer(AppSettings.Server);
        _vm.StatusText = "Łączenie…";
        await _vm.RunAsync(async () =>
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _game.ConnectAsync(_room, timeout.Token);
            _vm.StatusText = "";
        });
        UpdateStatus();
        UpdateEnabled();
    }

    private void UpdateStatus()
    {
        GameStatusLabel.Text = _game.IsConnected
            ? $"Połączono z pokojem · gracze: {_count}"
            : "Brak połączenia z pokojem";
    }

    private void OnReceived(ServerMessage message)
    {
        switch (message.Type)
        {
            case "state":
                ApplyPassword(message.Password ?? "");
                if (message.Wordle is not null)
                {
                    ApplyWordle(message.Wordle);
                }

                break;
            case "password":
                ApplyPassword(message.Password ?? "");
                break;
            case "draft":
                ApplyDraft(message.Text ?? "");
                break;
            case "typing":
                if (message.Text == "password")
                {
                    _typingPasswordUntil = DateTime.UtcNow + TypingHold;
                }
                else
                {
                    _typingWordleUntil = DateTime.UtcNow + TypingHold;
                }

                break;
            case "presence":
                _count = message.Count ?? 1;
                UpdateStatus();
                break;
            case "error":
                WordleStatusLabel.Text = message.Text ?? "";
                break;
        }

        if (message.Check is not null && message.Type is "state" or "password" or "check")
        {
            ShowMainCheck(message.Check);
        }

        UpdateEnabled();
    }

    private void OnDisconnected()
    {
        _vm.StatusText = "Rozłączono z pokojem";
        UpdateStatus();
        UpdateEnabled();
    }

    private void OnMainTextChanged(object? sender, TextChangedEventArgs e)
    {
        if (_applyingRemote)
        {
            return;
        }

        NotifyTyping("password");
        var text = MainEditor.Text ?? "";
        _ = TrySendAsync(c => c.SendPasswordAsync(text, CancellationToken.None));
    }

    private void OnWordleInputChanged(object? sender, TextChangedEventArgs e)
    {
        if (_applyingRemote)
        {
            return;
        }

        var clean = Clean(WordleInput.Text);
        if (clean != WordleInput.Text)
        {
            WithRemote(() => WordleInput.Text = clean);
        }

        RenderWordle();
        NotifyTyping("draft");
        _ = TrySendAsync(c => c.SendDraftAsync(clean, CancellationToken.None));
    }

    private void OnWordleSubmit(object? sender, EventArgs e) => _ = SubmitGuessAsync();

    private void OnSandboxPromoteClicked(object? sender, EventArgs e)
    {
        var text = SandboxEntry.Text ?? "";
        WithRemote(() => MainEditor.Text = text);
        _ = TrySendAsync(c => c.SendPasswordAsync(text, CancellationToken.None));
    }

    private async void OnSandboxCheckClicked(object? sender, EventArgs e)
    {
        if (!HasServer())
        {
            await DisplayAlert("Brakuje adresu", "Podaj adres serwera.", "OK");
            return;
        }

        _game.UseServer(AppSettings.Server);
        var password = SandboxEntry.Text ?? "";
        await _vm.RunAsync(async () =>
        {
            try
            {
                var result = await _game.CheckAsync(password, CancellationToken.None);
                AppSettings.SaveCheck(password, result);
                FillRules(_sandboxRules, result);
                SandboxSource.Text = "Wynik z serwera.";
            }
            catch (HttpRequestException) when (AppSettings.LoadCheck(password) is { } cached)
            {
                FillRules(_sandboxRules, cached);
                SandboxSource.Text = "Brak sieci: wynik z pamięci tego urządzenia.";
            }
        });
    }

    private void OnKey(string value)
    {
        var current = WordleInput.Text ?? "";
        switch (value)
        {
            case "ENTER":
                _ = SubmitGuessAsync();
                break;
            case "BACK":
                if (current.Length > 0)
                {
                    WordleInput.Text = current[..^1];
                }

                break;
            default:
                if (current.Length < WordleBoard.WordLength)
                {
                    WordleInput.Text = current + value;
                }

                break;
        }
    }

    private async Task SubmitGuessAsync()
    {
        if (!_game.IsConnected)
        {
            WordleStatusLabel.Text = "Najpierw połącz się z pokojem.";
            return;
        }

        if (WordleInput.Text?.Length != WordleBoard.WordLength)
        {
            WordleStatusLabel.Text = "Słowo musi mieć 5 liter.";
            return;
        }

        try
        {
            await _game.SendGuessAsync(CancellationToken.None);
        }
        catch (Exception ex) when (ex is InvalidOperationException or WebSocketException)
        {
            WordleStatusLabel.Text = ex.Message;
        }
    }

    private void ApplyPassword(string text)
    {
        if (MainEditor.Text == text)
        {
            return;
        }

        WithRemote(() =>
        {
            var caret = MainEditor.CursorPosition;
            MainEditor.Text = text;
            MainEditor.CursorPosition = Math.Min(caret, text.Length);
        });
    }

    private void ApplyDraft(string text)
    {
        WithRemote(() => WordleInput.Text = text);
        RenderWordle();
    }

    private void ApplyWordle(WordleView view)
    {
        _wordle = view;
        _wordleAt = DateTime.UtcNow;
        ScheduleLabel.Text = BuildSchedule(view.SecondsLeft);
        ApplyDraft(view.Draft);
        RefreshClock();
    }

    private void ShowMainCheck(CheckResponse check)
    {
        FillRules(_mainRules, check);
        var listed = check.Valid ? _ruleTotal : Math.Max(0, check.Rules.Count - 1);
        RuleBar.Progress = (double)listed / _ruleTotal;
        RuleBar.ProgressColor = ThresholdColor(RuleBar.Progress);
        NextGoalLabel.Text = check.Valid || check.Rules.Count == 0
            ? ""
            : $"Najbliższy cel: {check.Rules[^1].Text}";
        MainVerdict.Text = check.Valid
            ? "Hasło wspólne spełnia wszystkie reguły."
            : $"Spełnionych reguł: {listed} z {_ruleTotal}.";
    }

    private async Task LoadRuleTotalAsync()
    {
        if (!HasServer())
        {
            return;
        }

        try
        {
            _game.UseServer(AppSettings.Server);
            _ruleTotal = (await _game.GetStatusAsync(CancellationToken.None)).Rules;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidDataException)
        {
        }
    }

    private async void OnRefreshing(object? sender, EventArgs e)
    {
        if (_game.IsConnected)
        {
            await _vm.RunAsync(() => _game.RequestSyncAsync(CancellationToken.None));
        }
        else
        {
            await ConnectRoomAsync();
        }

        Refresher.IsRefreshing = false;
    }

    private static Color ThresholdColor(double ratio) => ratio switch
    {
        < 0.34 => Color.FromArgb("#D9534F"),
        < 0.67 => Color.FromArgb("#F0AD4E"),
        _ => Color.FromArgb("#5CB85C"),
    };

    private static string BuildSchedule(int secondsLeft)
    {
        var start = DateTime.Now.AddSeconds(secondsLeft);
        var times = Enumerable.Range(0, 6).Select(i => start.AddMinutes(5 * i).ToString("HH:mm"));
        return "Kolejne słowa o: " + string.Join(", ", times);
    }

    private void RenderWordle()
    {
        _board.Render(_wordle?.Guesses ?? [], WordleInput.Text ?? "");
        WordleStatusLabel.Text = _wordle switch
        {
            { Solved: true, Answer: not null } w => $"Rozwiązane! Słowo to {w.Answer.ToUpperInvariant()}.",
            { Failed: true, Answer: not null } w => $"Tym razem nie wyszło. Słowo to {w.Answer.ToUpperInvariant()}.",
            _ => "",
        };
        UpdateEnabled();
    }

    private void RefreshClock()
    {
        var now = DateTime.UtcNow;
        var dots = new string('.', (int)(now.Ticks / TimeSpan.TicksPerMillisecond / 400 % 4));

        GameTimerLabel.Text = "Gra trwa " + (now - _startedAt).ToString(@"mm\:ss");
        WordleTypingLabel.IsVisible = now < _typingWordleUntil;
        WordleTypingLabel.Text = "Ktoś pisze słowo" + dots;
        MainTypingLabel.IsVisible = now < _typingPasswordUntil;
        MainTypingLabel.Text = "Ktoś pisze hasło" + dots;

        if (_wordle is null)
        {
            WordleTimerLabel.Text = _game.IsConnected ? "" : "Połącz się, żeby zagrać w Wordle.";
            return;
        }

        var left = Math.Max(0, _wordle.SecondsLeft - (int)(now - _wordleAt).TotalSeconds);
        WordleTimerLabel.Text = $"Nowe słowo za {left / 60}:{left % 60:00}";
    }

    private void UpdateEnabled()
    {
        var connected = _game.IsConnected;
        var open = connected && _wordle is null or { Solved: false, Failed: false };
        MainEditor.IsEnabled = connected;
        PromoteButton.IsEnabled = connected;
        WordleInput.IsEnabled = open;
        _board.SetKeysEnabled(open);
    }

    private void NotifyTyping(string field)
    {
        if (DateTime.UtcNow - _lastTypingSent < TypingEvery)
        {
            return;
        }

        _lastTypingSent = DateTime.UtcNow;
        _ = TrySendAsync(c => c.SendTypingAsync(field, CancellationToken.None));
    }

    private async Task TrySendAsync(Func<GameClient, Task> send)
    {
        if (!_game.IsConnected)
        {
            return;
        }

        await _vm.RunAsync(() => send(_game));
    }

    private void WithRemote(Action apply)
    {
        _applyingRemote = true;
        try
        {
            apply();
        }
        finally
        {
            _applyingRemote = false;
        }
    }

    private static bool HasServer() => !string.IsNullOrWhiteSpace(AppSettings.Server);

    private static void FillRules(ObservableCollection<RuleRow> rows, CheckResponse check)
    {
        rows.Clear();
        foreach (var rule in check.Rules)
        {
            rows.Add(new RuleRow(rule.Passed ? "✓" : "✗", rule.Text));
        }
    }

    private static string Clean(string? text) =>
        new((text ?? "").ToLowerInvariant().Where(ch => ch is >= 'a' and <= 'z').Take(WordleBoard.WordLength).ToArray());
}
