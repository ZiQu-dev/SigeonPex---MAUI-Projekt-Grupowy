using Microsoft.Maui.Controls.Shapes;
using SigeonPex___MAUI_Projekt_Grupowy.Services;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public sealed class WordleBoard
{
    public const int Attempts = 6;
    public const int WordLength = 5;

    private static readonly Color CorrectColor = Color.FromArgb("#6AAA64");
    private static readonly Color PresentColor = Color.FromArgb("#C9B458");
    private static readonly Color AbsentColor = Color.FromArgb("#787C7E");

    private readonly Border[,] _tiles = new Border[Attempts, WordLength];
    private readonly Label[,] _letters = new Label[Attempts, WordLength];
    private readonly Dictionary<string, Button> _keys = new();

    public WordleBoard(ContentView boardHost, VerticalStackLayout keyboardHost, Action<string> onKey)
    {
        boardHost.Content = BuildGrid();
        BuildKeyboard(keyboardHost, onKey);
    }

    public void Render(IReadOnlyList<GuessResult> guesses, string draft)
    {
        var typed = draft.ToUpperInvariant();
        var text = Application.Current?.RequestedTheme == AppTheme.Dark ? Colors.White : Colors.Black;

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
                else if (row == guesses.Count && col < typed.Length)
                {
                    letter.Text = typed[col].ToString();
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

        var best = new Dictionary<char, string>();
        foreach (var guess in guesses)
        {
            foreach (var (ch, mark) in guess.Word.Zip(guess.Marks))
            {
                if (!best.TryGetValue(ch, out var current) || Rank(mark) > Rank(current))
                {
                    best[ch] = mark;
                }
            }
        }

        foreach (var (value, button) in _keys)
        {
            var mark = value.Length == 1 && best.TryGetValue(value[0], out var known) ? known : null;
            if (mark is null)
            {
                button.ClearValue(VisualElement.BackgroundColorProperty);
                button.ClearValue(Button.TextColorProperty);
            }
            else
            {
                button.BackgroundColor = ColorFor(mark);
                button.TextColor = Colors.White;
            }
        }
    }

    public void SetKeysEnabled(bool enabled)
    {
        foreach (var button in _keys.Values)
        {
            button.IsEnabled = enabled;
        }
    }

    private Grid BuildGrid()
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

        return grid;
    }

    private void BuildKeyboard(VerticalStackLayout host, Action<string> onKey)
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
                button.Clicked += (_, _) => onKey(value);
                _keys[value] = button;
                grid.Add(button, col);
            }

            host.Add(grid);
        }
    }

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
}
