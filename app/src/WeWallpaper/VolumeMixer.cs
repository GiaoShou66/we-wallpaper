// The volume mixer of Windows. Every program that plays sound has a line in it, for each speaker that it uses.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Windows.Win32.Foundation;
using Windows.Win32.Media.Audio;
using Windows.Win32.System.Com;
using WeWallpaper.Core;

namespace WeWallpaper;

internal sealed class VolumeMixer : IAudioSessionNotification, IMMNotificationClient
{
    private readonly Action<MixerLine> onLine;
    private readonly IMMDeviceEnumerator devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
    private List<IAudioSessionManager2> speakers = new(); // Windows reports new lines only as long as these are kept

    // Reports every line that is there now, and later every new one.
    public VolumeMixer(Action<MixerLine> onLine)
    {
        this.onLine = onLine;
        devices.RegisterEndpointNotificationCallback(this);
        Listen();
    }

    // The mixer needs a thread without windows, and Windows must not wait for the answer to a report.
    // The app also works without the mixer, so an error does not stop it.
    public static Task Run(Action work)
    {
        return Task.Run(() =>
        {
            try
            {
                work();
            }
            catch (Exception error)
            {
                Log.Write("The volume mixer does not work: " + error);
            }
        });
    }

    public static List<MixerLine> FindLines()
    {
        return FindSpeakers().SelectMany(FindLines).ToList();
    }

    public void OnSessionCreated(IAudioSessionControl line)
    {
        Run(() => onLine(new MixerLine(line)));
    }

    public void OnDeviceAdded(PCWSTR device)
    {
        Run(Listen);
    }

    public void OnDeviceStateChanged(PCWSTR device, DEVICE_STATE state)
    {
        Run(Listen);
    }

    public void OnDefaultDeviceChanged(EDataFlow direction, ERole role, PCWSTR device)
    {
        Run(Listen);
    }

    public void OnDeviceRemoved(PCWSTR device)
    {
    }

    public void OnPropertyValueChanged(PCWSTR device, PROPERTYKEY key)
    {
    }

    private void Listen()
    {
        speakers = FindSpeakers();
        foreach (IAudioSessionManager2 speaker in speakers) speaker.RegisterSessionNotification(this);
        foreach (MixerLine line in speakers.SelectMany(FindLines)) Run(() => onLine(line));
    }

    // All of them, because the user can choose another speaker for each program.
    private static unsafe List<IAudioSessionManager2> FindSpeakers()
    {
        List<IAudioSessionManager2> found = new();
        IMMDeviceEnumerator devices = (IMMDeviceEnumerator)new MMDeviceEnumerator();
        devices.EnumAudioEndpoints(EDataFlow.eRender, DEVICE_STATE.DEVICE_STATE_ACTIVE, out IMMDeviceCollection speakers);
        speakers.GetCount(out uint count);
        Guid wanted = typeof(IAudioSessionManager2).GUID;
        for (uint i = 0; i < count; i++)
        {
            speakers.Item(i, out IMMDevice speaker);
            speaker.Activate(&wanted, CLSCTX.CLSCTX_ALL, null, out object mixer);
            found.Add((IAudioSessionManager2)mixer);
        }
        return found;
    }

    private static List<MixerLine> FindLines(IAudioSessionManager2 speaker)
    {
        List<MixerLine> found = new();
        IAudioSessionEnumerator lines = speaker.GetSessionEnumerator();
        lines.GetCount(out int count);
        for (int i = 0; i < count; i++)
        {
            lines.GetSession(i, out IAudioSessionControl line);
            found.Add(new MixerLine(line));
        }
        return found;
    }
}

internal sealed class MixerLine
{
    private readonly IAudioSessionControl2 line;

    public MixerLine(IAudioSessionControl line)
    {
        this.line = (IAudioSessionControl2)line;
    }

    public uint ProcessId
    {
        get
        {
            line.GetProcessId(out uint processId);
            return processId;
        }
    }

    public unsafe AudioSessionState State
    {
        get
        {
            AudioSessionState state;
            line.GetState(&state);
            return state;
        }
    }

    public unsafe bool IsMuted
    {
        get
        {
            BOOL isMuted;
            ((ISimpleAudioVolume)line).GetMute(&isMuted);
            return isMuted;
        }
        set
        {
            ((ISimpleAudioVolume)line).SetMute(value, null);
        }
    }
}
