using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SigeonPex___MAUI_Projekt_Grupowy.Services;

public record RuleResult(
    [property: JsonPropertyName("text")] string Text,
    [property: JsonPropertyName("passed")] bool Passed);

public record CheckResponse(
    [property: JsonPropertyName("valid")] bool Valid,
    [property: JsonPropertyName("rules")] List<RuleResult> Rules);

public record GuessResult(
    [property: JsonPropertyName("word")] string Word,
    [property: JsonPropertyName("marks")] List<string> Marks);

public record WordleView(
    [property: JsonPropertyName("seconds_left")] int SecondsLeft,
    [property: JsonPropertyName("max_attempts")] int MaxAttempts,
    [property: JsonPropertyName("guesses")] List<GuessResult> Guesses,
    [property: JsonPropertyName("draft")] string Draft,
    [property: JsonPropertyName("solved")] bool Solved,
    [property: JsonPropertyName("failed")] bool Failed,
    [property: JsonPropertyName("answer")] string? Answer);

public record ServerStatus(
    [property: JsonPropertyName("rules")] int Rules,
    [property: JsonPropertyName("rooms")] int Rooms,
    [property: JsonPropertyName("seconds_left")] int SecondsLeft,
    [property: JsonPropertyName("guess_words")] int GuessWords);

public record ServerMessage(
    [property: JsonPropertyName("type")] string Type,
    [property: JsonPropertyName("password")] string? Password,
    [property: JsonPropertyName("check")] CheckResponse? Check,
    [property: JsonPropertyName("wordle")] WordleView? Wordle,
    [property: JsonPropertyName("text")] string? Text,
    [property: JsonPropertyName("count")] int? Count);

public sealed class GameClient
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    private readonly HttpClient _http;
    private readonly SemaphoreSlim _sendLock = new(1, 1);
    private Uri? _baseUri;
    private ClientWebSocket? _ws;

    public GameClient(HttpClient http)
    {
        _http = http;
    }

    public string BaseUrl { get; private set; } = "";

    public bool IsConnected => _ws?.State == WebSocketState.Open;

    public string Room { get; private set; } = "";

    public event Action<ServerMessage>? Received;

    public event Action? Disconnected;

    public void UseServer(string baseUrl)
    {
        var normalized = baseUrl.Trim().TrimEnd('/');
        if (normalized == BaseUrl)
        {
            return;
        }

        DisposeSocket();
        BaseUrl = normalized;
        _baseUri = new Uri(normalized + "/");
        _http.BaseAddress = _baseUri;
    }

    public async Task<ServerStatus> GetStatusAsync(CancellationToken ct)
    {
        return await _http.GetFromJsonAsync<ServerStatus>("status", Json, ct)
            ?? throw new InvalidDataException("Pusta odpowiedź serwera.");
    }

    public async Task<CheckResponse> CheckAsync(string password, CancellationToken ct)
    {
        using var response = await _http.PostAsJsonAsync("check", new { password }, Json, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CheckResponse>(Json, ct)
            ?? throw new InvalidDataException("Pusta odpowiedź serwera.");
    }

    public async Task ConnectAsync(string room, CancellationToken ct)
    {
        if (_baseUri is null)
        {
            throw new InvalidOperationException("Najpierw podaj adres serwera.");
        }

        DisposeSocket();
        var scheme = _baseUri.Scheme == "https" ? "wss" : "ws";
        var uri = new Uri($"{scheme}://{_baseUri.Authority}{_baseUri.AbsolutePath}rooms/{Uri.EscapeDataString(room)}/ws");

        var ws = new ClientWebSocket();
        await ws.ConnectAsync(uri, ct);
        _ws = ws;
        Room = room;
        _ = ReceiveLoopAsync(ws);
    }

    public Task SendPasswordAsync(string text, CancellationToken ct) => SendAsync("password", text, ct);

    public Task SendDraftAsync(string text, CancellationToken ct) => SendAsync("draft", text, ct);

    public Task SendGuessAsync(CancellationToken ct) => SendAsync("guess", "", ct);

    public Task SendTypingAsync(string field, CancellationToken ct) => SendAsync("typing", field, ct);

    public Task RequestSyncAsync(CancellationToken ct) => SendAsync("sync", "", ct);

    public void Disconnect() => DisposeSocket();

    private async Task SendAsync(string type, string text, CancellationToken ct)
    {
        var ws = _ws;
        if (ws is not { State: WebSocketState.Open })
        {
            throw new InvalidOperationException("Brak połączenia z pokojem.");
        }

        var bytes = JsonSerializer.SerializeToUtf8Bytes(new { type, text });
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

                var msg = JsonSerializer.Deserialize<ServerMessage>(message.ToArray(), Json);
                if (msg is not null)
                {
                    Received?.Invoke(msg);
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
