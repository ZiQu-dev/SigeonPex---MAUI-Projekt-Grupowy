using System.Collections.ObjectModel;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Maui;
using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Dispatching;
using Microsoft.Maui.Graphics;
using SigeonPex___MAUI_Projekt_Grupowy.Services;
using SigeonPex___MAUI_Projekt_Grupowy.ViewModels;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public record RuleRow(string Symbol, string Text);

public partial class MainPage : ContentPage
{
    private const int Attempts = 6;
    private const int WordLength = 5;
    private static readonly TimeSpan TypingHold = TimeSpan.FromSeconds(2.5);
    private static readonly TimeSpan TypingEvery = TimeSpan.FromSeconds(1.5);

    private static readonly Color CorrectColor = Color.FromArgb("#6AAA64");
    private static readonly Color PresentColor = Color.FromArgb("#C9B458");
    private static readonly Color AbsentColor = Color.FromArgb("#787C7E");

    private readonly GameClient _game;
    private readonly MainViewModel _vm = new();
    private readonly ObservableCollection<RuleRow> _mainRules = new();
    private readonly ObservableCollection<RuleRow> _sandboxRules = new();
    private readonly Border[,] _tiles = new Border[Attempts, WordLength];
    private readonly Label[,] _letters = new Label[Attempts, WordLength];
    private readonly Dictionary<string, Button> _keys = new();
    private IDispatcherTimer? _timer;
    private WordleView? _wordle;
    private DateTime _wordleAt;
    private DateTime _typingWordleUntil;
    private DateTime _typingPasswordUntil;
    private DateTime _lastTypingSent;
    private bool _applyingRemote;
    private int _ruleTotal = 46;
    private readonly string _room;
    private readonly DateTime _startedAt = DateTime.UtcNow;
    private int _count = 1;

