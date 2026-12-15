namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;

    // Links the plugin to SplitCam, so Loupedeck switches to the SplitCam profile when SplitCam
    // is in front. The actions can still be added to any other profile (Zoom, a browser...),
    // which is where they're most useful mid-show.
    public class SplitCamMaestroApplication : ClientApplication
    {
        public SplitCamMaestroApplication()
        {
        }

        // Windows: SplitCam.exe
        protected override String GetProcessName() => "SplitCam";

        // macOS: SplitCam's bundle ID
        protected override String GetBundleName() => "com.splitcam.desktop";

        public override ClientApplicationStatus GetApplicationStatus() => ClientApplicationStatus.Unknown;
    }
}
