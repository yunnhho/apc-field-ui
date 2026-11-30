using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Domain
{
    internal static class CartRules
    {
        /// <summary>스캔한 카트를 배치에 넣어도 되는지. 거부 이유(한 문장)를 돌려주고, 통과하면 null.</summary>
        public static string Check(string code, Cart cart, IList<Cart> picked, DateTime now)
        {
            if (cart == null) return "등록되지 않은 카트입니다 · " + code;
            foreach (var p in picked) if (p.Code == cart.Code) return "이미 스캔한 카트입니다 · " + cart.Code;
            if (picked.Count >= Sterilization.MaxCartsPerBatch) return "한 배치는 카트 " + Sterilization.MaxCartsPerBatch + "대까지입니다 · " + cart.Code;
            if (cart.Sterilized) return "이미 살균한 카트입니다 · " + cart.Code;
            int age = (int)(now - cart.FilledAt).TotalMinutes;
            if (age > Sterilization.MaxFillAgeMinutes)
                return "충전 완료 후 " + age + "분 경과 (한계 " + Sterilization.MaxFillAgeMinutes + "분) · " + cart.Code;
            if (picked.Count > 0 && picked[0].ConditionCode != cart.ConditionCode)
                return "살균 조건이 다릅니다 · " + cart.ConditionCode + " ≠ " + picked[0].ConditionCode;
            return null;
        }
    }
}