    public MainPage(GameClient game, string room)
    {
        InitializeComponent();
        _game = game;
        _room = room;
        BindingContext = _vm;
        ToolbarItems.Add(new ToolbarItem
        {
            Text = "⚙",
            Order = ToolbarItemOrder.Primary,
            Priority = 0,
            Command = new Command(async () => await Navigation.PushAsync(new SettingsPage())),
        });
        BindableLayout.SetItemsSource(MainRules, _mainRules);
        BindableLayout.SetItemsSource(SandboxRules, _sandboxRules);
        BuildBoard();
        BuildKeyboard();
        RenderWordle();
        UpdateEnabled();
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
        await _vm.RunAsync(async () =>
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await _game.ConnectAsync(_room, timeout.Token);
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
                if (message.Check is not null)
                {
                    ShowMainCheck(message.Check);
                }

                if (message.Wordle is not null)
                {
                    ApplyWordle(message.Wordle);
                }

                break;
            case "password":
                ApplyPassword(message.Password ?? "");
                if (message.Check is not null)
                {
                    ShowMainCheck(message.Check);
                }

                break;
            case "check":
                if (message.Check is not null)
                {
                    ShowMainCheck(message.Check);
                }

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
                SaveCache(password, result);
                FillRules(_sandboxRules, result);
                SandboxSource.Text = "Wynik z serwera.";
            }
            catch (HttpRequestException) when (LoadCache(password) is { } cached)
            {
                FillRules(_sandboxRules, cached);
                SandboxSource.Text = "Brak sieci: wynik z pamięci tego urządzenia.";
            }
        });
    }

    private void OnKey(string value)
    {
        if (value == "ENTER")
        {
            _ = SubmitGuessAsync();
            return;
        }

        var current = WordleInput.Text ?? "";
        if (value == "BACK")
        {
            if (current.Length > 0)
            {
                WordleInput.Text = current[..^1];
            }
        }
        else if (current.Length < WordLength)
        {
            WordleInput.Text = current + value;
        }
    }

    private async Task SubmitGuessAsync()
    {
        if (!_game.IsConnected)
        {
            WordleStatusLabel.Text = "Najpierw połącz się z pokojem.";
            return;
        }

        if (WordleInput.Text?.Length != WordLength)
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
        if (WordleInput.Text == text)
        {
            return;
        }

        WithRemote(() => WordleInput.Text = text);
        RenderWordle();
    }

    private void ApplyWordle(WordleView view)
    {
        _wordle = view;
        _wordleAt = DateTime.UtcNow;
        ScheduleLabel.Text = BuildSchedule(view.SecondsLeft);
        ApplyDraft(view.Draft);
        RenderWordle();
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
        try
        {
            if (_game.IsConnected)
            {
                await _game.RequestSyncAsync(CancellationToken.None);
            }
            else
            {
                await ConnectRoomAsync();
            }
        }
        catch (Exception ex)
        {
            _vm.StatusText = MainViewModel.Describe(ex);
        }
        finally
        {
            Refresher.IsRefreshing = false;
        }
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

    private static string CacheKey(string password) =>
        "check:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));

    private static void SaveCache(string password, CheckResponse result) =>
        Preferences.Default.Set(CacheKey(password), JsonSerializer.Serialize(result));

    private static CheckResponse? LoadCache(string password)
    {
        var raw = Preferences.Default.Get(CacheKey(password), "");
        return raw.Length == 0 ? null : JsonSerializer.Deserialize<CheckResponse>(raw);
    }

    private void BuildBoard()
    {
        var grid = new Grid { RowSpacing = 6, ColumnSpacing = 6 };
        for (var col = 0; col < WordLength; col++)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Auto));
        }

        for (var row = 0; row < Attempts; row++)
        {
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var col = 0; col < WordLength; col++)
            {
                var letter = new Label
                {
                    FontAttributes = FontAttributes.Bold,
                    FontSize = 22,
                    HorizontalTextAlignment = TextAlignment.Center,
                    VerticalTextAlignment = TextAlignment.Center,
                };
                var tile = new Border
                {
                    StrokeThickness = 2,
                    StrokeShape = new RoundRectangle { CornerRadius = 4 },
                    Stroke = Colors.Gray,
                    WidthRequest = 52,
                    HeightRequest = 52,
                    Content = letter,
                };
                _letters[row, col] = letter;
                _tiles[row, col] = tile;
                grid.Add(tile, col, row);
            }
        }

        BoardHost.Content = grid;
    }

    private void BuildKeyboard()
    {
        string[] rows = ["QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM"];
        for (var i = 0; i < rows.Length; i++)
        {
            var keys = rows[i]
                .Select(ch => (Label: ch.ToString(), Value: ch.ToString().ToLowerInvariant(), Span: 1.0))
                .ToList();
            if (i == rows.Length - 1)
            {
                keys.Insert(0, ("Zgadnij", "ENTER", 1.8));
                keys.Add(("⌫", "BACK", 1.2));
            }

            var grid = new Grid { ColumnSpacing = 4 };
            foreach (var key in keys)
            {
                grid.ColumnDefinitions.Add(new ColumnDefinition(new GridLength(key.Span, GridUnitType.Star)));
            }

            for (var col = 0; col < keys.Count; col++)
            {
                var key = keys[col];
                var button = new Button
                {
                    Text = key.Label,
                    FontSize = 13,
                    Padding = new Thickness(0),
                    HeightRequest = 44,
                    CornerRadius = 6,
                    IsEnabled = false,
                };
                var value = key.Value;
                button.Clicked += (_, _) => OnKey(value);
                _keys[value] = button;
                grid.Add(button, col);
            }

            KeyboardHost.Add(grid);
        }
    }

    private void RenderWordle()
    {
        var guesses = _wordle?.Guesses ?? new List<GuessResult>();
        var draft = (WordleInput.Text ?? "").ToUpperInvariant();
        var best = new Dictionary<char, string>();
        var text = TextColorForTheme();

        for (var row = 0; row < Attempts; row++)
        {
            for (var col = 0; col < WordLength; col++)
            {
                var letter = _letters[row, col];
                var tile = _tiles[row, col];
                letter.TextColor = text;
                if (row < guesses.Count)
                {
                    var guess = guesses[row];
                    var color = ColorFor(guess.Marks[col]);
                    letter.Text = guess.Word[col].ToString().ToUpperInvariant();
                    letter.TextColor = Colors.White;
                    tile.BackgroundColor = color;
                    tile.Stroke = color;
                }
                else if (row == guesses.Count && col < draft.Length)
                {
                    letter.Text = draft[col].ToString();
                    tile.BackgroundColor = Colors.Transparent;
                    tile.Stroke = Colors.DimGray;
                }
                else
                {
                    letter.Text = "";
                    tile.BackgroundColor = Colors.Transparent;
                    tile.Stroke = Colors.Gray;
                }
            }
        }

        foreach (var guess in guesses)
        {
            for (var i = 0; i < guess.Word.Length; i++)
            {
                var ch = guess.Word[i];
                var mark = guess.Marks[i];
                if (!best.TryGetValue(ch, out var current) || Rank(mark) > Rank(current))
                {
                    best[ch] = mark;
                }
            }
        }

        foreach (var (value, button) in _keys)
        {
            if (value.Length == 1 && best.TryGetValue(value[0], out var mark))
            {
                button.BackgroundColor = ColorFor(mark);
                button.TextColor = Colors.White;
            }
            else
            {
                button.BackgroundColor = null;
                button.TextColor = text;
            }
        }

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
        var open = connected && _wordle is { Solved: false, Failed: false } or null;
        MainEditor.IsEnabled = connected;
        PromoteButton.IsEnabled = connected;
        WordleInput.IsEnabled = open;
        foreach (var key in _keys.Values)
        {
            key.IsEnabled = open;
        }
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
        new((text ?? "").ToLowerInvariant().Where(ch => ch is >= 'a' and <= 'z').Take(WordLength).ToArray());

    private static Color ColorFor(string mark) => mark switch
    {
        "correct" => CorrectColor,
        "present" => PresentColor,
        _ => AbsentColor,
    };

    private static int Rank(string mark) => mark switch
    {
        "correct" => 3,
        "present" => 2,
        _ => 1,
    };

    private static Color TextColorForTheme() =>
        Application.Current?.RequestedTheme == AppTheme.Dark ? Colors.White : Colors.Black;
}
