using System.Collections.Generic;

namespace GrindingBarcode.Data
{
    /// <summary>
    /// 칸 입력 검사(구현계획 4장 CheckSlots). 입력 창·전송이 같은 함수를 쓴다(순수 함수).
    /// 막는 조건 7가지를 이 순서로 본다. 문제가 없으면 null과 공통 목표시간(분).
    /// </summary>
    internal static class SlotRules
    {
        public const int BarrelMin = 1, BarrelMax = 9999;   // 바렐번호 범위(제안값)

        public static string Check(IList<SlotInput> slots, out int targetMinutes)
        {
            targetMinutes = 0;
            bool any = false;
            for (int i = 0; i < slots.Count; i++) if (slots[i].Lot.Length > 0) any = true;
            if (!any) return "LOT을 1개 이상 스캔하십시오.";

            for (int i = 0; i < slots.Count; i++)
            {
                var s = slots[i];
                if (s.Lot.Length == 0) continue;
                if (s.Info == null || !s.Info.Found) return Name(i) + " : SAP에 없는 LOT입니다.";
                if (s.Info.TargetMinutes <= 0) return Name(i) + " : 레시피가 없습니다. 전송할 수 없습니다.";
                int barrel;
                if (!int.TryParse(s.Barrel, out barrel) || barrel < BarrelMin || barrel > BarrelMax) return Name(i) + " : 바렐번호를 입력하십시오.";
            }
            for (int i = 0; i < slots.Count; i++)
                for (int j = i + 1; j < slots.Count; j++)
                    if (slots[i].Lot.Length > 0 && slots[j].Lot.Length > 0 && SameBarrel(slots[i], slots[j]))
                        return Name(i) + ", " + Name(j) + " 바렐번호가 같습니다.";

            int first = -1;
            for (int i = 0; i < slots.Count; i++)
            {
                if (slots[i].Lot.Length == 0) continue;
                if (first < 0) { first = i; targetMinutes = slots[i].Info.TargetMinutes; continue; }
                if (slots[i].Info.TargetMinutes != targetMinutes)
                    return "작업 조건이 다릅니다. (" + Name(first) + " " + TimeText.Format(targetMinutes) + " / " + Name(i) + " " + TimeText.Format(slots[i].Info.TargetMinutes) + ")";
            }
            for (int i = 0; i < slots.Count; i++)
                for (int j = i + 1; j < slots.Count; j++)
                    if (slots[i].Lot.Length > 0 && slots[i].Lot == slots[j].Lot) return Name(i) + ", " + Name(j) + " LOT이 같습니다.";
            return null;
        }

        public static string Name(int slot) { return "B" + (slot + 1); }

        private static bool SameBarrel(SlotInput a, SlotInput b)
        {
            int x, y;
            return int.TryParse(a.Barrel, out x) && int.TryParse(b.Barrel, out y) && x == y;
        }
    }
}
