using System.Diagnostics;
using System.Runtime.InteropServices;
using Gwcd.Core.Animation;
using Gwcd.Core.Ipc;
using Gwcd.Core.Localization;
using Gwcd.Core.Player;
using Gwcd.Core.Settings;
using Gwcd.Core.Usb;

namespace Gwcd.Player;

internal static partial class Program
{
    private static int Main()
    {
        using var single = new Mutex(initiallyOwned: true, PlayerIpc.SingleInstanceMutex, out var createdNew);
        if (!createdNew) return 0;

        EnableEfficiencyMode();

        using var reload = new EventWaitHandle(false, EventResetMode.AutoReset, PlayerIpc.ReloadEvent);
        using var stop = new EventWaitHandle(false, EventResetMode.AutoReset, PlayerIpc.StopEvent);
        var paths = AppPaths.Default;
        Directory.CreateDirectory(paths.Root);

        var texts = Texts.For(AppSettings.Load(paths.SettingsFile).Language);
        using var tray = new TrayIcon(requestStop: () => stop.Set(), texts);
        var host = new Host(paths, reload, stop, tray) { Texts = texts };
        using var engine = new PlayerEngine(host);
        engine.Run();
        File.WriteAllText(paths.StatusFile, new PlayerStatus(PlayerState.Idle, host.Texts.PlayerExited).Serialize());
        return 0;
    }

    private sealed class Host(AppPaths paths, WaitHandle reload, WaitHandle stop, TrayIcon tray) : IPlayerHost
    {
        private readonly WaitHandle[] _handles = [stop, reload];
        private readonly Stopwatch _clock = Stopwatch.StartNew();

        public long NowMs => _clock.ElapsedMilliseconds;
        public required Texts Texts { get; set; }

        public Wake Wait(int ms) => WaitHandle.WaitAny(_handles, ms) switch
        {
            0 => Wake.Stop,
            1 => Wake.Reload,
            _ => Wake.Timeout,
        };

        public void Sleep(int ms) => Thread.Sleep(ms);
        public Gwcd.Core.Usb.IUsbPipe? OpenDevice() => WinUsbPipe.TryOpen();

        public LcdAnimationReader? OpenCurrentAnimation()
        {
            var settings = AppSettings.Load(paths.SettingsFile);
            tray.Texts = Texts = Texts.For(settings.Language);
            return settings.Current is null ? null : LcdAnimationReader.Open(paths.AnimationFile(settings.Current));
        }

        public ReadOnlySpan<byte> TransformFrame(ReadOnlySpan<byte> jpeg) => HwOverlay.ProcessFrame(jpeg, NowMs);

        public void ReportStatus(PlayerStatus status)
        {
            if (status.State == PlayerState.NoDevice && status.Message.Contains("121"))
            {
                try { Process.Start(new ProcessStartInfo("pnputil", "/restart-device /deviceid USB\\VID_2A55&PID_9990\\20211205") { CreateNoWindow = true, UseShellExecute = false })?.Dispose(); } catch { }
            }
            tray.SetStatus(status);
            try
            {
                var tmp = paths.StatusFile + ".tmp";
                File.WriteAllText(tmp, status.Serialize());
                File.Move(tmp, paths.StatusFile, overwrite: true);
            }
            catch (IOException) { }
        }
    }

    private static void EnableEfficiencyMode()
    {
        var state = new PowerThrottlingState { Version = 1, ControlMask = PowerThrottlingExecutionSpeed, StateMask = PowerThrottlingExecutionSpeed };
        SetProcessInformation(GetCurrentProcess(), ProcessPowerThrottling, ref state, Marshal.SizeOf<PowerThrottlingState>());
        SetPriorityClass(GetCurrentProcess(), BelowNormalPriorityClass);
    }

    private const int ProcessPowerThrottling = 4;
    private const uint PowerThrottlingExecutionSpeed = 0x1;
    private const uint BelowNormalPriorityClass = 0x4000;

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerThrottlingState { public uint Version, ControlMask, StateMask; }

    [LibraryImport("kernel32.dll")] private static partial IntPtr GetCurrentProcess();
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetProcessInformation(IntPtr process, int infoClass, ref PowerThrottlingState info, int size);
    [LibraryImport("kernel32.dll")][return: MarshalAs(UnmanagedType.Bool)] private static partial bool SetPriorityClass(IntPtr process, uint priorityClass);
}
