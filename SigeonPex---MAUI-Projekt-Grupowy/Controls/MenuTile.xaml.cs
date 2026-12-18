namespace SigeonPex___MAUI_Projekt_Grupowy.Controls;

public partial class MenuTile : ContentView
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(
        nameof(Title), typeof(string), typeof(MenuTile), string.Empty,
        propertyChanged: (b, _, n) => ((MenuTile)b).TitleLabel.Text = (string)n);

    public static readonly BindableProperty DescriptionProperty = BindableProperty.Create(
        nameof(Description), typeof(string), typeof(MenuTile), string.Empty,
        propertyChanged: (b, _, n) => ((MenuTile)b).DescriptionLabel.Text = (string)n);

    public static readonly BindableProperty IconSourceProperty = BindableProperty.Create(
        nameof(IconSource), typeof(ImageSource), typeof(MenuTile), null,
        propertyChanged: (b, _, n) => ((MenuTile)b).Icon.Source = (ImageSource?)n);

    public MenuTile()
    {
        InitializeComponent();
    }

    public event EventHandler? Clicked;

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public string Description
    {
        get => (string)GetValue(DescriptionProperty);
        set => SetValue(DescriptionProperty, value);
    }

    public ImageSource? IconSource
    {
        get => (ImageSource?)GetValue(IconSourceProperty);
        set => SetValue(IconSourceProperty, value);
    }

    private void OnTapped(object? sender, TappedEventArgs e) =>
        Clicked?.Invoke(this, EventArgs.Empty);
}
