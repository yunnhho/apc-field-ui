using System;
using System.Globalization;
using System.Linq;

namespace SmtFeederVerify.Data
{
    /// <summary>릴 판정 함수 하나. 메인 화면·이력·셋업 완료 dialog가 모두 이 결과를 쓴다(요구사항 5절).</summary>
    internal static class ReelJudge
    {
        // 판정 기준: 168.0 h는 사용 가능(초과만 거부), 잔량 500개는 OK(미만만 경고)
        public const int MslLimitLevel = 3;
        public const double ExposureLimitHours = 168.0;
        public const int LowQtyThreshold = 500;

        /// <param name="reel">MES 릴 조회 결과. 조회 실패면 null.</param>
        public static JudgeResult Judge(FeederList list, int slot, ReelInfo reel)
        {
            FeederSlot target = list.Find(slot);
            if (target == null || !target.Used) return new JudgeResult(ScanVerdict.UnusedSlot, "미사용 슬롯");
            if (reel == null) return new JudgeResult(ScanVerdict.NotFound, "MES 릴 조회 실패");
            if (!string.Equals(reel.PartNo, target.PartNo, StringComparison.OrdinalIgnoreCase))
                return new JudgeResult(ScanVerdict.Mismatch, OtherSlotsText(list, slot, reel.PartNo));
            if (reel.Hold) return new JudgeResult(ScanVerdict.Hold, "품질 보류 릴");
            double hours = Math.Round(reel.ExposedHours, 1, MidpointRounding.AwayFromZero);
            if (reel.Msl >= MslLimitLevel && hours > ExposureLimitHours)
                return new JudgeResult(ScanVerdict.MslExceeded, "노출 시간 " + hours.ToString("0.0", CultureInfo.InvariantCulture)
                    + " h (상한 " + ExposureLimitHours.ToString("0.0", CultureInfo.InvariantCulture) + ")");
            if (reel.RemainQty < LowQtyThreshold) return new JudgeResult(ScanVerdict.OkLowQty, LowQtyReason(reel.RemainQty));
            return new JudgeResult(ScanVerdict.Ok, "");
        }

        public static string LowQtyReason(int remainQty)
        {
            return "잔량 " + remainQty.ToString("#,0", CultureInfo.InvariantCulture) + "개 (" + LowQtyThreshold + " 미만)";
        }

        // 다른 슬롯 부품이면 "슬롯 nn 부품 릴"이라고 알려 준다(요구사항 5-1)
        private static string OtherSlotsText(FeederList list, int slot, string partNo)
        {
            var others = list.Slots.Where(s => s.Used && s.Slot != slot
                && string.Equals(s.PartNo, partNo, StringComparison.OrdinalIgnoreCase)).Select(s => s.Slot.ToString("00")).ToArray();
            return others.Length == 0 ? "리스트에 없는 부품 릴" : "슬롯 " + string.Join("·", others) + " 부품 릴";
        }
    }
}
