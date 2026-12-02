using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>render·시연용 장면. 같은 화면을 네 가지 상태로 그린다.</summary>
    internal enum SampleScene { Normal, Empty, Overflow, Offline }

    /// <summary>화면 확인·render용 샘플 데이터. 시간대 값에서 카운터·불량 누계를 만들어 서로 맞춘다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        public const string SampleWorker = "EMP-41872";
        public const string LongProductName = "아세트아미노펜정 500mg 10정×3블리스터 수출용 영문 라벨 변경 포장 (중동 허가 제품)";

        private static readonly DateTime LastReceived = new DateTime(2026, 11, 30, 13, 58, 40);
        private OrderInfo _order;
        private string _worker;
        private bool _plcOnline = true, _sapOnline = true;
        private bool _receivedValues;
        private bool _running = true;
        private int _speed = 238, _slowMinutes;
        private DateTime _startedAt = new DateTime(2026, 11, 30, 2, 30, 0);
        private readonly int[] _manual = new int[4];
        private List<HourRow> _hours = new List<HourRow>();

        public SampleMainViewSource() : this(SampleScene.Normal) { }

        public SampleMainViewSource(SampleScene scene)
        {
            switch (scene)
            {
                case SampleScene.Empty:
                    _receivedValues = false;
                    break;
                case SampleScene.Overflow:
                    LoadOverflow();
                    break;
                case SampleScene.Offline:
                    LoadNormal();
                    _hours.RemoveAt(0);   // 진행 중이던 시간대는 값이 끊겨 비어 있다
                    _plcOnline = false; _sapOnline = false; _receivedValues = false;
                    break;
                default:
                    LoadNormal();
                    break;
            }
        }

        private static OrderInfo Order(string name)
        {
            return new OrderInfo("WO-261130-021", "AP500-30", name, "B2611-0347", 3000000, 10, 3, OrderInfo.ReleasedStatus);
        }

        private void LoadNormal()
        {
            _order = Order("아세트펜정 500mg 10정×3블리스터");
            _worker = SampleWorker;
            _receivedValues = true;
            // 최신이 앞. 02:30 시작 → 14시(진행 중) 줄까지. 11시 줄은 불량률이 한도(0.5 %)와 같다(14,000 중 70). 10시 줄에 포켓 빈칸 4건.
            _hours = new List<HourRow> { new HourRow(14, 0, 4720 - 14, 14, 0) };
            for (int h = 13; h >= 3; h--)
            {
                int punched = 13800 + (h * 53 % 7) * 90;
                int defect = (int)(punched * (0.0026 + (h * 3 % 4) * 0.0006));
                int empty = 0;
                if (h == 11) { punched = 14000; defect = 70; }
                if (h == 10) { defect = 63; empty = 4; }
                _hours.Add(new HourRow(h, 0, punched - defect, defect, empty));
            }
            _hours.Add(new HourRow(2, 30, 6900 - 21, 21, 0));
            SplitManual();
        }

        private void LoadOverflow()
        {
            _order = new OrderInfo("WO-261130-021", "AP500-30", LongProductName, "B2611-0347", 99999999, 10, 3, OrderInfo.ReleasedStatus);
            _worker = SampleWorker;
            _receivedValues = true;
            _slowMinutes = 14; _speed = 171;
            _startedAt = new DateTime(2026, 11, 30, 5, 0, 0);
            const int rows = 18, perHour = 55555;
            _hours = new List<HourRow>();
            int punchedSoFar = 0;
            for (int i = 0; i < rows; i++)
            {
                int punched = i == rows - 1 ? 999999 - punchedSoFar : perHour + (i * 37 % 11) * 20;
                punchedSoFar += punched;
                int defect = (int)(punched * (0.0046 + (i * 7 % 5) * 0.0003));
                _hours.Insert(0, new HourRow(5 + i, 0, punched - defect, defect, i % 5 == 3 ? 3 + i % 4 : 0));
            }
            SplitManual();
        }

        /// <summary>시간대 불량 합에서 비전(포켓 빈칸)을 빼고 나머지를 실링·인쇄·호일에 나눈다.</summary>
        private void SplitManual()
        {
            int manual = 0;
            foreach (HourRow h in _hours) manual += h.Defect - h.EmptyPocket;
            _manual[0] = manual * 49 / 100;
            _manual[2] = manual * 33 / 100;
            _manual[3] = manual - _manual[0] - _manual[2];
        }

        public WorkSnapshot Read()
        {
            Counter counter = null;
            if (_receivedValues && _order != null)
            {
                int punched = 0, vision = 0;
                foreach (HourRow h in _hours) { punched += h.Punched; vision += h.EmptyPocket; }
                counter = new Counter(punched, vision, _running, _speed, _slowMinutes);
            }
            return new WorkSnapshot(_order, _worker, _plcOnline, _sapOnline, counter, (int[])_manual.Clone(), _hours, _plcOnline ? (DateTime?)null : LastReceived);
        }

        public OrderInfo FindOrder(string workOrder)
        {
            if (workOrder == "WO-261130-022")
                return new OrderInfo(workOrder, "AP500-30", "아세트펜정 500mg 10정×3블리스터", "B2611-0351", 1200000, 10, 3, "CRTD");
            return Order("아세트펜정 500mg 10정×3블리스터");
        }

        public void StartWork(OrderInfo order, string workerBadge)
        {
            _order = order; _worker = workerBadge; _startedAt = DateTime.Now;
            _hours = new List<HourRow>();
            for (int i = 0; i < _manual.Length; i++) _manual[i] = 0;
            _receivedValues = true; _running = true;
        }

        public void ChangeWorker(string workerBadge) { _worker = workerBadge; }

        public void AddDefect(DefectType type, int quantity, string reason)
        {
            int index = Array.IndexOf(DefectType.All, type);
            _manual[index] = Math.Max(0, _manual[index] + quantity);
        }

        public CloseSummary GetCloseSummary()
        {
            WorkSnapshot s = Read();
            if (s.Order == null || s.Counter == null) return null;
            int punched = s.Counter.TotalPunched, defects = s.DefectTotal;
            return new CloseSummary(s.Order, punched - defects, defects, punched, RateRule.IsOver(defects, punched), _startedAt);
        }

        public CloseResult Close(string workerBadge, string qaBadge)
        {
            bool sent = _sapOnline;   // 실제는 ZPH_PKG_RESULT_S 3회 재시도 뒤 결과
            _order = null; _worker = null; _receivedValues = false;
            _hours = new List<HourRow>();
            for (int i = 0; i < _manual.Length; i++) _manual[i] = 0;
            return new CloseResult(sent);
        }
    }
}
