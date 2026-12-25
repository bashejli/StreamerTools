using System.IO;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace StreamerTools;

public record ChatMessage(string Id, string Type, string Author, string Text);
public record ChatState(string Status, ChatMessage[] Messages);

public class YouTubeChat
{
    private const string Api = "https://www.googleapis.com/youtube/v3/";
    private static readonly HttpClient Http = new();
    private CancellationTokenSource? _stop;

    public ChatState State { get; private set; } = new("Not connected", []);

    public void Start(string input)
    {
        var match = Regex.Match(input.Trim(),
            @"(?:v=|youtu\.be/|/live/|/video/|^)([\w-]{11})(?:$|[?&/])");

        _stop?.Cancel();
        _stop = new CancellationTokenSource();

        if (!match.Success)
        {
            State = new("That is not a valid video link", []);
            return;
        }

        State = new("Connecting…", []);
        _ = RunAsync(match.Groups[1].Value, _stop.Token);
    }

    private async Task RunAsync(string videoId, CancellationToken token)
    {
        try
        {
            var file = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                "StreamerTools", "youtube-key.txt");
            if (!File.Exists(file)) throw new Exception("YouTube API key file is missing");
            var key = (await File.ReadAllTextAsync(file, token)).Trim();

            var video = await GetAsync($"videos?part=liveStreamingDetails&id={videoId}", key, token);
            var chatId = (string?)video["items"]?.AsArray().FirstOrDefault()?
                ["liveStreamingDetails"]?["activeLiveChatId"]
                ?? throw new Exception("This video has no active live chat");

            var messages = new List<ChatMessage>();
            var page = "";

            while (true)
            {
                var data = await GetAsync(
                    $"liveChat/messages?part=snippet,authorDetails&liveChatId={chatId}{page}", key, token);

                foreach (var item in data["items"]!.AsArray())
                {
                    var text = (string?)item!["snippet"]?["displayMessage"];
                    if (text != null)
                        messages.Add(new(
                            (string?)item["id"] ?? "",
                            (string?)item["snippet"]?["type"] ?? "",
                            (string?)item["authorDetails"]?["displayName"] ?? "?",
                            text));
                }
                messages = messages.TakeLast(50).ToList();

                token.ThrowIfCancellationRequested();
                State = new("Connected", messages.ToArray());
                page = "&pageToken=" + (string?)data["nextPageToken"];

                // Së paku 8 sekonda, për të kursyer kuotën ditore
                var wait = (int?)data["pollingIntervalMillis"] ?? 8000;
                await Task.Delay(Math.Max(wait, 8000), token);
            }
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        catch (Exception ex)
        {
            if (!token.IsCancellationRequested) State = new(ex.Message, State.Messages);
        }
    }

    private static async Task<JsonNode> GetAsync(string path, string key, CancellationToken token)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, Api + path);
        request.Headers.Add("X-goog-api-key", key);
        using var response = await Http.SendAsync(request, token);
        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync(token))!;
        if (!response.IsSuccessStatusCode)
            throw new Exception((string?)json["error"]?["message"] ?? "YouTube request failed");
        return json;
    }
}