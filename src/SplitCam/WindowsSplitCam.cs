namespace Loupedeck.SplitCamMaestroPlugin
{
    using System;
    using System.Runtime.InteropServices;
    using System.Text;
    using System.Threading;

    // Windows: uses SplitCam's own developer interface (SplitCam 12.0.0 "Win32 window commands"
    // and "Read-only file mapping" reference). These are the same channels the official
    // Stream Deck plugin uses.
    //
    //  - Commands: PostMessage(WM_COMMAND) to the window whose class is "scAppWindow".
    //  - Status:   a read-only named file mapping, polled every 250 ms.
    //
    // Neither has version negotiation, so re-test after SplitCam updates.
    internal sealed class WindowsSplitCam : ISplitCam
    {
        private const String WindowClass = "scAppWindow";
        private const String MappingPrefix = "SplitcamStreamDeckFileMapping_";
        private const Int32 MappingSize = 2856;
        private const Int32 PollMilliseconds = 250;

        private const UInt32 WM_COMMAND = 0x0111;
        private const UInt32 FILE_MAP_READ = 0x0004;

        // Command IDs from SplitCam's reference. Scene n (1-9) is 40001 + n.
        private const Int32 CmdPause = 40001;
        private const Int32 CmdSceneBase = 40001;
        private const Int32 CmdStream = 40012;
        private const Int32 CmdMute = 40014;
        private const Int32 CmdReplay = 40016;
        private const Int32 CmdSnapshot = 36881;
        private const Int32 CmdRecord = 36882;

        private readonly Object _gate = new Object();
        private Timer _timer;
        private UInt32 _pid;
        private IntPtr _mapping = IntPtr.Zero;
        private IntPtr _view = IntPtr.Zero;
        private String _lastKey;
        private Int32 _lastScene;

        public Boolean HasStatus => true;

        public SplitCamStatus Status { get; private set; }

        public Int32 LastScene => this._lastScene;

        public event Action Changed;

        public Int32[] AvailableScenes()
        {
            var status = this.Status;
            if (status == null)
            {
                return Array.Empty<Int32>();
            }

            var list = new System.Collections.Generic.List<Int32>();
            for (var n = 1; n <= 9; n++)
            {
                if (!String.IsNullOrEmpty(status.SceneName(n)))
                {
                    list.Add(n);
                }
            }

            return list.ToArray();
        }

        public void Start()
        {
            lock (this._gate)
            {
                this._timer ??= new Timer(_ => this.Poll(), null, 0, PollMilliseconds);
            }
        }

        public void Stop()
        {
            lock (this._gate)
            {
                this._timer?.Dispose();
                this._timer = null;
                this.CloseMapping();
            }
        }

        public String SelectScene(Int32 n)
        {
            // Out-of-range numbers would land on other commands (11 = streaming), so refuse them.
            if (n < 1 || n > 9)
            {
                return "Scenes 1-9 only";
            }

            var error = Post(CmdSceneBase + n);
            if (error == null)
            {
                this._lastScene = n;
                this.Changed?.Invoke();
            }

            return error;
        }

        public String Send(SplitCamAction action) => action switch
        {
            SplitCamAction.Stream => Post(CmdStream),
            SplitCamAction.Record => Post(CmdRecord),
            SplitCamAction.Mute => Post(CmdMute),
            SplitCamAction.Pause => Post(CmdPause),
            SplitCamAction.Snapshot => Post(CmdSnapshot),
            SplitCamAction.Replay => Post(CmdReplay),
            SplitCamAction.MuteMedia or SplitCamAction.Rewind => "Mac only",
            _ => "Not supported",
        };

        private static String Post(Int32 commandId)
        {
            var window = FindWindowW(WindowClass, null);
            if (window == IntPtr.Zero)
            {
                return "SplitCam not running";
            }

            // wParam: low word = command ID, high word = 1.
            var wParam = new IntPtr((1 << 16) | (commandId & 0xFFFF));
            if (!PostMessageW(window, WM_COMMAND, wParam, IntPtr.Zero))
            {
                var error = Marshal.GetLastWin32Error();
                PluginLog.Warning($"PostMessage {commandId} failed: {error}");

                // Error 5: SplitCam is running as administrator and Logi Plugin Service isn't.
                return error == 5 ? "SplitCam is admin" : $"Failed ({error})";
            }

            return null;
        }

        private void Poll()
        {
            if (!Monitor.TryEnter(this._gate))
            {
                return; // previous poll still running
            }

            try
            {
                var status = this.ReadStatus();
                var key = status?.Key();
                if (key != this._lastKey)
                {
                    this._lastKey = key;
                    this.Status = status;
                    if (status == null)
                    {
                        this._lastScene = 0; // SplitCam quit; forget what we selected
                    }

                    this.Changed?.Invoke();
                }
            }
            catch (Exception ex)
            {
                PluginLog.Warning(ex, "SplitCam status poll failed");
            }
            finally
            {
                Monitor.Exit(this._gate);
            }
        }

        private SplitCamStatus ReadStatus()
        {
            var window = FindWindowW(WindowClass, null);
            if (window == IntPtr.Zero || GetWindowThreadProcessId(window, out var pid) == 0 || pid == 0)
            {
                this.CloseMapping();
                return null;
            }

            // SplitCam restarted: drop the old view and look the mapping up again.
            if (pid != this._pid)
            {
                this.CloseMapping();
                this._pid = pid;
            }

            if (this._view == IntPtr.Zero && !this.OpenMapping(pid))
            {
                return null; // still starting up; try again next poll
            }

            var bytes = new Byte[MappingSize];
            Marshal.Copy(this._view, bytes, 0, MappingSize);

            var scenes = new String[9];
            for (var i = 0; i < 9; i++)
            {
                scenes[i] = Utf8Field(bytes, 516 + (i * 260), 260);
            }

            return new SplitCamStatus
            {
                Muted = bytes[0] != 0,
                Paused = bytes[1] != 0,
                Recording = bytes[2] != 0,
                Streaming = bytes[3] != 0,
                StreamTime = Utf8Field(bytes, 4, 512),
                Scenes = scenes,
            };
        }

        private Boolean OpenMapping(UInt32 pid)
        {
            // The suffix is the low 16 bits of the PID as ONE UTF-16 character, not digits.
            // PID 65604 (0x10044) -> "SplitcamStreamDeckFileMapping_D".
            var name = MappingPrefix + (Char)(pid & 0xFFFF);
            this._mapping = OpenFileMappingW(FILE_MAP_READ, false, name);
            if (this._mapping == IntPtr.Zero)
            {
                return false;
            }

            this._view = MapViewOfFile(this._mapping, FILE_MAP_READ, 0, 0, (UIntPtr)MappingSize);
            if (this._view == IntPtr.Zero)
            {
                PluginLog.Warning($"MapViewOfFile failed: {Marshal.GetLastWin32Error()}");
                this.CloseMapping();
                return false;
            }

            PluginLog.Info($"Connected to SplitCam status (pid {pid})");
            return true;
        }

        private void CloseMapping()
        {
            if (this._view != IntPtr.Zero)
            {
                UnmapViewOfFile(this._view);
                this._view = IntPtr.Zero;
            }

            if (this._mapping != IntPtr.Zero)
            {
                CloseHandle(this._mapping);
                this._mapping = IntPtr.Zero;
            }

            this._pid = 0;
        }

        // A UTF-8 string that ends at the first zero byte inside its fixed-size field.
        private static String Utf8Field(Byte[] bytes, Int32 offset, Int32 length)
        {
            var end = Array.IndexOf(bytes, (Byte)0, offset, length);
            var count = (end < 0 ? offset + length : end) - offset;
            return count <= 0 ? "" : Encoding.UTF8.GetString(bytes, offset, count).Trim();
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowW(String className, String windowName);

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern Boolean PostMessageW(IntPtr hWnd, UInt32 msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        private static extern UInt32 GetWindowThreadProcessId(IntPtr hWnd, out UInt32 processId);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenFileMappingW(UInt32 desiredAccess, [MarshalAs(UnmanagedType.Bool)] Boolean inheritHandle, String name);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr MapViewOfFile(IntPtr mapping, UInt32 desiredAccess, UInt32 offsetHigh, UInt32 offsetLow, UIntPtr bytes);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern Boolean UnmapViewOfFile(IntPtr baseAddress);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern Boolean CloseHandle(IntPtr handle);
    }
}
