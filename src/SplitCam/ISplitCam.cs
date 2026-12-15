namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;

    // The SplitCam commands both platforms support.
    public enum SplitCamAction
    {
        Stream,
        Record,
        Mute,
        Pause,
        Snapshot,
        Replay,

        // Mac only (SplitCam for macOS hotkeys; Windows has no command for these).
        MuteMedia,
        Rewind,
    }

    // A snapshot of what SplitCam reports about itself (Windows only).
    // SplitCam does not report which scene is live, so that isn't here.
    public sealed class SplitCamStatus
    {
        public Boolean Muted { get; init; }

        public Boolean Paused { get; init; }

        public Boolean Recording { get; init; }

        public Boolean Streaming { get; init; }

        // "HH:MM:SS", or empty in the first second of a stream.
        public String StreamTime { get; init; } = "";

        // Names of scenes 1-9 in project order; empty when there is no scene in that slot.
        public String[] Scenes { get; init; } = new String[9];

        public String SceneName(Int32 n) => n >= 1 && n <= 9 ? this.Scenes[n - 1] ?? "" : "";

        public String Key() =>
            $"{this.Muted}|{this.Paused}|{this.Recording}|{this.Streaming}|{this.StreamTime}|{String.Join("\u0001", this.Scenes)}";
    }

    public interface ISplitCam
    {
        // True when this platform can read SplitCam's status (Windows).
        Boolean HasStatus { get; }

        // The latest status, or null when SplitCam isn't running or the platform can't read it.
        SplitCamStatus Status { get; }

        // Raised (on a background thread) whenever the status changes, SplitCam starts or quits,
        // or the plugin selects a scene.
        event Action Changed;

        // The scene this plugin selected last (1-9), or 0. SplitCam doesn't report the live scene,
        // so a scene switched in SplitCam itself or by a hotkey won't show here.
        Int32 LastScene { get; }

        // Scene slots that can be selected: the non-empty ones on Windows, or 1..sceneCount
        // from hotkeys.json on the Mac. Empty when SplitCam isn't running (Windows).
        Int32[] AvailableScenes();

        void Start();

        void Stop();

        // Each returns null on success, or a short message for the button ("SplitCam not running").
        String SelectScene(Int32 n);

        String Send(SplitCamAction action);
    }

    public static class SplitCam
    {
        public static readonly ISplitCam Instance = OperatingSystem.IsWindows() ? new WindowsSplitCam() : new MacSplitCam();
    }
}
