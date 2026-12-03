using System;
using System.Globalization;

namespace GrindingBarcode.Data
{
    /// <summary>연마 시간 표시. 분 → "H:mm" (26시간 30분 = "26:30", 0시간 20분 = "0:20"). 0 이하 = "".</summary>
    internal static class TimeText
    {
        public static string Format(int minutes)
        {
            return minutes <= 0 ? "" : Hm(minutes);
        }

        /// <summary>잔여 시간. 0 이하는 "0:00"(빈 칸이 아니다).</summary>
        public static string FormatRemaining(int minutes) { return Hm(Math.Max(0, minutes)); }

        private static string Hm(int minutes)
        {
            return (minutes / 60).ToString(CultureInfo.InvariantCulture) + ":" + (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
