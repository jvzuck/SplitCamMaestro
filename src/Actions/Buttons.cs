namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;
    using System.Linq;
    using System.Threading;

    // The behavior and look of every SplitCam control, kept in one place so the standalone actions
    // and the SplitCam Live folder share the same state (arming Stream in one shows in the other).
    internal static class Buttons
    {
        public static readonly ControlButton Stream = new ControlButton(SplitCamAction.Stream,
            "stream_off.png", "Go Live", "stream_on.png",
            s => s.Streaming, s => String.IsNullOrEmpty(s.StreamTime) ? "Live" : "Live " + s.StreamTime, confirmStop: true);

        public static readonly ControlButton Record = new ControlButton(SplitCamAction.Record,
            "record_off.png", "Record", "record_on.png", s => s.Recording, _ => "Recording");

        public static readonly ControlButton Mute = new ControlButton(SplitCamAction.Mute,
            "mute_off.png", "Mute", "mute_on.png", s => s.Muted, _ => "Muted");

        public static readonly ControlButton Pause = new ControlButton(SplitCamAction.Pause,
            "pause_off.png", "Pause", "pause_on.png", s => s.Paused, _ => "Paused");

        public static readonly ControlButton Snapshot = new ControlButton(SplitCamAction.Snapshot, "snapshot.png", "Snapshot");

        public static readonly ControlButton Replay = new ControlButton(SplitCamAction.Replay, "replay.png", "Replay");

        // Mac only. No status on the Mac, so these show the same image either way.
        public static readonly ControlButton MuteMedia = new ControlButton(SplitCamAction.MuteMedia, "mute_media.png", "Mute Media", macOnly: true);

        public static readonly ControlButton Rewind = new ControlButton(SplitCamAction.Rewind, "rewind.png", "Rewind Media", macOnly: true);

        public static readonly SceneButtons Scenes = new SceneButtons();

        public static readonly SceneCue Cue = new SceneCue();

        public static ControlButton For(SplitCamAction action) => action switch
        {
            SplitCamAction.Stream => Stream,
            SplitCamAction.Record => Record,
            SplitCamAction.Mute => Mute,
            SplitCamAction.Pause => Pause,
            SplitCamAction.Snapshot => Snapshot,
            SplitCamAction.MuteMedia => MuteMedia,
            SplitCamAction.Rewind => Rewind,
            _ => Replay,
        };
    }

    // Stream, Record, Mute, Pause, Snapshot, Replay.
    //
    // Stream, Record, Mute and Pause are toggles in SplitCam: every press flips them, so the plugin
    // never retries and ignores a second press within 400 ms (a bounce would undo the first).
    //
    // Safety: stopping a stream takes two presses within 3 seconds. On Windows a stopped stream
    // starts on the first press. On the Mac, where the plugin can't see whether you're live,
    // Stream always takes two presses. Record is a single press either way.
    internal sealed class ControlButton
    {
        private const Int32 DebounceMilliseconds = 400;
        private const Int32 ArmMilliseconds = 3000;
        private const Int32 MessageMilliseconds = 3000;

        private readonly SplitCamAction _action;
        private readonly String _offIcon;
        private readonly String _onIcon;
        private readonly String _offCaption;
        private readonly Func<SplitCamStatus, Boolean> _isOn;
        private readonly Func<SplitCamStatus, String> _onCaption;
        private readonly Boolean _confirmStop;
        private readonly Boolean _unavailable;
        private readonly Timer _resetTimer;

        private DateTime _lastPress = DateTime.MinValue;
        private Boolean _armed;
        private String _error;
        private String _rendered;

        public ControlButton(SplitCamAction action, String offIcon, String offCaption, String onIcon = null,
            Func<SplitCamStatus, Boolean> isOn = null, Func<SplitCamStatus, String> onCaption = null, Boolean confirmStop = false,
            Boolean macOnly = false)
        {
            this._unavailable = macOnly && OperatingSystem.IsWindows();
            this._action = action;
            this._offIcon = offIcon;
            this._offCaption = offCaption;
            this._onIcon = onIcon ?? offIcon;
            this._isOn = isOn;
            this._onCaption = onCaption;
            this._confirmStop = confirmStop;
            this._resetTimer = new Timer(_ => this.Reset(), null, Timeout.Infinite, Timeout.Infinite);
            SplitCam.Instance.Changed += this.Refresh;
        }

        // Raised when this button's image should be redrawn.
        public event Action Changed;

        // The label Loupedeck shows under the button. It carries the status (the icons have no
        // text, like PowerPoint Maestro's), e.g. "Live 00:12:34", "Muted", "SplitCam off".
        public String Name()
        {
            if (this._unavailable)
            {
                return "Mac only";
            }

            var sc = SplitCam.Instance;
            var status = sc.Status;
            if (this._error != null || this._armed)
            {
                return this._offCaption;
            }

            if (sc.HasStatus && status == null)
            {
                return "SplitCam off";
            }

            return this.IsOn(status) ? this._onCaption?.Invoke(status) ?? this._offCaption : this._offCaption;
        }

        private Boolean IsOn(SplitCamStatus status) => status != null && this._isOn != null && this._isOn(status);

        public void Press()
        {
            if (this._unavailable)
            {
                return;
            }

            var now = DateTime.UtcNow;
            if ((now - this._lastPress).TotalMilliseconds < DebounceMilliseconds)
            {
                return;
            }

            this._lastPress = now;
            var sc = SplitCam.Instance;

            var needsConfirm = this._confirmStop && (!sc.HasStatus || this.IsOn(sc.Status));
            if (needsConfirm && !this._armed)
            {
                this._armed = true;
                this._error = null;
                this._resetTimer.Change(ArmMilliseconds, Timeout.Infinite);
                this.Refresh();
                return;
            }

            this._armed = false;
            this._error = sc.Send(this._action);
            this._resetTimer.Change(this._error != null ? MessageMilliseconds : Timeout.Infinite, Timeout.Infinite);
            this.Refresh();
        }

        public BitmapImage Image(PluginImageSize imageSize)
        {
            if (this._unavailable)
            {
                return Icons.Unavailable(this._offIcon, imageSize);
            }

            var sc = SplitCam.Instance;
            var status = sc.Status;

            if (this._error != null)
            {
                return Icons.Message(this._error, Icons.Live, imageSize);
            }

            if (this._armed)
            {
                return Icons.Message(sc.HasStatus ? "Press again to stop" : "Press again", Icons.Warn, imageSize);
            }

            return Icons.Read(this.IsOn(status) ? this._onIcon : this._offIcon);
        }

        private void Reset()
        {
            this._armed = false;
            this._error = null;
            this.Refresh();
        }

        // Signal a redraw only when this button's look actually changed (the status poll runs
        // four times a second; no need to redraw a Mute button every time the stream timer ticks).
        private void Refresh()
        {
            var status = SplitCam.Instance.Status;
            var on = this.IsOn(status);
            var key = $"{this._error}|{this._armed}|{status == null}|{on}|{(on ? this._onCaption?.Invoke(status) : null)}";
            if (key != this._rendered)
            {
                this._rendered = key;
                this.Changed?.Invoke();
            }
        }
    }

    // Scene buttons 1-9. On Windows each shows the scene's real name; on the Mac, "Scene n".
    // Green = the scene this plugin selected last (SplitCam doesn't report the live scene,
    // so a switch made in SplitCam itself won't move the green).
    internal sealed class SceneButtons
    {
        private const Int32 MessageMilliseconds = 3000;

        private readonly String[] _rendered = new String[10];
        private readonly String[] _errors = new String[10];
        private readonly Timer _clearTimer;

        public SceneButtons()
        {
            this._clearTimer = new Timer(_ => this.ClearErrors(), null, Timeout.Infinite, Timeout.Infinite);
            SplitCam.Instance.Changed += this.Refresh;
        }

        // Raised with the scene number whose image should be redrawn.
        public event Action<Int32> Changed;

        public void Press(Int32 n)
        {
            if (n < 1 || n > 9)
            {
                return;
            }

            // Mac: slots past sceneCount in hotkeys.json are switched off.
            if (!SplitCam.Instance.HasStatus && !SplitCam.Instance.AvailableScenes().Contains(n))
            {
                return;
            }

            // Selecting an empty slot does nothing in SplitCam; say so instead of failing silently.
            var status = SplitCam.Instance.Status;
            var error = status != null && String.IsNullOrEmpty(status.SceneName(n))
                ? "No scene here"
                : SplitCam.Instance.SelectScene(n);

            this._errors[n] = error;
            if (error != null)
            {
                this._clearTimer.Change(MessageMilliseconds, Timeout.Infinite);
            }

            this.Refresh();
        }

        // The label under a scene button: the scene's name on Windows, "Scene n" on the Mac.
        public String Name(Int32 n)
        {
            var sc = SplitCam.Instance;
            if (n < 1 || n > 9)
            {
                return "";
            }

            if (!sc.HasStatus)
            {
                return sc.AvailableScenes().Contains(n) ? $"Scene {n}" : "";
            }

            var status = sc.Status;
            if (status == null)
            {
                return "SplitCam off";
            }

            var name = status.SceneName(n);
            return String.IsNullOrEmpty(name) ? "(empty)" : name;
        }

        public BitmapImage Image(Int32 n, PluginImageSize imageSize)
        {
            if (n < 1 || n > 9)
            {
                return Icons.Message("", BitmapColor.Black, imageSize);
            }

            if (this._errors[n] != null)
            {
                return Icons.Message(this._errors[n], Icons.Live, imageSize);
            }

            var sc = SplitCam.Instance;
            var selected = sc.LastScene == n;

            if (!sc.HasStatus)
            {
                return sc.AvailableScenes().Contains(n)
                    ? Icons.Number(n, selected ? Icons.SceneOnBg : Icons.SceneOffBg, BitmapColor.White, imageSize)
                    : Icons.Message("", BitmapColor.Black, imageSize);
            }

            var status = sc.Status;
            if (status == null)
            {
                return Icons.Number(n, Icons.SceneOffBg, Icons.Dim, imageSize);
            }

            return String.IsNullOrEmpty(status.SceneName(n))
                ? Icons.Number(n, Icons.SceneEmptyBg, Icons.Dim, imageSize)
                : Icons.Number(n, selected ? Icons.SceneOnBg : Icons.SceneOffBg, BitmapColor.White, imageSize);
        }

        private void Refresh()
        {
            var sc = SplitCam.Instance;
            var status = sc.Status;
            for (var n = 1; n <= 9; n++)
            {
                var key = $"{this._errors[n]}|{sc.LastScene == n}|{status == null}|{status?.SceneName(n)}";
                if (key != this._rendered[n])
                {
                    this._rendered[n] = key;
                    this.Changed?.Invoke(n);
                }
            }
        }

        private void ClearErrors()
        {
            Array.Clear(this._errors, 0, this._errors.Length);
            this.Refresh();
        }
    }

    // The Scene dial: turn to cue a scene (shown on the dial's display), press to take it live.
    // Turning never switches scenes by itself, so a bumped dial can't cut away mid-show.
    internal sealed class SceneCue
    {
        private Int32 _cued;
        private String _error;
        private String _rendered;

        public SceneCue() => SplitCam.Instance.Changed += this.Refresh;

        public event Action Changed;

        private void Refresh()
        {
            var value = this.Value();
            if (value != this._rendered)
            {
                this._rendered = value;
                this.Changed?.Invoke();
            }
        }

        public void Turn(Int32 diff)
        {
            var scenes = SplitCam.Instance.AvailableScenes();
            if (scenes.Length == 0 || diff == 0)
            {
                return;
            }

            var index = Array.IndexOf(scenes, this.CuedOrLast(scenes));
            if (index < 0)
            {
                index = 0;
            }

            // One scene per detent; a fast spin moves at most two.
            var step = Math.Sign(diff) * Math.Min(Math.Abs(diff), 2);
            index = ((index + step) % scenes.Length + scenes.Length) % scenes.Length;
            this._cued = scenes[index];
            this._error = null;
            this.Refresh();
        }

        // Next / Previous Scene buttons: switch straight away, one scene from the last one the
        // plugin selected (from the first scene if none yet), wrapping around at the ends.
        public String Step(Int32 direction)
        {
            var scenes = SplitCam.Instance.AvailableScenes();
            if (scenes.Length == 0)
            {
                return SplitCam.Instance.HasStatus ? "SplitCam not running" : "No scenes";
            }

            var index = Array.IndexOf(scenes, SplitCam.Instance.LastScene);
            index = index < 0
                ? (direction > 0 ? 0 : scenes.Length - 1)
                : ((index + Math.Sign(direction)) % scenes.Length + scenes.Length) % scenes.Length;

            var n = scenes[index];
            Buttons.Scenes.Press(n);
            this._cued = n; // keep the dial in step
            this.Refresh();
            return null;
        }

        public void Take()
        {
            var scenes = SplitCam.Instance.AvailableScenes();
            var n = this.CuedOrLast(scenes);
            if (n == 0)
            {
                this._error = "Turn to pick";
            }
            else
            {
                Buttons.Scenes.Press(n);
                this._error = null;
            }

            this.Refresh();
        }

        // What the dial's display shows: "▶ 3 Interview" when cued but not live, "● 3 Interview" when
        // it's the scene last taken.
        public String Value()
        {
            var sc = SplitCam.Instance;
            if (this._error != null)
            {
                return this._error;
            }

            if (sc.HasStatus && sc.Status == null)
            {
                return "SplitCam off";
            }

            var n = this.CuedOrLast(sc.AvailableScenes());
            if (n == 0)
            {
                return "No scenes";
            }

            var name = sc.Status?.SceneName(n);
            var label = String.IsNullOrEmpty(name) ? $"Scene {n}" : $"{n} {Icons.Shorten(name, 12)}";
            return (n == sc.LastScene ? "● " : "▶ ") + label;
        }

        private Int32 CuedOrLast(Int32[] scenes)
        {
            if (this._cued != 0 && scenes.Contains(this._cued))
            {
                return this._cued;
            }

            var last = SplitCam.Instance.LastScene;
            return scenes.Contains(last) ? last : scenes.FirstOrDefault();
        }
    }
}
