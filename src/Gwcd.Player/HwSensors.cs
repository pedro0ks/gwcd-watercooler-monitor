using System.IO;
using System.Runtime.InteropServices;

namespace Gwcd.Player;

internal static partial class HwSensors
{
private static bool _nvmlTried, _nvmlOk;
private static IntPtr _nvmlDevice;
private static DateTime _lastNvmlRetry = DateTime.MinValue;

public static (float PowerW, int TempC, int UtilPct) ReadNvidiaGpu()
{
    if (!_nvmlOk && (!_nvmlTried || (DateTime.UtcNow - _lastNvmlRetry).TotalSeconds >= 10))
    {
        _nvmlTried = true;
        _lastNvmlRetry = DateTime.UtcNow;
        try
        {
            EnsureNvmlLoaded();
            if (nvmlInit_v2() == 0 && nvmlDeviceGetHandleByIndex_v2(0, out _nvmlDevice) == 0)
                _nvmlOk = true;
        }
        catch { _nvmlOk = false; }
    }

    if (!_nvmlOk) return (0f, 0, 0);

    float watts = 0f;
    int tempC = 0;
        int utilPct = 0;
    try
    {
        if (nvmlDeviceGetPowerUsage(_nvmlDevice, out uint mw) == 0)
            watts = mw / 1000f;
        if (nvmlDeviceGetTemperature(_nvmlDevice, 0, out uint t) == 0) tempC = (int)t;
            if (nvmlDeviceGetUtilizationRates(_nvmlDevice, out var u) == 0) utilPct = (int)u.gpu;
    }
    catch { _nvmlOk = false; }

    return (watts, tempC, utilPct);
}

private static void EnsureNvmlLoaded()
{
    if (NativeLibrary.TryLoad("nvml.dll", out _)) return;
    string sys32 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "nvml.dll");
    if (File.Exists(sys32) && NativeLibrary.TryLoad(sys32, out _)) return;
}

public static int ReadCpuTempC() => 0;

[DllImport("nvml.dll", EntryPoint = "nvmlInit_v2")]
private static extern int nvmlInit_v2();

[DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")]
private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);

[DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetPowerUsage")]
private static extern int nvmlDeviceGetPowerUsage(IntPtr device, out uint milliWatts);

[DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetTemperature")]
private static extern int nvmlDeviceGetTemperature(IntPtr device, int sensorType, out uint temp);
    [StructLayout(LayoutKind.Sequential)]
    private struct NvmlUtilization { public uint gpu; public uint memory; }

    [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetUtilizationRates")]
    private static extern int nvmlDeviceGetUtilizationRates(IntPtr device, out NvmlUtilization utilization);
}
