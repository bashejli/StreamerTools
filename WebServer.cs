using System.IO;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;

namespace StreamerTools;

public static class WebServer
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static async Task StartAsync(int port, string key, AudioService audio)
    {
        var obs = new ObsService();
        var monitor = new SystemMonitor();
        var chat = new YouTubeChat();
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.WebHost.UseUrls($"http://0.0.0.0:{port}");

        var app = builder.Build();
        app.UseWebSockets();

        bool Allowed(HttpContext context) => CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(context.Request.Query["key"].ToString()),
            Encoding.UTF8.GetBytes(key));

        app.MapGet("/", () => Results.Content(BuildPage(), "text/html; charset=utf-8"));

        app.MapGet("/stats", (HttpContext context) =>
            Allowed(context) ? Results.Json(monitor.Current, Json) : Results.Unauthorized());

        app.MapGet("/chat", (HttpContext context) =>
            Allowed(context) ? Results.Json(chat.State, Json) : Results.Unauthorized());

        app.MapPost("/chat", (HttpContext context) =>
        {
            if (!Allowed(context)) return Results.Unauthorized();
            chat.Start(context.Request.Query["video"].ToString());
            return Results.Ok();
        });

        app.Map("/ws", async (HttpContext context) =>
        {
            if (!context.WebSockets.IsWebSocketRequest || !Allowed(context))
            {
                context.Response.StatusCode = 401;
                return;
            }

            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var stop = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted);
            var sending = SendLoop(socket, audio, obs, stop.Token);
            try { await ReceiveLoop(socket, audio, obs, stop.Token); }
            catch (Exception ex) when (ex is WebSocketException or OperationCanceledException) { }
            finally
            {
                stop.Cancel();
                try { await sending; } catch (Exception) { }
            }
        });

        await app.StartAsync();
    }

    // index.html plus çdo modul te wwwroot\modules
    private static string BuildPage()
    {
        var root = Path.Combine(AppContext.BaseDirectory, "wwwroot");
        var page = File.ReadAllText(Path.Combine(root, "index.html"));
        var modules = Path.Combine(root, "modules");
        if (!Directory.Exists(modules)) return page;

        var scripts = string.Concat(Directory.GetFiles(modules, "*.js")
            .Select(file => $"<script>{File.ReadAllText(file)}</script>"));
        return page.Replace("</body>", scripts + "</body>");
    }

    private static async Task SendLoop(WebSocket socket, AudioService audio, ObsService obs,
        CancellationToken token)
    {
        while (socket.State == WebSocketState.Open && !token.IsCancellationRequested)
        {
            try
            {
                var state = new { audio = audio.GetState(), obs = obs.State };
                var bytes = JsonSerializer.SerializeToUtf8Bytes(state, Json);
                await socket.SendAsync(bytes, WebSocketMessageType.Text, true, token);
            }
            catch (System.Runtime.InteropServices.COMException) { }
            await Task.Delay(700, token);
        }
    }

    private static async Task ReceiveLoop(WebSocket socket, AudioService audio, ObsService obs,
        CancellationToken token)
    {
        var buffer = new byte[4096];
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(buffer.AsMemory(), token);
            if (result.MessageType == WebSocketMessageType.Close || !result.EndOfMessage) break;
            try
            {
                var command = JsonSerializer.Deserialize<Command>(buffer.AsSpan(0, result.Count), Json);
                if (command == null) continue;
                if (command.Type.StartsWith("obs")) await obs.ApplyAsync(command);
                else audio.Apply(command);
            }
            catch (Exception) when (!token.IsCancellationRequested) { }
        }
    }
}