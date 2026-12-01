using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 진행 중 지시 1건(불량률 한도 초과, 속도 저하, 포장기 운전 중).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string SampleOrderNo = "WO-261130-021";
        private const string NotReleasedOrderNo = "WO-261130-019";

        // 샘플 SAP 목표는 1,600,000정(=160,000 블리스터): 240/분 기준 약 11시간 분량
        private static readonly WorkOrder SampleOrder = new WorkOrder(SampleOrderNo, "AP500-30",
            "아세트펜정 500mg 10정×3블리스터", "B2611-0347", 1600000, 10, 3);

        private WorkOrder _order = SampleOrder;
        private string _worker = "EMP-41872";
        private string _unsent = "WO-261129-014";   // 샘플: 직전 지시의 SAP 전송 실패가 남아 있음
        private readonly List<HourSlot> _slots = new List<HourSlot>
        {
            new HourSlot("06:30~07:00", 7100,  new[] { 22, 0, 9, 4 }),
            new HourSlot("07:00~08:00", 14400, new[] { 38, 0, 20, 9 }),
            new HourSlot("08:00~09:00", 14000, new[] { 40, 0, 22, 8 }),   // 불량률 정확히 0.5 %: 정상
            new HourSlot("09:00~10:00", 14350, new[] { 52, 0, 24, 12 }),
            new HourSlot("10:00~11:00", 14200, new[] { 50, 0, 22, 10 }),
            new HourSlot("11:00~12:00", 14300, new[] { 55, 3, 24, 13 }),  // 포켓 빈칸 3건
            new HourSlot("12:00~13:00", 13900, new[] { 46, 0, 21, 11 }),
            new HourSlot("13:00~14:00", 14100, new[] { 48, 0, 22, 10 }),
            new HourSlot("14:00~15:00", 5900,  new[] { 60, 0, 15, 8 }),
        };

        public Snapshot GetSnapshot()
        {
            return new Snapshot(_order, _worker, _order != null, _order == null ? 0 : 182, _order == null ? 0 : 12, _slots.ToArray(), _unsent);
        }

        public string CheckOrder(string orderNo)
        {
            if (_order != null) return "진행 중인 작업 지시가 있습니다 (" + _order.OrderNo + "). 먼저 실적을 마감하세요.";
            if (orderNo == NotReleasedOrderNo) return "출고되지 않은 작업 지시입니다 (상태 REL 아님): " + orderNo;
            if (orderNo != SampleOrderNo) return "SAP에서 찾을 수 없는 작업 지시입니다: " + orderNo;
            return null;
        }

        public string StartOrder(string orderNo, string badge)
        {
            string error = CheckOrder(orderNo);
            if (error != null) return error;
            _order = SampleOrder;
            _worker = badge;
            _slots.Clear();
            _slots.Add(new HourSlot(System.DateTime.Now.ToString("HH:mm") + "~" + System.DateTime.Now.AddHours(1).ToString("HH:00"), 0, new[] { 0, 0, 0, 0 }));
            return null;
        }

        public string AddDefect(string code, int quantity, string reason)
        {
            int index = System.Array.FindIndex(DefectType.All, t => t.Code == code);
            if (index < 0 || DefectType.All[index].Auto) return "작업자가 입력할 수 없는 불량 유형입니다.";
            HourSlot last = _slots[_slots.Count - 1];
            int[] d = (int[])last.Defects.Clone();
            if (d[index] + quantity < 0) return "정정 수량이 현재 집계(" + d[index] + ")보다 큽니다.";
            d[index] += quantity;
            _slots[_slots.Count - 1] = new HourSlot(last.Label, last.Punched, d);
            return null;
        }

        public string CloseOrder(string worker, string qa)
        {
            _order = null;
            _worker = "";
            _slots.Clear();
            return null;
        }
    }
}
