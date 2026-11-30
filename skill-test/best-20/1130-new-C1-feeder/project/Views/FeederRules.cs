using System.Globalization;
using System.Text.RegularExpressions;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>릴 판정 결과: 판정 종류와 사람이 읽는 사유(허용 여부는 Accepted).</summary>
    internal sealed class ReelVerdict
    {
        public ReelVerdict(ScanResult result, string reason)
        {
            Result = result;
            Reason = reason;
        }

        public ScanResult Result { get; private set; }
        public string Reason { get; private set; }
        /// <summary>스캔을 받아들이는가(OK·잔량 경고). 불일치·MSL 초과는 거부.</summary>
        public bool Accepted { get { return Result == ScanResult.Ok || Result == ScanResult.LowQuantity; } }
    }

    /// <summary>피더 셋업 판정 규칙. 판정은 이 함수 하나로 하고 화면·이력·dialog가 같이 쓴다.</summary>
    internal static class FeederRules
    {
        public const int LowQuantity = 500;            // 미만이면 경고(꽂을 수는 있음)
        public const double MslLimitHours = 168.0;     // MSL 3: 초과면 사용 금지(같으면 사용 가능)
        public const string ForemanPrefix = "EMP-9";

        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");
        private static readonly Regex SlotPattern = new Regex(@"^FS-(\d{2})$");

        public static bool TryParseSlot(string code, out int slot)
        {
            slot = 0;
            Match m = SlotPattern.Match(code ?? "");
            if (!m.Success) return false;
            slot = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            return slot >= 1 && slot <= 20;
        }

        public static bool IsForemanBadge(string code)
        {
            return BadgePattern.IsMatch(code ?? "") && code.StartsWith(ForemanPrefix, System.StringComparison.Ordinal);
        }

        public static bool IsMslPart(string partCode) { return partCode.StartsWith("IC-", System.StringComparison.Ordinal); }

        public static ReelVerdict JudgeReel(FeederSlotSpec slot, ReelInfo reel)
        {
            if (reel.PartCode != slot.PartCode)
                return new ReelVerdict(ScanResult.Mismatch, slot.PartCode + " ≠ " + reel.PartCode);
            if (IsMslPart(slot.PartCode) && (!reel.ExposureHours.HasValue || reel.ExposureHours.Value > MslLimitHours))
                return new ReelVerdict(ScanResult.MslExpired, reel.ExposureHours.HasValue
                    ? "MSL 3 노출 " + Hours(reel.ExposureHours.Value) + " h (한도 " + Hours(MslLimitHours) + " h)"
                    : "MSL 3 노출 시간 정보 없음");
            if (reel.Quantity < LowQuantity)
                return new ReelVerdict(ScanResult.LowQuantity, "잔량 " + Count(reel.Quantity) + " 개 (기준 " + Count(LowQuantity) + " 개)");
            return new ReelVerdict(ScanResult.Ok, "");
        }

        public static string Last4(string partCode)
        {
            return partCode.Length <= 4 ? partCode : partCode.Substring(partCode.Length - 4);
        }

        public static string Count(int n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }
        public static string Hours(double h) { return h.ToString("0.0", CultureInfo.InvariantCulture); }
    }
}
