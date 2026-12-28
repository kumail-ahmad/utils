using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace ScreenMimic
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                return RunSelfTest();
            }

            try
            {
                NativeMethods.SetProcessDpiAwarenessContext(NativeMethods.DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
            }
            catch
            {
                // Fallback to app.manifest DPI awareness on older builds
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
            return 0;
        }

        private static int RunSelfTest()
        {
            // 1. Test MacroDocument save/load roundtrip
            string tempFile = Path.Combine(Path.GetTempPath(), "screenmimic_selftest.mimic");
            try
            {
                var doc = new MacroDocument
                {
                    Name = "TestMacro",
                    Actions = new List<MacroAction>
                    {
                        new MacroAction { Kind = ActionKind.LeftDown, X = 120, Y = 240, DelayMs = 15 },
                        new MacroAction { Kind = ActionKind.LeftUp, X = 120, Y = 240, DelayMs = 10 },
                        new MacroAction { Kind = ActionKind.Wait, DelayMs = 25 },
                        new MacroAction { Kind = ActionKind.KeyDown, VkCode = (uint)Keys.A, ScanCode = 30, DelayMs = 5 },
                        new MacroAction { Kind = ActionKind.KeyUp, VkCode = (uint)Keys.A, ScanCode = 30, DelayMs = 5 }
                    }
                };
                doc.SaveToFile(tempFile);
                MacroDocument loaded = MacroDocument.LoadFromFile(tempFile);
                if (loaded.Actions.Count != 5 || loaded.Actions[0].X != 120 || loaded.Actions[3].VkCode != (uint)Keys.A)
                {
                    Console.Error.WriteLine("SELF-TEST FAIL: Serialization roundtrip mismatch.");
                    return 1;
                }

                // 2. Test PlaybackEngine repeat + interval timing using Wait-only actions (safe, no cursor disruption)
                var waitMacro = new List<MacroAction>
                {
                    new MacroAction { Kind = ActionKind.Wait, DelayMs = 20 }
                };
                var engine = new PlaybackEngine();
                var doneEvent = new ManualResetEventSlim(false);
                int stepsSeen = 0;
                string finishReason = null;

                engine.ProgressChanged += (loop, total, step, totalSteps) => Interlocked.Increment(ref stepsSeen);
                engine.PlaybackCompleted += reason =>
                {
                    finishReason = reason;
                    doneEvent.Set();
                };

                var sw = Stopwatch.StartNew();
                engine.Start(waitMacro, new PlaybackOptions
                {
                    RepeatCount = 3,
                    IntervalValue = 40,
                    IntervalUnit = TimeUnit.Milliseconds,
                    Frequency = FrequencyMode.WaitAfterEachRun,
                    SpeedMultiplier = 1.0,
                    StartDelaySec = 0,
                    CornerFailsafe = false
                });

                if (!doneEvent.Wait(5000))
                {
                    Console.Error.WriteLine("SELF-TEST FAIL: PlaybackEngine timed out.");
                    return 2;
                }
                sw.Stop();

                if (stepsSeen != 3 || finishReason != "Completed" || sw.ElapsedMilliseconds < 110)
                {
                    Console.Error.WriteLine("SELF-TEST FAIL: steps=" + stepsSeen + ", reason=" + finishReason + ", elapsedMs=" + sw.ElapsedMilliseconds);
                    return 3;
                }

                // 3. Test ScheduleEveryInterval frequency mode
                doneEvent.Reset();
                stepsSeen = 0;
                sw.Restart();
                engine.Start(waitMacro, new PlaybackOptions
                {
                    RepeatCount = 3,
                    IntervalValue = 60,
                    IntervalUnit = TimeUnit.Milliseconds,
                    Frequency = FrequencyMode.ScheduleEveryInterval,
                    SpeedMultiplier = 1.0,
                    StartDelaySec = 0,
                    CornerFailsafe = false
                });

                if (!doneEvent.Wait(5000))
                {
                    Console.Error.WriteLine("SELF-TEST FAIL: Scheduled PlaybackEngine timed out.");
                    return 4;
                }
                sw.Stop();

                if (stepsSeen != 3 || finishReason != "Completed" || sw.ElapsedMilliseconds < 100)
                {
                    Console.Error.WriteLine("SELF-TEST FAIL: scheduled steps=" + stepsSeen + ", elapsedMs=" + sw.ElapsedMilliseconds);
                    return 5;
                }

                // 4. Test MainForm creation, hook installation, and clean disposal
                using (var form = new MainForm())
                {
                    var handle = form.Handle;
                    if (handle == IntPtr.Zero)
                    {
                        Console.Error.WriteLine("SELF-TEST FAIL: MainForm handle creation failed.");
                        return 6;
                    }
                }

                Console.WriteLine("SELF-TEST PASS: Serialization, Repeat+Interval, Periodic Schedule, and UI/Hooks verified.");
                return 0;
            }
            finally
            {
                if (File.Exists(tempFile)) File.Delete(tempFile);
            }
        }
    }
}
