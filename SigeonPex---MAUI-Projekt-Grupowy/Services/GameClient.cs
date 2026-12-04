using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;

namespace SigeonPex___MAUI_Projekt_Grupowy.Services;

public record RuleResult(string Text, bool Passed);

public record CheckResponse(bool Valid, List<RuleResult> Rules);

public record WordleInfo(string Answer, int SecondsLeft);

public record StateMessage(string Type, string Password, CheckResponse Check);

public sealed class GameClient : IDisposable
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        PropertyNameCaseInsensitive = true,
    };

    private readonly HttpClient _http;
    private readonly Uri _baseUri;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private ClientWebSocket? _ws;

    public GameClient(string baseUrl)
    {
        BaseUrl = baseUrl.Trim().TrimEnd('/');
        _baseUri = new Uri(BaseUrl + "/");
        _http = new HttpClient { BaseAddress = _baseUri, Timeout = TimeSpan.FromSeconds(10) };
    }

    public string BaseUrl { get; }

    public bool IsConnected => _ws?.State == WebSocketState.Open;

    public event Action<StateMessage>? StateReceived;

    public event Action? Disconnected;

    public async Task<WordleInfo> GetWordleAsync(CancellationToken ct)
    {
        return await _http.GetFromJsonAsync<WordleInfo>("wordle", Json, ct)
            ?? throw new InvalidDataException("empty /wordle response");
    }

    public async Task<CheckResponse> CheckAsync(string password, CancellationToken ct)
    {
        using var response = await _http.PostAsJsonAsync("check", new { password }, Json, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CheckResponse>(Json, ct)
            ?? throw new InvalidDataException("empty /check response");
    }

    public async Task ConnectAsync(string room, CancellationToken ct)
    {
        DisposeSocket();
        var scheme = _baseUri.Scheme == "https" ? "wss" : "ws";
        var uri = new Uri($"{scheme}://{_baseUri.Authority}{_baseUri.AbsolutePath}rooms/{Uri.EscapeDataString(room)}/ws");

        var ws = new ClientWebSocket();
        await ws.ConnectAsync(uri, ct);
        _ws = ws;
        _ = ReceiveLoopAsync(ws);
    }

    public async Task SetMainAsync(string password, CancellationToken ct)
    {
        var ws = _ws;
        if (ws is not { State: WebSocketState.Open })
        {
            throw new InvalidOperationException("Brak połączenia z pokojem.");
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { type = "set", password }, Json);
        await _sendLock.WaitAsync(ct);
        try
        {
            await ws.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, ct);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public void Disconnect() => DisposeSocket();

    public void Dispose()
    {
        DisposeSocket();
        _http.Dispose();
        _sendLock.Dispose();
    }

    private async Task ReceiveLoopAsync(ClientWebSocket ws)
    {
        var buffer = new byte[8192];
        try
        {
            while (ws.State == WebSocketState.Open)
            {
                using var message = new MemoryStream();
                WebSocketReceiveResult result;
                do
                {
                    result = await ws.ReceiveAsync(buffer, CancellationToken.None);
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }

                    message.Write(buffer, 0, result.Count);
                } while (!result.EndOfMessage);

                var state = JsonSerializer.Deserialize<StateMessage>(message.ToArray(), Json);
                if (state?.Type == "state")
                {
                    StateReceived?.Invoke(state);
                }
            }
        }
        catch (Exception ex) when (ex is WebSocketException or ObjectDisposedException or JsonException)
        {
        }
        finally
        {
            if (ws == _ws)
            {
                _ws = null;
                Disconnected?.Invoke();
            }
        }
    }

    private void DisposeSocket()
    {
        _ws?.Dispose();
        _ws = null;
    }
}
