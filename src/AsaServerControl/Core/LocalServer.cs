using System.Diagnostics;
using System.IO;

namespace AsaServerControl.Core;
public sealed record ServerSample(string Status, int? Pid = null, double? Cpu = null,
    double? RamGiB = null, TimeSpan? Uptime = null, string? Exe = null);

public sealed class LocalServer
{
    private int lastPid;
    private TimeSpan lastCpu;
    private long lastTimestamp;
    public const string ProcessName = "ArkAscendedServer";
    public static int Count() {
        var processes = Process.GetProcessesByName(ProcessName);
        try { return processes.Length; } finally { foreach (var p in processes) p.Dispose(); }
    }

    public static Process? FindConfigured(string exePath)
    {
        var processes = Process.GetProcessesByName(ProcessName);
        try
        {
            if (processes.Length != 1 || string.IsNullOrWhiteSpace(exePath)) return null;
            var p = processes[0];
            if (p.MainModule?.FileName is not string path ||
                !string.Equals(Path.GetFullPath(path), Path.GetFullPath(exePath), StringComparison.OrdinalIgnoreCase))
                return null;
            // Return a separate handle owned by the caller.
            return Process.GetProcessById(p.Id);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or ArgumentException)
        { return null; }
        finally { foreach (var p in processes) p.Dispose(); }
    }

    public ServerSample Sample()
    {
        var processes = Process.GetProcessesByName(ProcessName);
        try
        {
            if (processes.Length != 1)
            {
                lastPid = 0;
                return new ServerSample(processes.Length == 0 ? "Stopped" : "Multiple servers");
            }
            var p = processes[0];
            TimeSpan cpu = p.TotalProcessorTime;
            long now = Stopwatch.GetTimestamp();
            double? percent = null;
            if (p.Id == lastPid && now > lastTimestamp)
                percent = Math.Clamp((cpu - lastCpu).TotalSeconds /
                    (Stopwatch.GetElapsedTime(lastTimestamp, now).TotalSeconds * Environment.ProcessorCount) * 100, 0, 100);
            lastPid = p.Id; lastCpu = cpu; lastTimestamp = now;
            string? path = null;
            try { path = p.MainModule?.FileName; } catch { }
            return new ServerSample("Running", p.Id, percent, p.WorkingSet64 / 1073741824d,
                DateTime.Now - p.StartTime, path);
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        { lastPid = 0; return new ServerSample("Unavailable"); }
        finally { foreach (var p in processes) p.Dispose(); }
    }

    public static void ValidateExecutable(string path)
    {
        if (!File.Exists(path) || !string.Equals(Path.GetFileName(path), "ArkAscendedServer.exe", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Select the local ArkAscendedServer.exe in Settings.");
    }

    public static int Start(string path, string arguments)
    {
        ValidateExecutable(path);
        if (Count() != 0) throw new InvalidOperationException("An ASA server process already exists. No second server was started.");
        using var p = Process.Start(new ProcessStartInfo {
            FileName = path, Arguments = arguments, WorkingDirectory = Path.GetDirectoryName(path)!,
            UseShellExecute = false, CreateNoWindow = false
        }) ?? throw new InvalidOperationException("Windows did not launch the process.");
        return p.Id;
    }
}
