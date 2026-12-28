using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Windows.Forms;

namespace ScreenMimic
{
    public sealed class InputHookManager : IDisposable
    {
        private IntPtr _mouseHook = IntPtr.Zero;
        private IntPtr _keyboardHook = IntPtr.Zero;
        private NativeMethods.LowLevelProc _mouseProc;
        private NativeMethods.LowLevelProc _keyboardProc;

        private readonly object _sync = new object();
        private bool _isRecording;
        private bool _isPlaying;
        private IntPtr _ignoredRootHwnd = IntPtr.Zero;
        private RecordOptions _recordOptions = new RecordOptions();
        private Stopwatch _stopwatch = new Stopwatch();
        private long _lastEventMs;
        private long _lastMoveMs;
        private int _lastMoveX;
        private int _lastMoveY;
        private int _buttonsHeldCount;
        private bool _f9Down;
        private bool _f10Down;

        public event Action<MacroAction> ActionRecorded;
        public event Action HotkeyRecordToggle;
        public event Action HotkeyPlayPauseToggle;
        public event Action HotkeyEmergencyStop;

        public void Install(IntPtr ignoredRootHwnd)
        {
            _ignoredRootHwnd = ignoredRootHwnd;
            _mouseProc = MouseHookCallback;
            _keyboardProc = KeyboardHookCallback;

            using (var curProcess = Process.GetCurrentProcess())
            using (var curModule = curProcess.MainModule)
            {
                IntPtr hMod = NativeMethods.GetModuleHandle(curModule != null ? curModule.ModuleName : null);
                _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, hMod, 0);
                _keyboardHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _keyboardProc, hMod, 0);
            }
        }

        public void SetIgnoredWindow(IntPtr hwnd)
        {
            _ignoredRootHwnd = hwnd;
        }

        public void SetPlaybackState(bool playing)
        {
            lock (_sync)
            {
                _isPlaying = playing;
            }
        }

        public void StartRecording(RecordOptions options)
        {
            lock (_sync)
            {
                _recordOptions = options ?? new RecordOptions();
                _stopwatch.Restart();
                _lastEventMs = 0;
                _lastMoveMs = -1000;
                _buttonsHeldCount = 0;
                NativeMethods.POINT pt;
                if (NativeMethods.GetCursorPos(out pt))
                {
                    _lastMoveX = pt.x;
                    _lastMoveY = pt.y;
                }
                _isRecording = true;
            }
        }

        public void StopRecording()
        {
            lock (_sync)
            {
                _isRecording = false;
                _buttonsHeldCount = 0;
            }
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var info = (NativeMethods.MSLLHOOKSTRUCT)System.Runtime.InteropServices.Marshal.PtrToStructure(
                    lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));

                if ((info.flags & NativeMethods.LLMHF_INJECTED) == 0 && _isRecording)
                {
                    HandleMouseEvent((int)wParam, info);
                }
            }
            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                int msg = (int)wParam;
                var info = (NativeMethods.KBDLLHOOKSTRUCT)System.Runtime.InteropServices.Marshal.PtrToStructure(
                    lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));

                bool isInjected = (info.flags & NativeMethods.LLKHF_INJECTED) != 0;
                bool isDown = msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN;
                bool isUp = msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP;

                if (!isInjected)
                {
                    // Global hotkeys: F9 (Record), F10 (Play/Pause), Esc (Emergency Stop when active)
                    if (info.vkCode == (uint)Keys.F9)
                    {
                        if (isDown && !_f9Down)
                        {
                            _f9Down = true;
                            var handler = HotkeyRecordToggle;
                            if (handler != null) handler();
                        }
                        else if (isUp)
                        {
                            _f9Down = false;
                        }
                        return new IntPtr(1);
                    }

                    if (info.vkCode == (uint)Keys.F10)
                    {
                        if (isDown && !_f10Down)
                        {
                            _f10Down = true;
                            var handler = HotkeyPlayPauseToggle;
                            if (handler != null) handler();
                        }
                        else if (isUp)
                        {
                            _f10Down = false;
                        }
                        return new IntPtr(1);
                    }

                    if (info.vkCode == (uint)Keys.Escape && isDown && (_isRecording || _isPlaying))
                    {
                        var handler = HotkeyEmergencyStop;
                        if (handler != null) handler();
                        return new IntPtr(1);
                    }

                    if (_isRecording && _recordOptions.RecordKeyboard && (isDown || isUp))
                    {
                        long nowMs = _stopwatch.ElapsedMilliseconds;
                        int delay;
                        lock (_sync)
                        {
                            if (!_isRecording) return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
                            delay = (int)Math.Max(0, nowMs - _lastEventMs);
                            _lastEventMs = nowMs;
                        }

                        var action = new MacroAction
                        {
                            Kind = isDown ? ActionKind.KeyDown : ActionKind.KeyUp,
                            VkCode = info.vkCode,
                            ScanCode = info.scanCode,
                            Extended = (info.flags & NativeMethods.LLKHF_EXTENDED) != 0,
                            DelayMs = delay
                        };
                        var handler = ActionRecorded;
                        if (handler != null) handler(action);
                    }
                }
            }
            return NativeMethods.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
        }

        private void HandleMouseEvent(int msg, NativeMethods.MSLLHOOKSTRUCT info)
        {
            if (_ignoredRootHwnd != IntPtr.Zero)
            {
                IntPtr hit = NativeMethods.WindowFromPointDirect(info.pt);
                if (hit != IntPtr.Zero)
                {
                    IntPtr root = NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT);
                    if (root == _ignoredRootHwnd || hit == _ignoredRootHwnd)
                    {
                        return;
                    }
                }
            }

            MacroAction action = null;
            long nowMs = _stopwatch.ElapsedMilliseconds;

            lock (_sync)
            {
                if (!_isRecording) return;

                if (msg == NativeMethods.WM_MOUSEMOVE)
                {
                    bool shouldRecordMove = _recordOptions.RecordMouseMove ||
                                            (_recordOptions.RecordDragMoves && _buttonsHeldCount > 0);
                    if (!shouldRecordMove) return;

                    int dx = Math.Abs(info.pt.x - _lastMoveX);
                    int dy = Math.Abs(info.pt.y - _lastMoveY);
                    if (nowMs - _lastMoveMs < _recordOptions.MinMoveIntervalMs ||
                        (dx < _recordOptions.MinMoveDistancePx && dy < _recordOptions.MinMoveDistancePx))
                    {
                        return;
                    }

                    _lastMoveMs = nowMs;
                    _lastMoveX = info.pt.x;
                    _lastMoveY = info.pt.y;
                    int delay = (int)Math.Max(0, nowMs - _lastEventMs);
                    _lastEventMs = nowMs;

                    action = new MacroAction
                    {
                        Kind = ActionKind.MouseMove,
                        X = info.pt.x,
                        Y = info.pt.y,
                        DelayMs = delay
                    };
                }
                else
                {
                    ActionKind? kind = null;
                    int data = 0;

                    switch (msg)
                    {
                        case NativeMethods.WM_LBUTTONDOWN:
                            if (_recordOptions.RecordClicks) { kind = ActionKind.LeftDown; _buttonsHeldCount++; }
                            break;
                        case NativeMethods.WM_LBUTTONUP:
                            if (_recordOptions.RecordClicks) { kind = ActionKind.LeftUp; _buttonsHeldCount = Math.Max(0, _buttonsHeldCount - 1); }
                            break;
                        case NativeMethods.WM_RBUTTONDOWN:
                            if (_recordOptions.RecordClicks) { kind = ActionKind.RightDown; _buttonsHeldCount++; }
                            break;
                        case NativeMethods.WM_RBUTTONUP:
                            if (_recordOptions.RecordClicks) { kind = ActionKind.RightUp; _buttonsHeldCount = Math.Max(0, _buttonsHeldCount - 1); }
                            break;
                        case NativeMethods.WM_MBUTTONDOWN:
                            if (_recordOptions.RecordClicks) { kind = ActionKind.MiddleDown; _buttonsHeldCount++; }
                            break;
                        case NativeMethods.WM_MBUTTONUP:
                            if (_recordOptions.RecordClicks) { kind = ActionKind.MiddleUp; _buttonsHeldCount = Math.Max(0, _buttonsHeldCount - 1); }
                            break;
                        case NativeMethods.WM_XBUTTONDOWN:
                            if (_recordOptions.RecordClicks)
                            {
                                kind = ActionKind.XDown;
                                data = (int)((info.mouseData >> 16) & 0xFFFF);
                                _buttonsHeldCount++;
                            }
                            break;
                        case NativeMethods.WM_XBUTTONUP:
                            if (_recordOptions.RecordClicks)
                            {
                                kind = ActionKind.XUp;
                                data = (int)((info.mouseData >> 16) & 0xFFFF);
                                _buttonsHeldCount = Math.Max(0, _buttonsHeldCount - 1);
                            }
                            break;
                        case NativeMethods.WM_MOUSEWHEEL:
                            if (_recordOptions.RecordWheel)
                            {
                                kind = ActionKind.Wheel;
                                data = (short)((info.mouseData >> 16) & 0xFFFF);
                            }
                            break;
                        case NativeMethods.WM_MOUSEHWHEEL:
                            if (_recordOptions.RecordWheel)
                            {
                                kind = ActionKind.HWheel;
                                data = (short)((info.mouseData >> 16) & 0xFFFF);
                            }
                            break;
                    }

                    if (!kind.HasValue) return;

                    int delay = (int)Math.Max(0, nowMs - _lastEventMs);
                    _lastEventMs = nowMs;
                    _lastMoveX = info.pt.x;
                    _lastMoveY = info.pt.y;
                    _lastMoveMs = nowMs;

                    action = new MacroAction
                    {
                        Kind = kind.Value,
                        X = info.pt.x,
                        Y = info.pt.y,
                        Data = data,
                        DelayMs = delay
                    };
                }
            }

            if (action != null)
            {
                var handler = ActionRecorded;
                if (handler != null) handler(action);
            }
        }

        public void Dispose()
        {
            if (_mouseHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_mouseHook);
                _mouseHook = IntPtr.Zero;
            }
            if (_keyboardHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_keyboardHook);
                _keyboardHook = IntPtr.Zero;
            }
        }
    }

    public sealed class PlaybackEngine
    {
        private readonly object _sync = new object();
        private Thread _worker;
        private volatile bool _stopRequested;
        private volatile bool _paused;
        private readonly ManualResetEventSlim _pauseGate = new ManualResetEventSlim(true);

        public bool IsRunning { get; private set; }
        public bool IsPaused { get { return _paused; } }

        public event Action<int, int, int, int> ProgressChanged; // loopIndex, totalLoops (0=inf), stepIndex, totalSteps
        public event Action<string> StatusChanged;
        public event Action<string> PlaybackCompleted; // reason

        public void Start(IList<MacroAction> actionsSnapshot, PlaybackOptions options)
        {
            if (actionsSnapshot == null || actionsSnapshot.Count == 0) return;

            lock (_sync)
            {
                if (IsRunning) return;
                IsRunning = true;
                _stopRequested = false;
                _paused = false;
                _pauseGate.Set();
            }

            var actions = new List<MacroAction>(actionsSnapshot);
            _worker = new Thread(() => RunLoop(actions, options))
            {
                IsBackground = true,
                Name = "ScreenMimicPlayback"
            };
            _worker.Start();
        }

        public void TogglePause()
        {
            lock (_sync)
            {
                if (!IsRunning) return;
                _paused = !_paused;
                if (_paused)
                {
                    _pauseGate.Reset();
                    NotifyStatus("Paused (Press F10 to resume, Esc to stop)");
                }
                else
                {
                    _pauseGate.Set();
                    NotifyStatus("Playing...");
                }
            }
        }

        public void Stop()
        {
            lock (_sync)
            {
                _stopRequested = true;
                _paused = false;
                _pauseGate.Set();
            }
        }

        private void RunLoop(List<MacroAction> actions, PlaybackOptions options)
        {
            string finishReason = "Completed";
            var heldKeys = new HashSet<uint>();
            var heldButtons = new HashSet<ActionKind>();
            var rng = new Random();

            NativeMethods.timeBeginPeriod(1);
            try
            {
                if (options.StartDelaySec > 0)
                {
                    for (int s = options.StartDelaySec; s > 0; s--)
                    {
                        NotifyStatus("Starting in " + s + "s... (Esc to cancel)");
                        if (!WaitInterruptible(1000, options.CornerFailsafe, ref finishReason))
                        {
                            return;
                        }
                    }
                }

                int totalLoops = options.Infinite ? 0 : Math.Max(1, options.RepeatCount);
                int intervalMs = options.GetIntervalMs();
                var scheduleWatch = new Stopwatch();

                for (int loop = 1; options.Infinite || loop <= totalLoops; loop++)
                {
                    if (_stopRequested) { finishReason = "Stopped by user"; break; }
                    scheduleWatch.Restart();

                    for (int i = 0; i < actions.Count; i++)
                    {
                        if (_stopRequested) { finishReason = "Stopped by user"; break; }

                        MacroAction act = actions[i];
                        int delay = ComputeDelay(act, i == 0, options, rng);
                        if (delay > 0)
                        {
                            if (!WaitInterruptible(delay, options.CornerFailsafe, ref finishReason))
                            {
                                return;
                            }
                        }
                        else if (!CheckPauseAndFailsafe(options.CornerFailsafe, ref finishReason))
                        {
                            return;
                        }

                        if (_stopRequested) { finishReason = "Stopped by user"; break; }

                        if (act.Kind != ActionKind.Wait)
                        {
                            ExecuteAction(act, heldKeys, heldButtons);
                        }

                        var prog = ProgressChanged;
                        if (prog != null) prog(loop, totalLoops, i + 1, actions.Count);
                    }

                    if (_stopRequested) { finishReason = "Stopped by user"; break; }

                    bool hasMoreLoops = options.Infinite || loop < totalLoops;
                    if (hasMoreLoops && intervalMs > 0)
                    {
                        int waitMs = intervalMs;
                        if (options.Frequency == FrequencyMode.ScheduleEveryInterval)
                        {
                            waitMs = (int)Math.Max(0, intervalMs - scheduleWatch.ElapsedMilliseconds);
                        }

                        if (waitMs > 0)
                        {
                            NotifyStatus("Waiting " + FormatDuration(waitMs) + " before next run (" +
                                         (options.Infinite ? "Loop " + (loop + 1) + "/∞" : "Loop " + (loop + 1) + "/" + totalLoops) + ")...");
                            if (!WaitInterruptible(waitMs, options.CornerFailsafe, ref finishReason))
                            {
                                return;
                            }
                        }
                    }
                }
            }
            finally
            {
                ReleaseHeldInputs(heldKeys, heldButtons);
                NativeMethods.timeEndPeriod(1);
                lock (_sync)
                {
                    IsRunning = false;
                    _paused = false;
                    _pauseGate.Set();
                }
                var done = PlaybackCompleted;
                if (done != null) done(finishReason);
            }
        }

        private static int ComputeDelay(MacroAction act, bool isFirstInLoop, PlaybackOptions options, Random rng)
        {
            int raw;
            if (act.Kind == ActionKind.Wait)
            {
                raw = act.DelayMs;
            }
            else if (options.UseFixedDelay)
            {
                // Keep first step snappy when looping, use fixed delay between actions
                raw = isFirstInLoop && act.DelayMs == 0 ? 0 : options.FixedDelayMs;
            }
            else
            {
                double speed = options.SpeedMultiplier <= 0.01 ? 1.0 : options.SpeedMultiplier;
                raw = (int)Math.Round(act.DelayMs / speed);
            }

            if (options.JitterMs > 0 && raw > 0)
            {
                int delta = rng.Next(-options.JitterMs, options.JitterMs + 1);
                raw = Math.Max(0, raw + delta);
            }
            return raw;
        }

        private bool CheckPauseAndFailsafe(bool cornerFailsafe, ref string finishReason)
        {
            while (_paused && !_stopRequested)
            {
                _pauseGate.Wait(50);
            }
            if (_stopRequested)
            {
                finishReason = "Stopped by user";
                return false;
            }
            if (cornerFailsafe)
            {
                NativeMethods.POINT pt;
                if (NativeMethods.GetCursorPos(out pt) && pt.x <= 2 && pt.y <= 2)
                {
                    finishReason = "Aborted by corner failsafe (0, 0)";
                    return false;
                }
            }
            return true;
        }

        private bool WaitInterruptible(int totalMs, bool cornerFailsafe, ref string finishReason)
        {
            var sw = Stopwatch.StartNew();
            while (sw.ElapsedMilliseconds < totalMs)
            {
                if (!CheckPauseAndFailsafe(cornerFailsafe, ref finishReason))
                {
                    return false;
                }

                long remaining = totalMs - sw.ElapsedMilliseconds;
                if (remaining <= 0) break;

                int slice = (int)Math.Min(remaining, 15);
                Thread.Sleep(slice);
            }
            return CheckPauseAndFailsafe(cornerFailsafe, ref finishReason);
        }

        private static void ExecuteAction(MacroAction act, HashSet<uint> heldKeys, HashSet<ActionKind> heldButtons)
        {
            if (act.Kind == ActionKind.KeyDown || act.Kind == ActionKind.KeyUp)
            {
                uint flags = act.Kind == ActionKind.KeyUp ? NativeMethods.KEYEVENTF_KEYUP : 0;
                if (act.Extended) flags |= NativeMethods.KEYEVENTF_EXTENDEDKEY;

                var input = new NativeMethods.INPUT
                {
                    type = NativeMethods.INPUT_KEYBOARD,
                    U = new NativeMethods.InputUnion
                    {
                        ki = new NativeMethods.KEYBDINPUT
                        {
                            wVk = (ushort)act.VkCode,
                            wScan = (ushort)act.ScanCode,
                            dwFlags = flags,
                            time = 0,
                            dwExtraInfo = IntPtr.Zero
                        }
                    }
                };
                NativeMethods.SendInput(1, new[] { input }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.INPUT)));

                if (act.Kind == ActionKind.KeyDown) heldKeys.Add(act.VkCode);
                else heldKeys.Remove(act.VkCode);
                return;
            }

            int vx = NativeMethods.GetSystemMetrics(NativeMethods.SM_XVIRTUALSCREEN);
            int vy = NativeMethods.GetSystemMetrics(NativeMethods.SM_YVIRTUALSCREEN);
            int vw = NativeMethods.GetSystemMetrics(NativeMethods.SM_CXVIRTUALSCREEN);
            int vh = NativeMethods.GetSystemMetrics(NativeMethods.SM_CYVIRTUALSCREEN);
            int dx = (int)Math.Round((act.X - vx) * 65535.0 / Math.Max(1, vw - 1));
            int dy = (int)Math.Round((act.Y - vy) * 65535.0 / Math.Max(1, vh - 1));

            uint mFlags = NativeMethods.MOUSEEVENTF_ABSOLUTE | NativeMethods.MOUSEEVENTF_VIRTUALDESK | NativeMethods.MOUSEEVENTF_MOVE;
            uint mData = 0;

            switch (act.Kind)
            {
                case ActionKind.MouseMove:
                    break;
                case ActionKind.LeftDown:
                    mFlags |= NativeMethods.MOUSEEVENTF_LEFTDOWN;
                    heldButtons.Add(ActionKind.LeftDown);
                    break;
                case ActionKind.LeftUp:
                    mFlags |= NativeMethods.MOUSEEVENTF_LEFTUP;
                    heldButtons.Remove(ActionKind.LeftDown);
                    break;
                case ActionKind.RightDown:
                    mFlags |= NativeMethods.MOUSEEVENTF_RIGHTDOWN;
                    heldButtons.Add(ActionKind.RightDown);
                    break;
                case ActionKind.RightUp:
                    mFlags |= NativeMethods.MOUSEEVENTF_RIGHTUP;
                    heldButtons.Remove(ActionKind.RightDown);
                    break;
                case ActionKind.MiddleDown:
                    mFlags |= NativeMethods.MOUSEEVENTF_MIDDLEDOWN;
                    heldButtons.Add(ActionKind.MiddleDown);
                    break;
                case ActionKind.MiddleUp:
                    mFlags |= NativeMethods.MOUSEEVENTF_MIDDLEUP;
                    heldButtons.Remove(ActionKind.MiddleDown);
                    break;
                case ActionKind.XDown:
                    mFlags |= NativeMethods.MOUSEEVENTF_XDOWN;
                    mData = (uint)Math.Max(1, act.Data);
                    heldButtons.Add(ActionKind.XDown);
                    break;
                case ActionKind.XUp:
                    mFlags |= NativeMethods.MOUSEEVENTF_XUP;
                    mData = (uint)Math.Max(1, act.Data);
                    heldButtons.Remove(ActionKind.XDown);
                    break;
                case ActionKind.Wheel:
                    mFlags |= NativeMethods.MOUSEEVENTF_WHEEL;
                    mData = unchecked((uint)act.Data);
                    break;
                case ActionKind.HWheel:
                    mFlags |= NativeMethods.MOUSEEVENTF_HWHEEL;
                    mData = unchecked((uint)act.Data);
                    break;
            }

            var mouseInput = new NativeMethods.INPUT
            {
                type = NativeMethods.INPUT_MOUSE,
                U = new NativeMethods.InputUnion
                {
                    mi = new NativeMethods.MOUSEINPUT
                    {
                        dx = dx,
                        dy = dy,
                        mouseData = mData,
                        dwFlags = mFlags,
                        time = 0,
                        dwExtraInfo = IntPtr.Zero
                    }
                }
            };
            NativeMethods.SendInput(1, new[] { mouseInput }, System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.INPUT)));
        }

        private static void ReleaseHeldInputs(HashSet<uint> heldKeys, HashSet<ActionKind> heldButtons)
        {
            var inputs = new List<NativeMethods.INPUT>();
            foreach (uint vk in heldKeys)
            {
                inputs.Add(new NativeMethods.INPUT
                {
                    type = NativeMethods.INPUT_KEYBOARD,
                    U = new NativeMethods.InputUnion
                    {
                        ki = new NativeMethods.KEYBDINPUT
                        {
                            wVk = (ushort)vk,
                            dwFlags = NativeMethods.KEYEVENTF_KEYUP
                        }
                    }
                });
            }
            foreach (ActionKind btn in heldButtons)
            {
                uint flag = 0;
                if (btn == ActionKind.LeftDown) flag = NativeMethods.MOUSEEVENTF_LEFTUP;
                else if (btn == ActionKind.RightDown) flag = NativeMethods.MOUSEEVENTF_RIGHTUP;
                else if (btn == ActionKind.MiddleDown) flag = NativeMethods.MOUSEEVENTF_MIDDLEUP;
                else if (btn == ActionKind.XDown) flag = NativeMethods.MOUSEEVENTF_XUP;

                if (flag != 0)
                {
                    inputs.Add(new NativeMethods.INPUT
                    {
                        type = NativeMethods.INPUT_MOUSE,
                        U = new NativeMethods.InputUnion
                        {
                            mi = new NativeMethods.MOUSEINPUT { dwFlags = flag }
                        }
                    });
                }
            }
            if (inputs.Count > 0)
            {
                NativeMethods.SendInput((uint)inputs.Count, inputs.ToArray(),
                    System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.INPUT)));
            }
        }

        private void NotifyStatus(string text)
        {
            var handler = StatusChanged;
            if (handler != null) handler(text);
        }

        private static string FormatDuration(int ms)
        {
            if (ms < 1000) return ms + " ms";
            if (ms < 60000) return (ms / 1000.0).ToString("0.#") + " s";
            return (ms / 60000.0).ToString("0.#") + " min";
        }
    }
}
