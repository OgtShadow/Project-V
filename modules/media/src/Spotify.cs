using System.Diagnostics;
using System.Runtime.InteropServices;
using Windows.Media.Control;

namespace ProjectV.Modules.Media;

/// <summary>Controls Spotify through Windows, like the keys on a keyboard do. Needs no account and no internet.</summary>
public sealed class Spotify : IPlayer
{
    private const string Name = "Spotify";

    public bool IsOpen => ProcessIds().Count > 0;

    public async Task<PlayerState?> ReadAsync()
    {
        if (await SessionAsync() is not { } session)
            return null;
        var playing = session.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        try
        {
            var about = await session.TryGetMediaPropertiesAsync();
            return new PlayerState(playing, string.IsNullOrEmpty(about?.Title) ? null : new Track(about.Title, about.Artist ?? ""));
        }
        catch (COMException)
        {
            return new PlayerState(playing, null); // the track is just changing
        }
    }

    public Task<bool> PlayAsync() => DoAsync(async s => await s.TryPlayAsync());

    public Task<bool> PauseAsync() => DoAsync(async s => await s.TryPauseAsync());

    public Task<bool> NextAsync() => DoAsync(async s => await s.TrySkipNextAsync());

    public Task<bool> PreviousAsync() => DoAsync(async s => await s.TrySkipPreviousAsync());

    /// <summary>The same as the slider of Spotify in the volume mixer. Other programs keep their volume.</summary>
    public int? Volume
    {
        get
        {
            foreach (var volume in Volumes())
            {
                Check(volume.GetMasterVolume(out var level));
                Check(volume.GetMute(out var muted));
                return muted ? 0 : (int)Math.Round(level * 100);
            }

            return null;
        }
        set
        {
            var nobody = Guid.Empty;
            foreach (var volume in Volumes())
            {
                Check(volume.SetMasterVolume(value!.Value / 100f, ref nobody));
                Check(volume.SetMute(false, ref nobody));
            }
        }
    }

    private static async Task<bool> DoAsync(Func<GlobalSystemMediaTransportControlsSession, Task<bool>> command) =>
        await SessionAsync() is { } session && await command(session);

    private static async Task<GlobalSystemMediaTransportControlsSession?> SessionAsync()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var manager = await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
        // "Spotify.exe", or "SpotifyAB.SpotifyMusic_...!Spotify" when it comes from the store.
        return manager.GetSessions().FirstOrDefault(s => s.SourceAppUserModelId.Contains(Name, StringComparison.OrdinalIgnoreCase));
    }

    private static HashSet<int> ProcessIds()
    {
        var processes = Process.GetProcessesByName(Name);
        var ids = processes.Select(p => p.Id).ToHashSet();
        foreach (var process in processes)
            process.Dispose();
        return ids;
    }

    /// <summary>On all outputs, because the user may have moved the sound from the speakers to the headphones.</summary>
    private static List<ISimpleAudioVolume> Volumes()
    {
        const int render = 0, active = 1, allContexts = 23;
        var found = new List<ISimpleAudioVolume>();
        var spotify = OperatingSystem.IsWindows() ? ProcessIds() : [];
        if (spotify.Count == 0)
            return found;

        var devices = (IMMDeviceEnumerator)new DeviceEnumerator();
        Check(devices.EnumAudioEndpoints(render, active, out var outputs));
        Check(outputs.GetCount(out var count));
        for (var i = 0; i < count; i++)
        {
            var type = typeof(IAudioSessionManager2).GUID;
            if (outputs.Item(i, out var output) != 0 || output.Activate(ref type, allContexts, 0, out var manager) != 0)
                continue; // the output was just unplugged
            Check(((IAudioSessionManager2)manager).GetSessionEnumerator(out var sessions));
            Check(sessions.GetCount(out var sounds));
            for (var j = 0; j < sounds; j++)
            {
                if (sessions.GetSession(j, out var session) == 0 && session.GetProcessId(out var process) >= 0 && spotify.Contains((int)process))
                    found.Add((ISimpleAudioVolume)session);
            }
        }

        return found;
    }

    private static void Check(int result) => Marshal.ThrowExceptionForHR(result);

    // Core Audio. The order of the methods is a part of the interface; those with "_" are not used here.
    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class DeviceEnumerator;

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int flow, int states, out IMMDeviceCollection devices);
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
        [PreserveSig] int Activate(ref Guid type, int context, nint parameters, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionManager2
    {
        [PreserveSig] int _GetAudioSessionControl(nint a, int b, out nint c);
        [PreserveSig] int _GetSimpleAudioVolume(nint a, int b, out nint c);
        [PreserveSig] int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionEnumerator
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioSessionControl2
    {
        [PreserveSig] int _GetState(out int a);
        [PreserveSig] int _GetDisplayName(out nint a);
        [PreserveSig] int _SetDisplayName(nint a, nint b);
        [PreserveSig] int _GetIconPath(out nint a);
        [PreserveSig] int _SetIconPath(nint a, nint b);
        [PreserveSig] int _GetGroupingParam(out Guid a);
        [PreserveSig] int _SetGroupingParam(nint a, nint b);
        [PreserveSig] int _RegisterAudioSessionNotification(nint a);
        [PreserveSig] int _UnregisterAudioSessionNotification(nint a);
        [PreserveSig] int _GetSessionIdentifier(out nint a);
        [PreserveSig] int _GetSessionInstanceIdentifier(out nint a);
        [PreserveSig] int GetProcessId(out uint process);
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ISimpleAudioVolume
    {
        [PreserveSig] int SetMasterVolume(float level, ref Guid context);
        [PreserveSig] int GetMasterVolume(out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool muted, ref Guid context);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool muted);
    }
}
