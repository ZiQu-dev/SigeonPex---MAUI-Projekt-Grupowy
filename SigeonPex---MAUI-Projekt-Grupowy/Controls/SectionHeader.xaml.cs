namespace SigeonPex___MAUI_Projekt_Grupowy.Controls;

public partial class SectionHeader : ContentView
{
    public static readonly BindableProperty TitleProperty = BindableProperty.Create(
        nameof(Title), typeof(string), typeof(SectionHeader), string.Empty,
        propertyChanged: (b, _, n) => ((SectionHeader)b).TitleLabel.Text = (string)n);

    public static readonly BindableProperty IconSourceProperty = BindableProperty.Create(
        nameof(IconSource), typeof(ImageSource), typeof(SectionHeader), null,
        propertyChanged: (b, _, n) => ((SectionHeader)b).Icon.Source = (ImageSource?)n);

    public SectionHeader()
    {
        InitializeComponent();
    }

    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    public ImageSource? IconSource
    {
        get => (ImageSource?)GetValue(IconSourceProperty);
        set => SetValue(IconSourceProperty, value);
    }
}
