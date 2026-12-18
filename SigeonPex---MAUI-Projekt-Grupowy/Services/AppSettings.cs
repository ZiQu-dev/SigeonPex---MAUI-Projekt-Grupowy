using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SigeonPex___MAUI_Projekt_Grupowy.Services;

public static class AppSettings
{
    public const string DefaultServer = "http://localhost:8080";

    public static string Server => Preferences.Default.Get("server", DefaultServer);

    public static void SaveServer(string server) =>
        Preferences.Default.Set("server", server.Trim().TrimEnd('/'));

    public static void ClearResults()
    {
        var server = Server;
        Preferences.Default.Clear();
        SaveServer(server);
    }

    public static void SaveCheck(string password, CheckResponse result) =>
        Preferences.Default.Set(CheckKey(password), JsonSerializer.Serialize(result));

    public static CheckResponse? LoadCheck(string password)
    {
        var raw = Preferences.Default.Get(CheckKey(password), "");
        return raw.Length == 0 ? null : JsonSerializer.Deserialize<CheckResponse>(raw);
    }

    public static string NewRoomCode() => Guid.NewGuid().ToString("N")[..8];

    public static string NewSoloRoom() => "solo-" + NewRoomCode();

    public static string ServerFromHost(string host)
    {
        var value = host.Trim();
        if (value.StartsWith("http", StringComparison.OrdinalIgnoreCase))
        {
            return value;
        }

        return value.Contains(':') ? "http://" + value : "http://" + value + ":8080";
    }

    private static string CheckKey(string password) =>
        "check:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(password)));

    public static string LanAddress()
    {
        var port = Uri.TryCreate(Server, UriKind.Absolute, out var uri) ? uri.Port : 8080;
        var ip = NetworkInterface.GetAllNetworkInterfaces()
            .Where(n => n.OperationalStatus == OperationalStatus.Up && n.NetworkInterfaceType != NetworkInterfaceType.Loopback)
            .SelectMany(n => n.GetIPProperties().UnicastAddresses)
            .Select(a => a.Address)
            .FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(a));
        return $"{ip?.ToString() ?? "nieznany adres"}:{port}";
    }
}
