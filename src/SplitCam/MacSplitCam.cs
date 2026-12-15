namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;
    using System.Collections.Generic;
    using System.Diagnostics;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.Json;

    // Mac: SplitCam for macOS has no developer interface, so the plugin presses the hotkeys you
    // assign in SplitCam (Settings > Hotkeys). There is no way to read SplitCam's status, so
    // buttons can't show whether you're live, recording or muted.
    //
    // The keys live in ~/Library/Application Support/SplitCamMaestro/hotkeys.json, created with
    // defaults (Control-Option-Command + key) the first time the plugin runs. Either set the same
    // keys in SplitCam, or edit the file to match the ones you already use.
    //
    // macOS asks once for Accessibility permission for Logi Plugin Service (System Settings >
    // Privacy & Security > Accessibility), since sending keystrokes needs it.
    internal sealed class MacSplitCam : ISplitCam
    {
        private const Int32 TimeoutMilliseconds = 4000;

        private MacHotkeys _keys;
        private Int32 _lastScene;

        public Boolean HasStatus => false;

        public SplitCamStatus Status => null;

        public Int32 LastScene => this._lastScene;

        public event Action Changed;

        public Int32[] AvailableScenes()
        {
            this._keys ??= MacHotkeys.Load();
            return Enumerable.Range(1, this._keys.SceneCount).ToArray();
        }

        public void Start() => this._keys = MacHotkeys.Load();

        public void Stop()
        {
        }

        public String SelectScene(Int32 n)
        {
            if (n < 1 || n > 9)
            {
                return "Scenes 1-9 only";
            }

            var error = this.Press($"scene{n}");
            if (error == null)
            {
                this._lastScene = n;
                this.Changed?.Invoke();
            }

            return error;
        }

        public String Send(SplitCamAction action) => this.Press(action.ToString().ToLowerInvariant());

        private String Press(String name)
        {
            this._keys ??= MacHotkeys.Load();
            if (!this._keys.TryGet(name, out var keyCode, out var modifiers))
            {
                return "No hotkey set";
            }

            var app = this._keys.AppName.Replace("\"", "");
            var using_ = modifiers.Length == 0 ? "" : $" using {{{String.Join(", ", modifiers)}}}";

            // Briefly bring SplitCam to the front, press the key, then put back whatever app was
            // in front. "bringToFront": false skips that for keys with Control, Option or Command,
            // if your SplitCam hotkeys work in the background. A plain key ("s", "1", space) always
            // goes via the front: sent anywhere else it would type into whatever app you're in.
            var plainKey = !modifiers.Any(m => m != "shift down");
            var script = this._keys.BringToFront || plainKey
                ? $@"tell application ""System Events""
    set found to (application processes whose name contains ""{app}"")
    if (count of found) is 0 then return ""notrunning""
    set sc to item 1 of found
    set prev to first application process whose frontmost is true
    if prev is not sc then
        set frontmost of sc to true
        delay 0.12
    end if
    key code {keyCode}{using_}
    if prev is not sc then
        delay 0.08
        set frontmost of prev to true
    end if
end tell
return ""ok"""
                : $@"tell application ""System Events""
    if (count of (application processes whose name contains ""{app}"")) is 0 then return ""notrunning""
    key code {keyCode}{using_}
end tell
return ""ok""";

            var result = RunAppleScript(script, out var error);
            if (result == "notrunning")
            {
                return "SplitCam not running";
            }

            if (result == null)
            {
                PluginLog.Warning($"Hotkey {name} failed: {error}");

                // -1719 / -25211 / "not allowed assistive access": Accessibility not granted.
                return error != null && (error.Contains("assistive") || error.Contains("-1719") || error.Contains("-25211"))
                    ? "Allow Accessibility"
                    : "Hotkey failed";
            }

            return null;
        }

        private static String RunAppleScript(String script, out String error)
        {
            error = null;
            var start = new ProcessStartInfo("/usr/bin/osascript", "-")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8,
            };

            try
            {
                using (var process = Process.Start(start))
                {
                    process.StandardInput.Write(script);
                    process.StandardInput.Close();
                    var output = process.StandardOutput.ReadToEndAsync();
                    var stderr = process.StandardError.ReadToEndAsync();
                    if (!process.WaitForExit(TimeoutMilliseconds))
                    {
                        try
                        {
                            process.Kill();
                        }
                        catch (Exception)
                        {
                        }

                        error = "timed out";
                        return null;
                    }

                    if (process.ExitCode != 0)
                    {
                        error = stderr.Result.Trim();
                        return null;
                    }

                    return output.Result.Trim();
                }
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return null;
            }
        }
    }

    // The hotkey table for the Mac, read from hotkeys.json.
    internal sealed class MacHotkeys
    {
        public static String FilePath => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "Library", "Application Support", "SplitCamMaestro", "hotkeys.json");

        // Defaults: SplitCam for macOS's own default hotkeys (Settings > Hotkeys), so nothing needs
        // setting up. M is the overall mute, as on Windows; Pause (Space), Mute Media (A) and Rewind (F)
        // act on playing media sources (video files etc.). SplitCam has no Replay hotkey on the Mac.
        private static readonly Dictionary<String, String> DefaultKeys = new Dictionary<String, String>
        {
            ["scene1"] = "1",
            ["scene2"] = "2",
            ["scene3"] = "3",
            ["scene4"] = "4",
            ["scene5"] = "5",
            ["scene6"] = "6",
            ["scene7"] = "7",
            ["scene8"] = "8",
            ["scene9"] = "9",
            ["stream"] = "s",
            ["record"] = "r",
            ["mute"] = "m",
            ["pause"] = "space",
            ["snapshot"] = "o",
            ["replay"] = "",
            ["mutemedia"] = "a",
            ["rewind"] = "f",
        };

        // Earlier builds wrote Control-Option-Command defaults into hotkeys.json. Any key still set
        // to that old default is moved to the new one; keys you changed are left alone.
        private static readonly Dictionary<String, String> OldDefaultKeys = new Dictionary<String, String>
        {
            ["scene1"] = "ctrl+opt+cmd+1", ["scene2"] = "ctrl+opt+cmd+2", ["scene3"] = "ctrl+opt+cmd+3",
            ["scene4"] = "ctrl+opt+cmd+4", ["scene5"] = "ctrl+opt+cmd+5", ["scene6"] = "ctrl+opt+cmd+6",
            ["scene7"] = "ctrl+opt+cmd+7", ["scene8"] = "ctrl+opt+cmd+8", ["scene9"] = "ctrl+opt+cmd+9",
            ["stream"] = "ctrl+opt+cmd+s", ["record"] = "ctrl+opt+cmd+r", ["mute"] = "ctrl+opt+cmd+m",
            ["pause"] = "ctrl+opt+cmd+p", ["snapshot"] = "ctrl+opt+cmd+n", ["replay"] = "ctrl+opt+cmd+y",
        };

        // macOS virtual key codes (ANSI layout positions).
        private static readonly Dictionary<String, Int32> KeyCodes = new Dictionary<String, Int32>
        {
            ["a"] = 0, ["s"] = 1, ["d"] = 2, ["f"] = 3, ["h"] = 4, ["g"] = 5, ["z"] = 6, ["x"] = 7,
            ["c"] = 8, ["v"] = 9, ["b"] = 11, ["q"] = 12, ["w"] = 13, ["e"] = 14, ["r"] = 15,
            ["y"] = 16, ["t"] = 17, ["1"] = 18, ["2"] = 19, ["3"] = 20, ["4"] = 21, ["6"] = 22,
            ["5"] = 23, ["="] = 24, ["9"] = 25, ["7"] = 26, ["-"] = 27, ["8"] = 28, ["0"] = 29,
            ["]"] = 30, ["o"] = 31, ["u"] = 32, ["["] = 33, ["i"] = 34, ["p"] = 35, ["l"] = 37,
            ["j"] = 38, ["'"] = 39, ["k"] = 40, [";"] = 41, ["\\"] = 42, [","] = 43, ["/"] = 44,
            ["n"] = 45, ["m"] = 46, ["."] = 47, ["`"] = 50, ["space"] = 49, ["tab"] = 48,
            ["return"] = 36, ["escape"] = 53, ["delete"] = 51,
            ["f1"] = 122, ["f2"] = 120, ["f3"] = 99, ["f4"] = 118, ["f5"] = 96, ["f6"] = 97,
            ["f7"] = 98, ["f8"] = 100, ["f9"] = 101, ["f10"] = 109, ["f11"] = 103, ["f12"] = 111,
            ["f13"] = 105, ["f14"] = 107, ["f15"] = 113, ["f16"] = 106, ["f17"] = 64, ["f18"] = 79,
            ["f19"] = 80, ["f20"] = 90,
            ["left"] = 123, ["right"] = 124, ["down"] = 125, ["up"] = 126,
            ["home"] = 115, ["end"] = 119, ["pageup"] = 116, ["pagedown"] = 121,
        };

        private static readonly Dictionary<String, String> Modifiers = new Dictionary<String, String>
        {
            ["ctrl"] = "control down", ["control"] = "control down",
            ["opt"] = "option down", ["option"] = "option down", ["alt"] = "option down",
            ["cmd"] = "command down", ["command"] = "command down",
            ["shift"] = "shift down",
        };

        private Dictionary<String, String> _keys = new Dictionary<String, String>(DefaultKeys);

        public String AppName { get; private set; } = "SplitCam";

        public Boolean BringToFront { get; private set; } = true;

        // How many scenes the Scene dial cycles through (1-9).
        public Int32 SceneCount { get; private set; } = 9;

        public static MacHotkeys Load()
        {
            var result = new MacHotkeys();
            try
            {
                if (!File.Exists(FilePath))
                {
                    result.Save();
                    return result;
                }

                using (var doc = JsonDocument.Parse(File.ReadAllText(FilePath)))
                {
                    var root = doc.RootElement;
                    if (root.TryGetProperty("appName", out var app) && app.ValueKind == JsonValueKind.String)
                    {
                        result.AppName = app.GetString();
                    }

                    if (root.TryGetProperty("bringToFront", out var front) &&
                        (front.ValueKind == JsonValueKind.True || front.ValueKind == JsonValueKind.False))
                    {
                        result.BringToFront = front.GetBoolean();
                    }

                    if (root.TryGetProperty("sceneCount", out var count) && count.ValueKind == JsonValueKind.Number)
                    {
                        result.SceneCount = Math.Clamp(count.GetInt32(), 1, 9);
                    }

                    var migrated = false;
                    if (root.TryGetProperty("keys", out var keys) && keys.ValueKind == JsonValueKind.Object)
                    {
                        foreach (var key in keys.EnumerateObject())
                        {
                            var name = key.Name.ToLowerInvariant();
                            var value = key.Value.ValueKind == JsonValueKind.String ? key.Value.GetString() ?? "" : "";
                            if (OldDefaultKeys.TryGetValue(name, out var old) && String.Equals(value, old, StringComparison.OrdinalIgnoreCase))
                            {
                                migrated = true;
                                continue; // keep the new default
                            }

                            result._keys[name] = value;
                        }
                    }

                    if (migrated)
                    {
                        PluginLog.Info("Moved hotkeys.json from the old Control-Option-Command defaults to SplitCam's own");
                        result.Save();
                    }
                }
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, $"Couldn't read {FilePath}; using default hotkeys");
            }

            return result;
        }

        // "ctrl+opt+cmd+1" -> key code 18 and {control down, option down, command down}.
        public Boolean TryGet(String name, out Int32 keyCode, out String[] modifiers)
        {
            keyCode = 0;
            modifiers = Array.Empty<String>();
            if (!this._keys.TryGetValue(name, out var combo) || String.IsNullOrWhiteSpace(combo))
            {
                return false;
            }

            var parts = combo.ToLowerInvariant().Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (parts.Length == 0)
            {
                return false;
            }

            // A literal "+" key isn't supported; "=" is the same physical key.
            if (!KeyCodes.TryGetValue(parts[^1], out keyCode))
            {
                PluginLog.Warning($"Unknown key '{parts[^1]}' in hotkey '{name}'");
                return false;
            }

            modifiers = parts.Take(parts.Length - 1)
                .Select(p => Modifiers.TryGetValue(p, out var m) ? m : null)
                .Where(m => m != null)
                .Distinct()
                .ToArray();
            return true;
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
                var json = JsonSerializer.Serialize(new
                {
                    appName = this.AppName,
                    bringToFront = this.BringToFront,
                    sceneCount = this.SceneCount,
                    keys = this._keys,
                }, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, $"Couldn't write {FilePath}");
            }
        }
    }
}
