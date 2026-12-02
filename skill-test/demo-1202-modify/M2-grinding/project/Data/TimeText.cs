using System.Globalization;

namespace GrindingBarcode.Data
{
    /// <summary>연마 시간 표시. 분 → "H:mm" (26시간 30분 = "26:30", 0시간 20분 = "0:20"). 0 이하 = "".</summary>
    internal static class TimeText
    {
        public static string Format(int minutes)
        {
            if (minutes <= 0) return "";
            return (minutes / 60).ToString(CultureInfo.InvariantCulture) + ":" + (minutes % 60).ToString("00", CultureInfo.InvariantCulture);
        }
    }
}
