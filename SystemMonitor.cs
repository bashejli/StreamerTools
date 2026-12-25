using LibreHardwareMonitor.Hardware;

namespace StreamerTools;

public record Stats(float? CpuLoad, float? CpuTemp, float? GpuLoad, float? GpuTemp);

public class SystemMonitor
{
    public Stats Current { get; private set; } = new(null, null, null, null);

    public SystemMonitor() => _ = Task.Run(PollAsync);

    private async Task PollAsync()
    {
        try
        {
            var computer = new Computer { IsCpuEnabled = true, IsGpuEnabled = true };
            computer.Open();
            while (true)
            {
                foreach (var hardware in computer.Hardware) hardware.Update();

                var cpu = computer.Hardware.FirstOrDefault(h => h.HardwareType == HardwareType.Cpu);
                var gpu = computer.Hardware
                    .Where(h => h.HardwareType.ToString().StartsWith("Gpu"))
                    .OrderBy(h => h.HardwareType == HardwareType.GpuIntel)
                    .FirstOrDefault();

                Current = new Stats(
                    Read(cpu, SensorType.Load, "CPU Total"),
                    Read(cpu, SensorType.Temperature, "Package", "Tctl"),
                    Read(gpu, SensorType.Load, "GPU Core", "D3D 3D"),
                    Read(gpu, SensorType.Temperature, "GPU Core"));

                await Task.Delay(2000);
            }
        }
        catch (Exception) { Current = new(null, null, null, null); }
    }

    private static float? Read(IHardware? hardware, SensorType type, params string[] names) =>
        hardware?.Sensors.FirstOrDefault(s =>
            s.SensorType == type && names.Any(n => s.Name.Contains(n)))?.Value;
}