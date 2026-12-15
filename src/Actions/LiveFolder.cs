namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;
    using System.Collections.Generic;

    // "SplitCam Live": the ready-made layout. Put this one action on any button and pressing it
    // fills the CT / Live with a complete control page:
    //
    //   Touch buttons (4 x 3)                       Dials
    //   ┌────────┬────────┬────────┬────────┐       1  Scene: turn to cue, press to take live
    //   │  EXIT  │Scene 1 │Scene 2 │Scene 3 │       2  Snapshot (press)
    //   ├────────┼────────┼────────┼────────┤       3  Replay (press)
    //   │Scene 4 │Scene 5 │Scene 6 │Scene 7 │
    //   ├────────┼────────┼────────┼────────┤
    //   │ Stream │ Record │  Mute  │ Pause  │
    //   └────────┴────────┴────────┴────────┘
    //
    // Scenes 8 and 9 are reachable from the Scene dial.
    public class LiveFolder : PluginDynamicFolder
    {
        private const String SnapshotDial = "snapshot";
        private const String ReplayDial = "replay";
        private const String SceneDialId = "scene";

        private static readonly String[] ButtonIds =
        {
            null, "scene:1", "scene:2", "scene:3",
            "scene:4", "scene:5", "scene:6", "scene:7",
            "ctl:Stream", "ctl:Record", "ctl:Mute", "ctl:Pause",
        };

        public LiveFolder()
        {
            // Set parameters only; the docs ask for no other work in the constructor.
            this.DisplayName = "SplitCam Live";
            this.GroupName = Groups.Controls;
        }

        private Boolean _subscribed;

        // Subscribe to button changes the first time the folder opens.
        public override Boolean Activate()
        {
            if (!this._subscribed)
            {
                this._subscribed = true;
                this.Subscribe();
            }

            return base.Activate();
        }

        private void Subscribe()
        {
            Buttons.Scenes.Changed += n => this.CommandImageChanged($"scene:{n}");
            foreach (SplitCamAction action in Enum.GetValues(typeof(SplitCamAction)))
            {
                var id = $"ctl:{action}";
                Buttons.For(action).Changed += () => this.CommandImageChanged(id);
            }

            Buttons.Cue.Changed += () => this.AdjustmentValueChanged(SceneDialId);
        }

        public override PluginDynamicFolderNavigation GetNavigationArea(DeviceType _) => PluginDynamicFolderNavigation.None;

        public override BitmapImage GetButtonImage(PluginImageSize imageSize) => Icons.Read("folder_live.png");

        public override IEnumerable<String> GetButtonPressActionNames(DeviceType deviceType)
        {
            var names = new List<String>();
            foreach (var id in ButtonIds)
            {
                names.Add(id == null ? PluginDynamicFolder.NavigateUpActionName : this.CreateCommandName(id));
            }

            return names;
        }

        public override IEnumerable<String> GetEncoderRotateActionNames(DeviceType deviceType) => new List<String>
        {
            this.CreateAdjustmentName(SceneDialId),
            this.CreateAdjustmentName(SnapshotDial),
            this.CreateAdjustmentName(ReplayDial),
        };

        public override IEnumerable<String> GetEncoderPressActionNames(DeviceType deviceType) => new List<String>
        {
            this.CreateCommandName("press:" + SceneDialId),
            this.CreateCommandName("press:" + SnapshotDial),
            this.CreateCommandName("press:" + ReplayDial),
        };

        public override void RunCommand(String actionParameter)
        {
            if (actionParameter == null)
            {
                return;
            }

            if (actionParameter.StartsWith("scene:") && Int32.TryParse(actionParameter.Substring(6), out var n))
            {
                Buttons.Scenes.Press(n);
            }
            else if (actionParameter.StartsWith("ctl:") && Enum.TryParse<SplitCamAction>(actionParameter.Substring(4), out var action))
            {
                Buttons.For(action).Press();
            }
            else if (actionParameter == "press:" + SceneDialId)
            {
                Buttons.Cue.Take();
            }
            else if (actionParameter == "press:" + SnapshotDial)
            {
                Buttons.Snapshot.Press();
                this.AdjustmentValueChanged(SnapshotDial);
            }
            else if (actionParameter == "press:" + ReplayDial)
            {
                Buttons.Replay.Press();
                this.AdjustmentValueChanged(ReplayDial);
            }
        }

        public override BitmapImage GetCommandImage(String actionParameter, PluginImageSize imageSize)
        {
            if (actionParameter == null)
            {
                return null;
            }

            if (actionParameter.StartsWith("scene:") && Int32.TryParse(actionParameter.Substring(6), out var n))
            {
                return Buttons.Scenes.Image(n, imageSize);
            }

            if (actionParameter.StartsWith("ctl:") && Enum.TryParse<SplitCamAction>(actionParameter.Substring(4), out var action))
            {
                return Buttons.For(action).Image(imageSize);
            }

            return null;
        }

        // Every button needs its own name: where this returns null, Loupedeck falls back to the
        // folder's name and draws it as a caption under the button.
        public override String GetCommandDisplayName(String actionParameter, PluginImageSize imageSize)
        {
            if (actionParameter == null)
            {
                return "";
            }

            if (actionParameter.StartsWith("scene:") && Int32.TryParse(actionParameter.Substring(6), out var n))
            {
                return Buttons.Scenes.Name(n);
            }

            if (actionParameter.StartsWith("ctl:") && Enum.TryParse<SplitCamAction>(actionParameter.Substring(4), out var action))
            {
                return Buttons.For(action).Name();
            }

            return actionParameter switch
            {
                "press:" + SceneDialId => "Take scene",
                "press:" + SnapshotDial => "Snapshot",
                "press:" + ReplayDial => "Replay",
                _ => "",
            };
        }

        // Turning the Snapshot and Replay dials does nothing; only pressing them acts.
        public override void ApplyAdjustment(String actionParameter, Int32 diff)
        {
            if (actionParameter == SceneDialId)
            {
                Buttons.Cue.Turn(diff);
            }
        }

        public override String GetAdjustmentDisplayName(String actionParameter, PluginImageSize imageSize) => actionParameter switch
        {
            SceneDialId => "Scene",
            SnapshotDial => "Snapshot",
            ReplayDial => "Replay",
            _ => "",
        };

        public override String GetAdjustmentValue(String actionParameter) => actionParameter switch
        {
            SceneDialId => Buttons.Cue.Value(),
            SnapshotDial => "Press",
            ReplayDial => "Press",
            _ => null,
        };

        public override BitmapImage GetAdjustmentImage(String actionParameter, PluginImageSize imageSize) => actionParameter switch
        {
            SceneDialId => Icons.Read("dial_scene.png"),
            SnapshotDial => Icons.Read("snapshot.png"),
            ReplayDial => Icons.Read("replay.png"),
            _ => null,
        };
    }
}
