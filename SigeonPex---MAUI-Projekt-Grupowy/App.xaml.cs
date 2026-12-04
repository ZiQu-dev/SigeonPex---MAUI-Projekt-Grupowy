using Microsoft.Extensions.DependencyInjection;

namespace SigeonPex___MAUI_Projekt_Grupowy;

public partial class App : Application
{
    public App()
    {
        InitializeComponent();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell());
    }
}