using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PokeIdleDeck.Services;

/// <summary>Apply session levels on an MTA worker using only fresh, unshared WebView2 PIDs.</summary>
internal static class AudioMixer
{
    private const int Render = 0;
    private const int DeviceActive = 1;
    private const int SessionActive = 1;
    private const int InProcessServer = 1;
    private const int SFalse = 1;

    public static bool Apply(IReadOnlyDictionary<int, int> volumes)
    {
        if (volumes.Count == 0)
            return true;

        try
        {
            // Enumerate render endpoints because Windows can route an app to a non-default output.
            var enumerator = (IMMDeviceEnumerator)new MMDeviceEnumerator();
            using var releaseEnumerator = new ComReference(enumerator);
            if (enumerator.EnumAudioEndpoints(Render, DeviceActive, out var devices) != 0)
                return false;
            using var releaseDevices = new ComReference(devices);
            if (devices.GetCount(out int count) != 0)
                return false;

            bool success = true;
            for (int i = 0; i < count; i++)
            {
                if (devices.Item(i, out var device) != 0)
                {
                    success = false;
                    continue;
                }

                using var releaseDevice = new ComReference(device);
                success &= ApplyToDevice(device, volumes);
            }

            return success;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or UnauthorizedAccessException)
        {
            // A device can be detached or the Windows audio service stopped during enumeration.
            return false;
        }
    }

    private static bool ApplyToDevice(IMMDevice device, IReadOnlyDictionary<int, int> volumes)
    {
        var iid = typeof(IAudioSessionManager2).GUID;
        if (device.Activate(ref iid, InProcessServer, 0, out var manager) != 0)
            return false;
        using var releaseManager = new ComReference(manager);
        if (manager.GetSessionEnumerator(out var sessions) != 0)
            return false;
        using var releaseSessions = new ComReference(sessions);
        if (sessions.GetCount(out int count) != 0)
            return false;

        bool success = true;
        for (int i = 0; i < count; i++)
        {
            if (sessions.GetSession(i, out var session) != 0)
            {
                success = false;
                continue;
            }

            // Both interface casts below refer to the same wrapper returned by GetSession.
            using var releaseSession = new ComReference(session);
            if (session is not IAudioSessionControl2 control || control.GetState(out int state) != 0)
            {
                success = false;
                continue;
            }
            if (state != SessionActive)
                continue;

            int result = control.GetProcessId(out int pid);
            if (result < 0)
            {
                success = false;
                continue;
            }
            if (pid <= 0 || !volumes.TryGetValue(pid, out int percent))
                continue;

            // Only S_OK identifies one owner. AUDCLNT_S_NO_SINGLE_PROCESS also returns a PID.
            if (result != 0 || control.IsSystemSoundsSession() != SFalse ||
                session is not ISimpleAudioVolume volume || percent is < 0 or > 100)
            {
                success = false;
                continue;
            }

            success &= ApplyToSession(control, volume, pid, percent);
        }

        return success;
    }

    private static bool ApplyToSession(IAudioSessionControl2 control, ISimpleAudioVolume volume,
        int pid, int percent)
    {
        try
        {
            // Recheck the owner before writing. Never touch the endpoint volume or mute state.
            using var process = Process.GetProcessById(pid);
            if (!process.ProcessName.Equals("msedgewebview2", StringComparison.OrdinalIgnoreCase) ||
                process.HasExited || control.GetProcessId(out int current) != 0 || current != pid)
                return false;

            var target = percent / 100f;
            return (volume.GetMasterVolume(out float currentLevel) == 0 && Math.Abs(currentLevel - target) < 0.001f)
                || volume.SetMasterVolume(target, 0) == 0;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or Win32Exception)
        {
            return false;
        }
    }

    private readonly struct ComReference(object value) : IDisposable
    {
        public void Dispose() => Marshal.ReleaseComObject(value);
    }

    // Windows SDK: mmdeviceapi.h, audiopolicy.h, audioclient.h. Keep inherited vtable slots in order.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int state, out IMMDeviceCollection devices);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int context, nint parameters, out IAudioSessionManager2 manager);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int GetAudioSessionControl(nint id, uint flags, out nint control);
        [PreserveSig] int GetSimpleAudioVolume(nint id, uint flags, out nint volume);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, [MarshalAs(UnmanagedType.IUnknown)] out object session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        [PreserveSig] int GetState(out int state);
        [PreserveSig] int GetDisplayName(out nint name);
        [PreserveSig] int SetDisplayName(nint name, nint context);
        [PreserveSig] int GetIconPath(out nint path);
        [PreserveSig] int SetIconPath(nint path, nint context);
        [PreserveSig] int GetGroupingParam(out Guid group);
        [PreserveSig] int SetGroupingParam(ref Guid group, nint context);
        [PreserveSig] int RegisterAudioSessionNotification(nint events);
        [PreserveSig] int UnregisterAudioSessionNotification(nint events);
        [PreserveSig] int GetSessionIdentifier(out nint id);
        [PreserveSig] int GetSessionInstanceIdentifier(out nint id);
        [PreserveSig] int GetProcessId(out int pid);
        [PreserveSig] int IsSystemSoundsSession();
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, nint context);
        [PreserveSig] int GetMasterVolume(out float level);
    }
}
