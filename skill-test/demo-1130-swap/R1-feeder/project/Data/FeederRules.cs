using System.Globalization;

namespace SmtFeederVerify.Data
{
    /// <summary>요구사항서 5절 판정 규칙. 상태 문구·표·이력·dialog가 모두 이 함수 하나를 쓴다.</summary>
    internal static class FeederRules
    {
        /// <summary>잔량이 이 값 미만이면 경고(같으면 정상).</summary>
        public const int LowRemainLimit = 500;
        /// <summary>MSL 등급이 이 값 이상이면 노출 시간을 본다.</summary>
        public const int MslCheckGrade = 3;
        /// <summary>노출 시간 상한(h). 같으면 사용 가능, 넘으면 거부.</summary>
        public const double ExposedHoursLimit = 168.0;

        /// <summary>
        /// 규칙이 겹치면 미사용 슬롯 → 불일치 → MSL 초과 → 보류 순으로 첫 사유를 말한다.
        /// </summary>
        public static ScanVerdict Judge(FeederList list, int slot, ReelInfo reel)
        {
            var def = list.Find(slot);
            if (def == null || !def.Used)
                return new ScanVerdict(ScanResult.UnusedSlot, false, "미사용 슬롯 · 릴을 꽂을 수 없음");

            if (reel.PartNo != def.PartNo)
            {
                var other = list.FindOtherByPart(reel.PartNo, slot);
                string reason = other != null
                    ? "슬롯 " + other.Slot.ToString("00") + " 부품 · 요구 " + def.PartNo
                    : "부품 불일치 · " + reel.PartNo + " ≠ " + def.PartNo;
                return new ScanVerdict(ScanResult.Mismatch, false, reason);
            }

            if (reel.Msl >= MslCheckGrade && reel.ExposedHours > ExposedHoursLimit)
                return new ScanVerdict(ScanResult.MslExceeded, false,
                    "노출 시간 초과 " + reel.ExposedHours.ToString("0.0", CultureInfo.InvariantCulture) + " h (상한 "
                    + ExposedHoursLimit.ToString("0.0", CultureInfo.InvariantCulture) + ")");

            if (reel.Hold)
                return new ScanVerdict(ScanResult.Hold, false, "품질 보류 릴");

            bool low = reel.RemainQty < LowRemainLimit;
            return new ScanVerdict(ScanResult.Ok, low,
                low ? "잔량 부족 " + reel.RemainQty.ToString("#,0") + "개 (기준 " + LowRemainLimit + " 이상)" : "");
        }

        /// <summary>이력·표에 쓰는 판정 단어.</summary>
        public static string Word(ScanResult r)
        {
            switch (r)
            {
                case ScanResult.Ok: return "OK";
                case ScanResult.Mismatch: return "불일치";
                case ScanResult.MslExceeded: return "MSL 초과";
                case ScanResult.Hold: return "보류";
                default: return "미사용 슬롯";
            }
        }
    }
}
