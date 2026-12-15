namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;

    // Plugin-level logic. An application plugin linked to SplitCam (see SplitCamMaestroApplication),
    // so Loupedeck switches to the SplitCam profile when SplitCam is in front. During a show the app
    // in front is often something else (a browser, chat, Zoom), so the actions are API-only and
    // can be added to those profiles too.

    public class SplitCamMaestroPlugin : Plugin
    {
        public override Boolean UsesApplicationApiOnly => true;

        public override Boolean HasNoApplication => false;

        public SplitCamMaestroPlugin()
        {
            PluginLog.Init(this.Log);
            PluginResources.Init(this.Assembly);
        }

        public override void Load() => SplitCam.Instance.Start();

        public override void Unload() => SplitCam.Instance.Stop();
    }
}
