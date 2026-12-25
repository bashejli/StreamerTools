using System.Diagnostics;
using System.Runtime.InteropServices;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace StreamerTools;

public record AppChannel(string Id, string Name, int Volume, bool Muted);
public record AudioState(bool? MicMuted, int Master, bool MasterMuted, List<AppChannel> Apps);
public record Command(string Type, string? Id, double Value);

public class AudioService
{
    private readonly object _lock = new();

    public AudioState GetState()
    {
        lock (_lock)
        {
            using var devices = new MMDeviceEnumerator();
            using var output = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            using var mic = Mic(devices);

            var apps = Sessions(output)
                .GroupBy(s => NameOf(s))
                .Select(g => new AppChannel(
                    g.Key,
                    g.Key,
                    (int)Math.Round(g.First().SimpleAudioVolume.Volume * 100),
                    g.All(s => s.SimpleAudioVolume.Mute)))
                .OrderBy(a => a.Name)
                .ToList();

            var volume = output.AudioEndpointVolume;
            return new AudioState(
                mic?.AudioEndpointVolume.Mute,
                (int)Math.Round(volume.MasterVolumeLevelScalar * 100),
                volume.Mute,
                apps);
        }
    }

    public void Apply(Command command)
    {
        lock (_lock)
        {
            using var devices = new MMDeviceEnumerator();
            using var output = devices.GetDefaultAudioEndpoint(DataFlow.Render, Role.Multimedia);
            using var mic = Mic(devices);
            var level = (float)Math.Clamp(command.Value / 100, 0, 1);

            switch (command.Type)
            {
                case "micToggle" when mic != null:
                    mic.AudioEndpointVolume.Mute = !mic.AudioEndpointVolume.Mute;
                    break;
                case "masterVolume":
                    output.AudioEndpointVolume.MasterVolumeLevelScalar = level;
                    break;
                case "masterToggle":
                    output.AudioEndpointVolume.Mute = !output.AudioEndpointVolume.Mute;
                    break;
                case "muteAll":
                    var allMuted = output.AudioEndpointVolume.Mute &&
                                   (mic?.AudioEndpointVolume.Mute ?? true);
                    output.AudioEndpointVolume.Mute = !allMuted;
                    if (mic != null) mic.AudioEndpointVolume.Mute = !allMuted;
                    break;
                case "appVolume":
                    foreach (var s in Sessions(output).Where(s => NameOf(s) == command.Id))
                        s.SimpleAudioVolume.Volume = level;
                    break;
                case "appToggle":
                    var list = Sessions(output).Where(s => NameOf(s) == command.Id).ToList();
                    var mute = !list.All(s => s.SimpleAudioVolume.Mute);
                    foreach (var s in list) s.SimpleAudioVolume.Mute = mute;
                    break;
            }
        }
    }

    private static MMDevice? Mic(MMDeviceEnumerator devices)
    {
        try { return devices.GetDefaultAudioEndpoint(DataFlow.Capture, Role.Communications); }
        catch (COMException) { return null; }
    }

    private static List<AudioSessionControl> Sessions(MMDevice device)
    {
        var manager = device.AudioSessionManager;
        manager.RefreshSessions();
        var result = new List<AudioSessionControl>();
        for (var i = 0; i < manager.Sessions.Count; i++)
        {
            var session = manager.Sessions[i];
            if (session.State != AudioSessionState.AudioSessionStateExpired)
                result.Add(session);
        }
        return result;
    }

    private static string NameOf(AudioSessionControl session)
    {
        if (session.IsSystemSoundsSession) return "System sounds";
        try
        {
            using var process = Process.GetProcessById((int)session.GetProcessID);
            return process.ProcessName;
        }
        catch (Exception) { return "Unknown"; }
    }
}