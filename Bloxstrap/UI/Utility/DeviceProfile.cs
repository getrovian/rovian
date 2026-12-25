using System.Runtime.InteropServices;

namespace Bloxstrap.UI.Utility
{
    /// <summary>
    /// Detects the device tier and screen resolution once, then uses them to tune
    /// the launcher. Low-end hardware (4 GB RAM or less, or 2 CPU threads or less)
    /// can turn on the low-end optimizations automatically when the setting is on.
    /// The screen resolution decides how large images are decoded and how the
    /// window fits on screen.
    /// </summary>
    public static class DeviceProfile
    {
        private const double LowEndMaxRamGb = 4.0;
        private const int LowEndMaxLogicalProcessors = 2;

        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatusEx
        {
            public uint Length;
            public uint MemoryLoad;
            public ulong TotalPhys;
            public ulong AvailPhys;
            public ulong TotalPageFile;
            public ulong AvailPageFile;
            public ulong TotalVirtual;
            public ulong AvailVirtual;
            public ulong AvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);

        private static readonly Lazy<DeviceInfo> Info = new(Detect);

        private sealed class DeviceInfo
        {
            public double RamGb { get; init; }
            public int LogicalProcessors { get; init; }
            public int ScreenWidth { get; init; }
            public int ScreenHeight { get; init; }
        }

        private static DeviceInfo Detect()
        {
            double ramGb = 0;
            int processors = Environment.ProcessorCount;
            int width = 1920;
            int height = 1080;

            try
            {
                var memory = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };

                if (GlobalMemoryStatusEx(ref memory) && memory.TotalPhys > 0)
                    ramGb = memory.TotalPhys / (1024.0 * 1024.0 * 1024.0);
            }
            catch
            {
                ramGb = 0;
            }

            if (ramGb <= 0)
            {
                try
                {
                    ramGb = GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / (1024.0 * 1024.0 * 1024.0);
                }
                catch
                {
                    ramGb = 0;
                }
            }

            try
            {
                var screen = System.Windows.Forms.Screen.PrimaryScreen;

                if (screen is not null && screen.Bounds.Width > 0 && screen.Bounds.Height > 0)
                {
                    width = screen.Bounds.Width;
                    height = screen.Bounds.Height;
                }
            }
            catch
            {
                // keep the fallback values
            }

            return new DeviceInfo
            {
                RamGb = ramGb,
                LogicalProcessors = Math.Max(1, processors),
                ScreenWidth = width,
                ScreenHeight = height
            };
        }

        public static double RamGb => Info.Value.RamGb;

        public static int LogicalProcessors => Info.Value.LogicalProcessors;

        public static int ScreenWidth => Info.Value.ScreenWidth;

        public static int ScreenHeight => Info.Value.ScreenHeight;

        /// <summary>True when the hardware looks weak enough for the low-end optimizations.</summary>
        public static bool IsLowEndHardware =>
            (RamGb > 0 && RamGb <= LowEndMaxRamGb) ||
            LogicalProcessors <= LowEndMaxLogicalProcessors;

        /// <summary>
        /// True when the manual low-end toggle is on, or when automatic detection is on
        /// and the hardware is low-end.
        /// </summary>
        public static bool EffectiveLowEnd
        {
            get
            {
                try
                {
                    if (App.Settings.Prop.LowEndMode)
                        return true;

                    return App.Settings.Prop.AutoDetectPerformance && IsLowEndHardware;
                }
                catch
                {
                    return false;
                }
            }
        }

        /// <summary>Image width to decode at, based on the device tier and screen resolution.</summary>
        public static int GetDecodeWidth(bool thumbnail)
        {
            if (EffectiveLowEnd)
                return thumbnail ? 256 : 96;

            int screenWidth = ScreenWidth;

            if (screenWidth <= 1366)
                return thumbnail ? 384 : 128;

            if (screenWidth <= 1920)
                return thumbnail ? 480 : 192;

            return thumbnail ? 640 : 256;
        }

        public static string SummaryText =>
            $"{ScreenWidth} × {ScreenHeight} screen · {RamGb:0.#} GB RAM · {LogicalProcessors} CPU threads";

        public static string TierText =>
            EffectiveLowEnd
                ? "Low-end optimizations are active."
                : "Standard settings are active.";
    }
}
