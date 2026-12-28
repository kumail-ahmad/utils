using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Windows.Forms;

namespace ScreenMimic
{
    public enum ActionKind
    {
        MouseMove,
        LeftDown,
        LeftUp,
        RightDown,
        RightUp,
        MiddleDown,
        MiddleUp,
        XDown,
        XUp,
        Wheel,
        HWheel,
        KeyDown,
        KeyUp,
        Wait
    }

    public enum TimeUnit
    {
        Milliseconds,
        Seconds,
        Minutes
    }

    public enum FrequencyMode
    {
        WaitAfterEachRun,
        ScheduleEveryInterval
    }

    [DataContract]
    public class MacroAction
    {
        [DataMember] public ActionKind Kind { get; set; }
        [DataMember] public int X { get; set; }
        [DataMember] public int Y { get; set; }
        [DataMember] public int Data { get; set; }       // Wheel delta or XButton (1/2)
        [DataMember] public uint VkCode { get; set; }
        [DataMember] public uint ScanCode { get; set; }
        [DataMember] public bool Extended { get; set; }
        [DataMember] public int DelayMs { get; set; }    // Delay BEFORE executing this action

        public string GetCategoryLabel()
        {
            switch (Kind)
            {
                case ActionKind.MouseMove: return "Move";
                case ActionKind.LeftDown: return "Left Down";
                case ActionKind.LeftUp: return "Left Up";
                case ActionKind.RightDown: return "Right Down";
                case ActionKind.RightUp: return "Right Up";
                case ActionKind.MiddleDown: return "Middle Down";
                case ActionKind.MiddleUp: return "Middle Up";
                case ActionKind.XDown: return "X" + Data + " Down";
                case ActionKind.XUp: return "X" + Data + " Up";
                case ActionKind.Wheel: return "Scroll V";
                case ActionKind.HWheel: return "Scroll H";
                case ActionKind.KeyDown: return "Key Down";
                case ActionKind.KeyUp: return "Key Up";
                case ActionKind.Wait: return "Wait";
                default: return Kind.ToString();
            }
        }

        public string GetDetailsLabel()
        {
            switch (Kind)
            {
                case ActionKind.KeyDown:
                case ActionKind.KeyUp:
                    return ((Keys)VkCode).ToString() + " (VK " + VkCode + ")";
                case ActionKind.Wheel:
                case ActionKind.HWheel:
                    return (Data > 0 ? "+" : "") + Data + " @ (" + X + ", " + Y + ")";
                case ActionKind.Wait:
                    return DelayMs + " ms pause";
                default:
                    return "(" + X + ", " + Y + ")";
            }
        }
    }

    [DataContract]
    public class MacroDocument
    {
        [DataMember] public int Version { get; set; }
        [DataMember] public string Name { get; set; }
        [DataMember] public List<MacroAction> Actions { get; set; }

        public MacroDocument()
        {
            Version = 1;
            Name = "Untitled Macro";
            Actions = new List<MacroAction>();
        }

        public void SaveToFile(string path)
        {
            var serializer = new DataContractJsonSerializer(typeof(MacroDocument));
            using (var ms = new MemoryStream())
            {
                serializer.WriteObject(ms, this);
                File.WriteAllBytes(path, ms.ToArray());
            }
        }

        public static MacroDocument LoadFromFile(string path)
        {
            var serializer = new DataContractJsonSerializer(typeof(MacroDocument));
            byte[] bytes = File.ReadAllBytes(path);
            int offset = (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) ? 3 : 0;
            using (var ms = new MemoryStream(bytes, offset, bytes.Length - offset))
            {
                return (MacroDocument)serializer.ReadObject(ms);
            }
        }
    }

    public class RecordOptions
    {
        public bool RecordClicks { get; set; }
        public bool RecordMouseMove { get; set; }
        public bool RecordDragMoves { get; set; }
        public bool RecordWheel { get; set; }
        public bool RecordKeyboard { get; set; }
        public int MinMoveIntervalMs { get; set; }
        public int MinMoveDistancePx { get; set; }
        public int StartDelaySec { get; set; }
    }

    public class PlaybackOptions
    {
        public bool Infinite { get; set; }
        public int RepeatCount { get; set; }
        public double IntervalValue { get; set; }
        public TimeUnit IntervalUnit { get; set; }
        public FrequencyMode Frequency { get; set; }
        public double SpeedMultiplier { get; set; }
        public bool UseFixedDelay { get; set; }
        public int FixedDelayMs { get; set; }
        public int JitterMs { get; set; }
        public int StartDelaySec { get; set; }
        public bool CornerFailsafe { get; set; }
        public bool MinimizeDuringPlay { get; set; }

        public int GetIntervalMs()
        {
            double multiplier = 1.0;
            switch (IntervalUnit)
            {
                case TimeUnit.Seconds: multiplier = 1000.0; break;
                case TimeUnit.Minutes: multiplier = 60000.0; break;
            }
            long total = (long)Math.Round(Math.Max(0, IntervalValue) * multiplier);
            if (total > int.MaxValue) return int.MaxValue;
            return (int)total;
        }
    }
}
