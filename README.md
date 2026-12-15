# SplitCam Maestro

A Loupedeck CT / Live plugin for running a [SplitCam](https://splitcam.com) live show from the console:
switch scenes, go live, record, mute, pause, grab a snapshot or fire a replay without hunting for
SplitCam's window.

Works on **Windows** (tested with SplitCam 11.0.18) and **Mac** (SplitCam for macOS, hotkey-driven).
SplitCam Maestro is an independent project and is not made or endorsed by SplitCam.

![SplitCam Live layout on a Loupedeck CT](docs/layout.png)

## Installing

1. Download `SplitCamMaestro_x_y.lplug4` from [Releases](../../releases).
2. Double-click it. The Loupedeck / Logi Options+ software installs it.
3. Open SplitCam. Loupedeck switches to the plugin's SplitCam profile, ready to use.

Needs the Logi Plugin Service 6.4 or later (Loupedeck software or Logi Options+). On the Mac, see
[Mac](#mac) for the one-time Accessibility permission.

## One-button setup: SplitCam Live

Drag **SplitCam Live** (group *SplitCam: Controls*) onto any button. Press it and the console
becomes a full control page:

```
Touch buttons                                 Dials
┌────────┬────────┬────────┬────────┐         1  Scene: turn to cue, press to take live
│  EXIT  │Scene 1 │Scene 2 │Scene 3 │         2  Snapshot (press)
├────────┼────────┼────────┼────────┤         3  Replay (press)
│Scene 4 │Scene 5 │Scene 6 │Scene 7 │
├────────┼────────┼────────┼────────┤
│ Stream │ Record │  Mute  │ Pause  │
└────────┴────────┴────────┴────────┘
```

Scenes 8 and 9 are on the Scene dial. Turning the dial only *cues* a scene (shown on the dial's
display as `▶ 3 Interview`), so a bumped dial never cuts away mid-show. Press the dial to take it.

The plugin comes with a ready-made **SplitCam** profile (scenes, Stream, Record, Mute, Pause,
Snapshot, Next/Previous Scene and the Scene dial), used when Loupedeck first creates the SplitCam
profile. Loupedeck switches to the plugin's **SplitCam** profile whenever SplitCam is in front. During a show
the app in front is often a browser, chat or call window instead, so add SplitCam Live to those
profiles too: the actions work from any profile.

## What the buttons show

| | Windows | Mac |
|---|---|---|
| Scene buttons | The scene's real name from your project | "Scene 1"... |
| Last scene selected | Green | Green |
| Stream | Red with the running timer while live | No status |
| Record / Mute / Pause | Red or amber while on | No status |
| SplitCam not running | "SplitCam off" | "SplitCam not running" after a press |

The green scene is the one **this plugin** selected last. SplitCam doesn't report which scene is
live, so switching scenes in SplitCam itself won't move the green.

**Two presses to stop streaming.** Stopping a stream takes a second press within 3 seconds (the
button turns amber and says *Press again to stop*). On Windows a stopped stream starts on the first
press. On the Mac, where the plugin can't tell whether you're live, Stream always takes two presses.
Record starts and stops with a single press.

Stream, Record, Mute and Pause are toggles in SplitCam, so the plugin never retries a press and
ignores a second press within 400 ms.

## Windows

Nothing to set up. The plugin uses SplitCam's developer interface for Windows: commands go to
SplitCam's window, and status is read from the snapshot SplitCam publishes for its Stream Deck
plugin. Both work alongside the official Stream Deck plugin.

- Scene buttons follow the scene order in SplitCam: reorder scenes there and the buttons follow.
  Only the first nine scenes are reachable.
- **"SplitCam is admin"**: SplitCam is running as administrator and Logi Plugin Service isn't.
  Run SplitCam normally.
- **Replay** needs a Replay source in the active scene, with its buffer filled.

## Mac

SplitCam for macOS has no developer interface, so the plugin presses the hotkeys you assign in
SplitCam. It can't read status, so buttons don't show whether you're live.

1. It uses SplitCam's own default hotkeys (SplitCam → Settings → Hotkeys), so there's nothing to set
   up unless you've changed them:

   | Action | SplitCam default |
   |---|---|
   | Scene 1-9 | 1 ... 9 |
   | Stream | S |
   | Record | R |
   | Mute (all scene sound) | M |
   | Pause (pauses playing media) | Space |
   | Mute Media (mutes playing media) | A |
   | Rewind Media (back to the start) | F |
   | Snapshot | O |
   | Replay | none on the Mac |

   SplitCam's list stops at scene 6. To use scenes 7-9, add hotkeys 7, 8 and 9 in SplitCam, or set
   `sceneCount` to 6 (below).

   The plugin keeps them in `~/Library/Application Support/SplitCamMaestro/hotkeys.json`. If you've
   changed a hotkey in SplitCam, change it there too, then restart the Logi Plugin Service. An empty
   value (`""`) means no hotkey; that button shows *No hotkey set*.
2. The first press asks for **Accessibility** permission for Logi Plugin Service (needed to send
   keystrokes). Turn it on in **System Settings → Privacy & Security → Accessibility**. Until then
   buttons show *Allow Accessibility*.

Other settings in `hotkeys.json`:

- `sceneCount` (1-9, default 9): how many scene buttons are active and how far the Scene dial
  goes. Set it to the number of scenes you have.
- `bringToFront` (default `true`): SplitCam is brought to the front for a split second to receive
  the key, then the app you were in comes back. SplitCam's default hotkeys are plain keys, which only
  work in front, so leave this on. If you switch to hotkeys with Control, Option or Command and they
  work in the background, `false` skips the switch for those. Plain keys always go via the front, so
  a stray "s" can never land in another app.
- `appName` (default `"SplitCam"`): the name of SplitCam's process, if yours differs.

Keys are written like `ctrl+opt+cmd+1` or `shift+f13`. Modifiers: `ctrl`, `opt`, `cmd`, `shift`.
Keys: letters, digits, `f1`-`f20`, `space`, `return`, `tab`, arrows, punctuation.

## Individual actions

Everything in SplitCam Live is also available separately, for laying out your own pages:

- *SplitCam: Scenes*: **Scene 1-9** buttons, **Next Scene** / **Previous Scene** (switch
  immediately, in SplitCam's scene order, wrapping around) and the **Scene (dial)**.
- *SplitCam: Controls*: **Stream**, **Record**, **Mute**, **Pause**, **Snapshot**, **Replay** and
  the **SplitCam Live** folder.
- Mac only: **Mute Media** and **Rewind Media**, for video and other media playing in SplitCam.
  SplitCam for Windows has no command for these, so on Windows they show a red line and the label *Mac only*, and pressing them does nothing.

## Building from source

Requires the .NET 10 SDK and the Logi Plugin Service 6.4 or later.

```
cd src
dotnet build -c Release
logiplugintool pack ./bin/Release/ ./SplitCamMaestro_1_0.lplug4
logiplugintool verify ./SplitCamMaestro_1_0.lplug4
```

One build runs on both Windows and Mac: SplitCam is driven through its window commands and status
snapshot on Windows, and through hotkeys on the Mac.

## Known limits

- SplitCam doesn't report the live scene, layer volumes or anything about layers, so the dials
  can't control audio levels yet.
- Windows: SplitCam's interface has no version number. It was written against SplitCam 12.0.0;
  if an update changes it, buttons may stop showing status.

## License

MIT. See [LICENSE](LICENSE).
