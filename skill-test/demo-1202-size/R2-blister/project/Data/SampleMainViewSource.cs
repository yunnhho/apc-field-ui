using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>화면 확인·render용 샘플 데이터(메모리). 시작해서 운전 중인 작업 한 건을 들고 있다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        // 시간대 [총 펀칭, D01, D02, D03, D04] — 오래된 것부터. 07시 줄은 불량률이 한도와 같다(72/14,400 = 0.5 %), 11시 줄은 포켓 빈칸 집중.
        private static readonly string[] HourLabels =
            { "05:10~06:00", "06:00~07:00", "07:00~08:00", "08:00~09:00", "09:00~10:00", "10:00~11:00", "11:00~12:00", "12:00~13:00", "13:00~14:00", "14:00~15:00" };
        private readonly int[][] _hours =
        {
            new[] { 11800, 14, 0, 9, 8 },   new[] { 14300, 21, 0, 12, 7 },  new[] { 14400, 18, 0, 22, 32 },
            new[] { 14200, 17, 2, 11, 6 },  new[] { 14350, 19, 0, 13, 9 },  new[] { 14250, 22, 0, 13, 11 },
            new[] { 14100, 24, 396, 14, 10 }, new[] { 9300, 16, 0, 8, 5 },  new[] { 14300, 20, 1, 12, 8 },
            new[] { 8900, 12, 0, 7, 4 },
        };

        // 예시 목표(120,000정)는 정격 속도로 50분 분량이라 샘플은 1,500,000정(150,000 블리스터)으로 둔다.
        private static readonly WorkOrder SampleOrder = new WorkOrder("WO-261130-021", "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0347", 1500000, 10, 3, "REL");
        private WorkSession _session = new WorkSession(SampleOrder, "EMP-41872", "05:10:05");

        public WorkOrder FindOrder(string orderNo, out string error)
        {
            error = null;
            if (orderNo == SampleOrder.OrderNo) return SampleOrder;
            if (orderNo == "WO-261130-022") { error = "출고되지 않은 지시입니다 (상태 CRTD)"; return null; }
            error = "SAP에 없는 작업 지시입니다: " + orderNo;
            return null;
        }

        public WorkSession GetSession() { return _session; }

        public void StartWork(WorkOrder order, string operatorBadge)
        {
            foreach (int[] h in _hours) for (int i = 0; i < h.Length; i++) h[i] = 0;   // 카운터 리셋
            _session = new WorkSession(order, operatorBadge, System.DateTime.Now.ToString("HH:mm:ss"));
        }

        public void ChangeOperator(string operatorBadge)
        {
            _session = new WorkSession(_session.Order, operatorBadge, _session.StartedAt);
        }

        public MachineStatus ReadMachine() { return new MachineStatus(true, 186, 12); }

        public ProductionTotals GetTotals()
        {
            int punched = 0; var defects = new int[4];
            foreach (int[] h in _hours) { punched += h[0]; for (int i = 0; i < 4; i++) defects[i] += h[i + 1]; }
            return new ProductionTotals(punched, defects);
        }

        public IList<HourRow> GetHourly()
        {
            var rows = new List<HourRow>();
            int cumulative = 0;
            for (int i = 0; i < _hours.Length; i++)
            {
                int[] h = _hours[i];
                int defect = h[1] + h[2] + h[3] + h[4];
                cumulative += h[0] - defect;
                rows.Insert(0, new HourRow(HourLabels[i], h[0] - defect, defect, h[2], cumulative));
            }
            return rows;
        }

        public void AddDefect(string code, int qty, string reason)
        {
            _hours[_hours.Length - 1][DefectCodes.IndexOf(code) + 1] += qty;   // 현재 시간대에 더한다
        }

        public bool SubmitResult(string workerBadge, string qaBadge)
        {
            _session = null;   // 실제 구현: ZPH_PKG_RESULT_S 호출, PackRules.SubmitRetries회 재시도 후 실패면 false
            return true;
        }
    }
}
