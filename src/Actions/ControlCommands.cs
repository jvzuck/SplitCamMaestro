namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;

    // Standalone actions for laying out your own pages. The SplitCam Live folder
    // (LiveFolder.cs) puts all of them on one page for you.

    public abstract class ControlCommand : PluginDynamicCommand
    {
        private readonly ControlButton _button;

        protected ControlCommand(String displayName, String description, SplitCamAction action)
            : base(displayName: displayName, description: description, groupName: Groups.Controls)
        {
            this._button = Buttons.For(action);
            this._button.Changed += () => this.ActionImageChanged();
        }

        protected override void RunCommand(String actionParameter) => this._button.Press();

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) => this._button.Image(imageSize);

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) => this._button.Name();
    }

    public class StreamCommand : ControlCommand
    {
        public StreamCommand()
            : base("Stream", "Start or stop streaming (stopping takes two presses)", SplitCamAction.Stream)
        {
        }
    }

    public class RecordCommand : ControlCommand
    {
        public RecordCommand()
            : base("Record", "Start or stop recording", SplitCamAction.Record)
        {
        }
    }

    public class MuteCommand : ControlCommand
    {
        public MuteCommand()
            : base("Mute", "Mute or unmute all SplitCam audio", SplitCamAction.Mute)
        {
        }
    }

    public class PauseCommand : ControlCommand
    {
        public PauseCommand()
            : base("Pause", "Pause or resume SplitCam's output", SplitCamAction.Pause)
        {
        }
    }

    public class SnapshotCommand : ControlCommand
    {
        public SnapshotCommand()
            : base("Snapshot", "Save a snapshot of the output", SplitCamAction.Snapshot)
        {
        }
    }

    public class ReplayCommand : ControlCommand
    {
        public ReplayCommand()
            : base("Replay", "Play the Replay source in the active scene (add a Replay source first)", SplitCamAction.Replay)
        {
        }
    }

    // Mac only: SplitCam for macOS's media hotkeys. On Windows these say "Mac only".
    public class MuteMediaCommand : ControlCommand
    {
        public MuteMediaCommand()
            : base("Mute Media (Mac)", "Mute or unmute playing media sources (SplitCam for macOS only)", SplitCamAction.MuteMedia)
        {
        }
    }

    public class RewindCommand : ControlCommand
    {
        public RewindCommand()
            : base("Rewind Media (Mac)", "Rewind playing media sources to the beginning (SplitCam for macOS only)", SplitCamAction.Rewind)
        {
        }
    }

    // "Scene 1" ... "Scene 9", one action per scene slot. Slots follow the scene order in
    // SplitCam, so reordering scenes there changes what a button selects (on Windows the name on
    // the button follows along).
    public class SceneCommand : PluginDynamicCommand
    {
        public SceneCommand()
            : base()
        {
            for (var n = 1; n <= 9; n++)
            {
                this.AddParameter(n.ToString(), $"Scene {n}", Groups.Scenes);
            }

            Buttons.Scenes.Changed += n => this.ActionImageChanged(n.ToString());
        }

        protected override void RunCommand(String actionParameter)
        {
            if (Int32.TryParse(actionParameter, out var n))
            {
                Buttons.Scenes.Press(n);
            }
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            Int32.TryParse(actionParameter, out var n) ? Buttons.Scenes.Image(n, imageSize) : null;

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) =>
            Int32.TryParse(actionParameter, out var n) ? Buttons.Scenes.Name(n) : "";
    }

    // Next Scene / Previous Scene buttons, for anyone who'd rather press than turn.
    // They switch immediately (no cue step), in SplitCam's scene order, wrapping around.
    public abstract class SceneStepCommand : PluginDynamicCommand
    {
        private const Int32 DebounceMilliseconds = 300;

        private readonly Int32 _direction;
        private readonly String _icon;
        private readonly String _caption;
        private readonly System.Threading.Timer _clearTimer;
        private DateTime _lastPress = DateTime.MinValue;
        private String _error;

        protected SceneStepCommand(String displayName, String description, Int32 direction, String icon, String caption)
            : base(displayName: displayName, description: description, groupName: Groups.Scenes)
        {
            this._direction = direction;
            this._icon = icon;
            this._caption = caption;
            this._clearTimer = new System.Threading.Timer(_ =>
            {
                this._error = null;
                this.ActionImageChanged();
            }, null, System.Threading.Timeout.Infinite, System.Threading.Timeout.Infinite);
        }

        protected override void RunCommand(String actionParameter)
        {
            var now = DateTime.UtcNow;
            if ((now - this._lastPress).TotalMilliseconds < DebounceMilliseconds)
            {
                return;
            }

            this._lastPress = now;
            this._error = Buttons.Cue.Step(this._direction);
            if (this._error != null)
            {
                this._clearTimer.Change(3000, System.Threading.Timeout.Infinite);
            }

            this.ActionImageChanged();
        }

        protected override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize) =>
            this._error != null
                ? Icons.Message(this._error, Icons.Live, imageSize)
                : Icons.Read(this._icon);

        protected override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize) => this._caption;
    }

    public class NextSceneCommand : SceneStepCommand
    {
        public NextSceneCommand()
            : base("Next Scene", "Switch to the next scene (wraps around)", +1, "scene_next.png", "Next Scene")
        {
        }
    }

    public class PreviousSceneCommand : SceneStepCommand
    {
        public PreviousSceneCommand()
            : base("Previous Scene", "Switch to the previous scene (wraps around)", -1, "scene_prev.png", "Previous Scene")
        {
        }
    }

    // The Scene dial on its own: turn to cue a scene, press to take it live.
    public class SceneDial : PluginDynamicAdjustment
    {
        public SceneDial()
            : base(displayName: "Scene (dial)", description: "Turn to cue a scene, press to take it live",
                groupName: Groups.Scenes, hasReset: true)
        {
            Buttons.Cue.Changed += () => this.AdjustmentValueChanged();
        }

        protected override void ApplyAdjustment(String actionParameter, Int32 diff) => Buttons.Cue.Turn(diff);

        protected override void RunCommand(String actionParameter) => Buttons.Cue.Take();

        protected override String GetAdjustmentValue(String actionParameter) => Buttons.Cue.Value();

        protected override BitmapImage GetAdjustmentImage(String actionParameter, PluginImageSize imageSize) => Icons.Read("dial_scene.png");
    }
}
