using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace StreamerTools;

public record ObsItem(int Id, string Name, bool Enabled);
public record ObsInput(string Name, int Volume, bool Muted);
public record ObsState(bool Connected, bool Live, long Duration, string Scene,
    List<string> Scenes, List<ObsItem> Items, List<ObsInput> Inputs);

public class ObsService
{
    private static readonly ObsState Offline = new(false, false, 0, "", new(), new(), new());
    private readonly SemaphoreSlim _lock = new(1, 1);
    private ClientWebSocket? _socket;

    public ObsState State { get; private set; } = Offline;

    public ObsService() => _ = Task.Run(PollAsync);

    private async Task PollAsync()
    {
        while (true)
        {
            try { State = await ReadStateAsync(); }
            catch (Exception) { State = Offline; }
            await Task.Delay(700);
        }
    }

    private async Task<ObsState> ReadStateAsync()
    {
        var stream = await CallAsync("GetStreamStatus");
        var sceneList = await CallAsync("GetSceneList");
        if (stream == null || sceneList == null) return Offline;

        var current = (string)sceneList["currentProgramSceneName"]!;
        var scenes = sceneList["scenes"]!.AsArray()
            .Select(s => (string)s!["sceneName"]!).Reverse().ToList();

        var items = new List<ObsItem>();
        var itemList = await CallAsync("GetSceneItemList", new { sceneName = current });
        foreach (var i in itemList?["sceneItems"]?.AsArray() ?? new JsonArray())
            items.Add(new ObsItem((int)i!["sceneItemId"]!, (string)i["sourceName"]!,
                (bool)i["sceneItemEnabled"]!));
        items.Reverse();

        var inputs = new List<ObsInput>();
        var inputList = await CallAsync("GetInputList");
        foreach (var i in inputList?["inputs"]?.AsArray() ?? new JsonArray())
        {
            var name = (string)i!["inputName"]!;
            // Burimet pa audio e refuzojnë këtë kërkesë
            var volume = await CallAsync("GetInputVolume", new { inputName = name });
            if (volume == null) continue;
            var mute = await CallAsync("GetInputMute", new { inputName = name });
            var percent = Math.Cbrt((double)volume["inputVolumeMul"]!) * 100;
            inputs.Add(new ObsInput(name, (int)Math.Round(Math.Min(percent, 100)),
                (bool?)mute?["inputMuted"] ?? false));
        }

        return new ObsState(true, (bool)stream["outputActive"]!,
            (long)(double)stream["outputDuration"]!, current, scenes, items, inputs);
    }

    public async Task ApplyAsync(Command c)
    {
        var scene = State.Scene;
        switch (c.Type)
        {
            case "obsStream":
                await CallAsync("ToggleStream");
                break;
            case "obsScene":
                await CallAsync("SetCurrentProgramScene", new { sceneName = c.Id });
                break;
            case "obsItem":
                var item = State.Items.FirstOrDefault(i => i.Id == (int)c.Value);
                if (item != null)
                    await CallAsync("SetSceneItemEnabled", new
                    {
                        sceneName = scene,
                        sceneItemId = item.Id,
                        sceneItemEnabled = !item.Enabled
                    });
                break;
            case "obsVolume":
                var mul = Math.Pow(Math.Clamp(c.Value / 100, 0, 1), 3);
                await CallAsync("SetInputVolume", new { inputName = c.Id, inputVolumeMul = mul });
                break;
            case "obsMute":
                await CallAsync("ToggleInputMute", new { inputName = c.Id });
                break;
        }
    }

    // Kthen null kur OBS e refuzon kërkesën
    private async Task<JsonNode?> CallAsync(string type, object? data = null)
    {
        await _lock.WaitAsync();
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(4));
            if (_socket?.State != WebSocketState.Open) await ConnectAsync(timeout.Token);

            var id = Guid.NewGuid().ToString();
            await SendAsync(new
            {
                op = 6,
                d = new { requestType = type, requestId = id, requestData = data ?? new { } }
            }, timeout.Token);

            while (true)
            {
                var message = await ReadAsync(timeout.Token);
                var d = message["d"]!;
                if ((int)message["op"]! != 7 || (string?)d["requestId"] != id) continue;
                if (!(bool)d["requestStatus"]!["result"]!) return null;
                return d["responseData"] ?? new JsonObject();
            }
        }
        catch
        {
            _socket?.Dispose();
            _socket = null;
            throw;
        }
        finally { _lock.Release(); }
    }

    private async Task ConnectAsync(CancellationToken token)
    {
        var port = 4455;
        var password = "";
        var config = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "obs-studio", "plugin_config", "obs-websocket", "config.json");
        if (File.Exists(config))
        {
            var json = JsonNode.Parse(await File.ReadAllTextAsync(config, token))!;
            port = (int?)json["server_port"] ?? port;
            password = (string?)json["server_password"] ?? "";
        }

        _socket?.Dispose();
        _socket = new ClientWebSocket();
        await _socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}"), token);

        var auth = (await ReadAsync(token))["d"]!["authentication"];
        string? answer = null;
        if (auth != null)
        {
            var secret = Hash(password + (string)auth["salt"]!);
            answer = Hash(secret + (string)auth["challenge"]!);
        }

        await SendAsync(new
        {
            op = 1,
            d = new { rpcVersion = 1, authentication = answer, eventSubscriptions = 0 }
        }, token);
        await ReadAsync(token);
    }

    private static string Hash(string text) =>
        Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    private Task SendAsync(object message, CancellationToken token) =>
        _socket!.SendAsync(JsonSerializer.SerializeToUtf8Bytes(message),
            WebSocketMessageType.Text, true, token);

    private async Task<JsonNode> ReadAsync(CancellationToken token)
    {
        using var stream = new MemoryStream();
        var buffer = new byte[8192];
        WebSocketReceiveResult result;
        do
        {
            result = await _socket!.ReceiveAsync(new ArraySegment<byte>(buffer), token);
            if (result.MessageType == WebSocketMessageType.Close)
                throw new WebSocketException("OBS closed the connection");
            stream.Write(buffer, 0, result.Count);
        } while (!result.EndOfMessage);
        return JsonNode.Parse(stream.ToArray())!;
    }
}