namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;

    // The groups actions are listed under in Loupedeck's action panel.
    internal static class Groups
    {
        public const String Scenes = "SplitCam: Scenes";
        public const String Controls = "SplitCam: Controls";
    }

    // Button images. The icon PNGs have their background color baked in (gray when off,
    // red/amber when on) and no text: Loupedeck's label under the button carries the status.
    internal static class Icons
    {
        public static readonly BitmapColor Off = new BitmapColor(40, 40, 40);
        public static readonly BitmapColor Live = new BitmapColor(200, 30, 40);
        public static readonly BitmapColor Warn = new BitmapColor(220, 140, 20);
        public static readonly BitmapColor SceneOn = new BitmapColor(30, 150, 70);
        public static readonly BitmapColor Dim = new BitmapColor(120, 120, 120);

        public static BitmapImage Read(String fileName) => PluginResources.ReadImage(fileName);

        // An icon with a red line through it, for actions this platform can't do
        // (same look as PowerPoint Maestro's).
        public static BitmapImage Unavailable(String fileName, PluginImageSize imageSize)
        {
            using (var builder = new BitmapBuilder(imageSize))
            {
                builder.Clear(BitmapColor.Black);
                builder.SetBackgroundImage(Read(fileName));
                var w = builder.Width;
                var h = builder.Height;
                var red = new BitmapColor(230, 50, 50);
                builder.DrawLine(w / 8, h / 8, w - (w / 8), h - (h / 8), red, Math.Max(3, w / 14));
                return builder.ToImage();
            }
        }

        // A solid button with a message, e.g. "Press again to stop" or "SplitCam not running".
        public static BitmapImage Message(String text, BitmapColor background, PluginImageSize imageSize)
        {
            using (var builder = new BitmapBuilder(imageSize))
            {
                builder.Clear(background);
                builder.DrawText(text ?? "", BitmapColor.White);
                return builder.ToImage();
            }
        }

        // Scene button backgrounds (each carries the small plugin badge in its corner).
        public const String SceneOffBg = "scene_off.png";
        public const String SceneOnBg = "scene_on.png";
        public const String SceneEmptyBg = "scene_empty.png";

        // A scene button: just the slot number, big. The scene's name is the button's label.
        public static BitmapImage Number(Int32 number, String backgroundFile, BitmapColor textColor, PluginImageSize imageSize)
        {
            using (var builder = new BitmapBuilder(imageSize))
            {
                builder.Clear(BitmapColor.Black);
                builder.SetBackgroundImage(Read(backgroundFile));
                var h = builder.Height;
                builder.DrawText(number.ToString(), x: 0, y: 0, width: builder.Width, height: h,
                    color: textColor, fontSize: (Int32)(h * 0.5));
                return builder.ToImage();
            }
        }

        public static String Shorten(String text, Int32 max) =>
            String.IsNullOrEmpty(text) || text.Length <= max ? text ?? "" : text.Substring(0, max - 1) + "…";
    }
}
