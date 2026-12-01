using System.Globalization;

namespace SmtFeederVerify.Data
{
    /// <summary>릴 판정(요구사항 5절 1~5). 화면 문구·이력·표 색이 모두 이 한 곳의 결과를 쓴다.</summary>
    internal static class FeederJudge
    {
        // 판정 기준값(5절). 168.0 h·500개는 경계 포함 규칙: 168.0 h는 사용 가능, 500개는 경고 아님.
        public const int MslMinLevel = 3;
        public const double MslLimitHours = 168.0;
        public const int LowQtyBelow = 500;

        public const string VerdictOk = "OK";
        public const string VerdictMismatch = "불일치";
        public const string VerdictMsl = "MSL 초과";
        public const string VerdictHold = "보류";
        public const string VerdictUnused = "미사용 슬롯";

        public sealed class Result
        {
            public Result(string verdict, bool warn, string reason) { Verdict = verdict; Warn = warn; Reason = reason; }
            public readonly string Verdict;
            public readonly bool Warn;
            public readonly string Reason;   // 거부 사유 또는 경고 문구(없으면 "")
            public bool Accepted { get { return Verdict == VerdictOk; } }
        }

        public static Result Evaluate(FeederList list, int slot, ReelInfo reel)
        {
            var spec = list.Get(slot);
            if (!spec.Used) return new Result(VerdictUnused, false, "미사용 슬롯");
            if (reel.PartNo != spec.PartNo) return new Result(VerdictMismatch, false, MismatchText(list, reel.PartNo));
            if (reel.Hold) return new Result(VerdictHold, false, "품질 보류 릴");
            if (reel.Msl >= MslMinLevel && reel.ExposedHours > MslLimitHours)
                return new Result(VerdictMsl, false, "노출 " + Hours(reel.ExposedHours) + " h (상한 " + Hours(MslLimitHours) + ")");
            if (reel.RemainQty < LowQtyBelow)
                return new Result(VerdictOk, true, "잔량 " + reel.RemainQty.ToString("#,0") + "개 (" + LowQtyBelow + " 미만)");
            return new Result(VerdictOk, false, "");
        }

        private static string MismatchText(FeederList list, string partNo)
        {
            foreach (var s in list.Slots)
                if (s.Used && s.PartNo == partNo) return "슬롯 " + s.Slot.ToString("00") + " 부품";
            return "피더 리스트에 없는 부품";
        }

        public static string Hours(double h) { return h.ToString("0.0", CultureInfo.InvariantCulture); }
    }
}
