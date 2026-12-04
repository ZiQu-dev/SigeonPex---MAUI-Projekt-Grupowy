using System.ComponentModel;
using System.Net;
using System.Net.Http;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;

namespace SigeonPex___MAUI_Projekt_Grupowy.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private bool _isBusy;
    private string _statusText = "Niepołączony";

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsBusy
    {
        get => _isBusy;
        private set => Set(ref _isBusy, value);
    }

    public string StatusText
    {
        get => _statusText;
        set => Set(ref _statusText, value);
    }

    public async Task RunAsync(Func<Task> work, string? successText = null)
    {
        IsBusy = true;
        try
        {
            await work();
            if (successText is not null)
            {
                StatusText = successText;
            }
        }
        catch (Exception ex)
        {
            StatusText = Describe(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    public static string Describe(Exception ex) => ex switch
    {
        HttpRequestException { StatusCode: HttpStatusCode.NotFound } =>
            "Serwer odpowiedział 404. Sprawdź adres API.",
        HttpRequestException =>
            "Brak połączenia z serwerem. Sprawdź sieć i adres.",
        TaskCanceledException =>
            "Serwer nie odpowiedział na czas (timeout).",
        WebSocketException =>
            "Połączenie z pokojem zostało przerwane.",
        InvalidOperationException =>
            ex.Message,
        _ =>
            $"Nieoczekiwany błąd: {ex.Message}",
    };

    private void Set<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }
}
