using System;
using System.Collections.Generic;
using System.Linq;

namespace ShipPalletCheck.Data
{
    /// <summary>
    /// 화면 확인·render용 샘플 데이터(상태를 들고 있어 스캔·마감이 실제처럼 이어진다).
    /// 샘플 상황: SO-261203-0087, 6개 품목 88박스. 팔레트 2개 마감(48박스), 3번째 PL-30418 적재 중(11박스, 저울 +2.5 % → NG).
    /// </summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string OrderNo = "SO-261203-0087";
        private const string CustomerCode = "1100", CustomerName = "○○자동차 아산 2공장", Dock = "D-1";
        private const int LogRows = 13;
        private static readonly string[] Parts = { "86510-2T000", "86520-2T000", "86590-2T100", "86611-2T000", "86841-2T000", "86930-2T200" };
        private static readonly string[] Names = { "프런트 범퍼 브래킷", "리어 범퍼 브래킷", "범퍼 지지 레일", "휠 아치 몰딩", "립 스포일러 브래킷", "번호판 마운트" };
        private static readonly int[] OrderBoxes = { 24, 18, 12, 16, 10, 8 };
        private static readonly int[] QtyPerBox = { 20, 20, 40, 10, 25, 50 };
        private static readonly decimal[] BoxKg = { 12.4m, 11.8m, 7.6m, 14.2m, 9.0m, 6.8m };
        private static readonly int[] SerialBase = { 4187, 2210, 9031, 1502, 7740, 3305 };
        private static readonly string[] CustomerNames = { CustomerName, "○○자동차 울산 1공장", "△△모터스 광주공장", "□□상용차 전주공장" };
        private static readonly string[] Workers = { "EMP-52031", "EMP-52117", "EMP-52264" };

        private sealed class Box { public string Code; public int Part; public string Pallet; public DateTime At; }
        private sealed class PalletState { public string No; public bool Closed; public decimal? MeasuredKg; public DateTime? LabelTime; }

        private readonly DateTime _now = new DateTime(2026, 12, 3, 15, 8, 40);
        private readonly List<Box> _boxes = new List<Box>();
        private readonly List<PalletState> _pallets = new List<PalletState>();
        private readonly List<ScanLogRow> _log = new List<ScanLogRow>();
        private readonly List<ShipHistoryRow> _history = new List<ShipHistoryRow>();
        private readonly int[] _serial = (int[])SerialBase.Clone();
        private bool _hasOrder;
        private decimal _scaleKg;
        private ScanResult _lastScan;
        private bool _printerFault;

        public SampleMainViewSource()
        {
            SeedHistory();
            SeedInProgress();
        }

        public DateTime Now { get { return _now; } }

        public ShipOrder GetOrder()
        {
            if (!_hasOrder) return null;
            var items = new List<ShipItem>();
            for (int i = 0; i < Parts.Length; i++)
                items.Add(new ShipItem(Parts[i], Names[i], OrderBoxes[i], QtyPerBox[i], BoxKg[i], _boxes.Count(b => b.Part == i)));
            return new ShipOrder(OrderNo, CustomerCode, CustomerName, Dock, _now.Date.AddHours(15).AddMinutes(30), items);
        }

        public PalletInfo GetOpenPallet()
        {
            var p = _pallets.FirstOrDefault(x => !x.Closed);
            return p == null ? null : ToInfo(p);
        }

        public IList<PalletInfo> GetPallets() { return _pallets.Select(ToInfo).ToList(); }
        public ScanResult GetLastScan() { return _lastScan; }
        public IList<ScanLogRow> GetScanLog() { return _log.ToList(); }

        public ScanResult Scan(string code)
        {
            ScanResult r = Handle(code);
            _lastScan = r;
            return r;
        }

        public ScaleReading ReadScale() { return new ScaleReading(_scaleKg, true, 0); }

        public ActionResult ClosePallet(string workerBadge)
        {
            var open = _pallets.FirstOrDefault(x => !x.Closed);
            if (open == null) return new ActionResult(false, "열린 팔레트가 없습니다.");
            if (!ShipRules.IsWorker(workerBadge)) return new ActionResult(false, "작업자 사원증이 필요합니다.");
            if (!ShipRules.WeightOk(_scaleKg, ToInfo(open).CalcKg)) return new ActionResult(false, "중량 차이가 허용 범위 밖입니다.");
            open.Closed = true; open.MeasuredKg = _scaleKg; open.LabelTime = _now;
            return _printerFault ? new ActionResult(false, "라벨 프린터 오류", true) : new ActionResult(true, "라벨 발행");
        }

        public ActionResult ReprintLabel()
        {
            _printerFault = false;
            return new ActionResult(true, "라벨 발행");
        }

        public ShipCloseInfo GetShipCloseInfo()
        {
            var open = _pallets.FirstOrDefault(x => !x.Closed);
            return new ShipCloseInfo(GetOrder(), _pallets.Count, open == null ? null : open.No, _now);
        }

        public ActionResult CloseShipment(string workerBadge, string foremanBadge)
        {
            var order = GetOrder();
            if (order == null) return new ActionResult(false, "진행 중인 출하 지시가 없습니다.");
            if (_pallets.Any(p => !p.Closed)) return new ActionResult(false, "열린 팔레트가 있습니다.");
            bool partial = order.Items.Any(i => i.ScannedBoxes < i.OrderBoxes);
            if (partial && (!ShipRules.PartialShipAllowed || !ShipRules.IsForeman(foremanBadge))) return new ActionResult(false, "부분 출하는 반장 승인이 필요합니다.");
            // ZSD_SHIP_RESULT_S 전송: 샘플은 항상 성공. 실제는 3회 재시도 후 Sent=false로 이력에 남긴다.
            _history.Insert(0, new ShipHistoryRow(OrderNo, CustomerName, Dock, _pallets.Count, _boxes.Count, _now, workerBadge, true));
            _hasOrder = false; _boxes.Clear(); _pallets.Clear(); _log.Clear(); _lastScan = null; _scaleKg = 0m;
            return new ActionResult(true, "ERP 전송 완료");
        }

        public IList<string> GetCustomerNames() { return CustomerNames; }

        public IList<ShipHistoryRow> QueryHistory(DateTime from, DateTime to, string customerName)
        {
            return _history.Where(h => h.ClosedAt.Date >= from.Date && h.ClosedAt.Date <= to.Date
                && (string.IsNullOrEmpty(customerName) || h.CustomerName == customerName))
                .OrderByDescending(h => h.ClosedAt).ToList();
        }

        public IList<PalletHistoryRow> GetHistoryPallets(string orderNo)
        {
            var row = _history.FirstOrDefault(h => h.OrderNo == orderNo);
            var list = new List<PalletHistoryRow>();
            if (row == null) return list;
            int seed = int.Parse(orderNo.Substring(10));
            int left = row.BoxCount;
            for (int i = 0; i < row.PalletCount; i++)
            {
                int boxes = i == row.PalletCount - 1 ? left : ShipRules.MaxBoxesPerPallet;
                left -= boxes;
                decimal kg = Math.Round(boxes * 11.6m + ShipRules.EmptyPalletKg + (i * 37 % 9 - 4) / 10m, 1);
                list.Add(new PalletHistoryRow("PL-" + (30000 + seed * 5 + i), boxes, kg, row.ClosedAt.AddMinutes(-22 * (row.PalletCount - 1 - i))));
            }
            return list;
        }

        public ActionResult Resend(string orderNo)
        {
            for (int i = 0; i < _history.Count; i++)
            {
                var h = _history[i];
                if (h.OrderNo != orderNo) continue;
                _history[i] = new ShipHistoryRow(h.OrderNo, h.CustomerName, h.Dock, h.PalletCount, h.BoxCount, h.ClosedAt, h.Worker, true);
                return new ActionResult(true, "ERP 전송 완료");
            }
            return new ActionResult(false, "출하 지시를 찾을 수 없습니다.");
        }

        // ---- 스캔 처리 ----
        private ScanResult Handle(string code)
        {
            if (code.StartsWith("SO-", StringComparison.Ordinal)) return ScanOrder(code);
            if (code.StartsWith("PL-", StringComparison.Ordinal)) return ScanPallet(code);
            if (code.StartsWith("BX-", StringComparison.Ordinal)) return ScanBox(code);
            if (code.StartsWith(ShipRules.BadgePrefix, StringComparison.Ordinal)) return new ScanResult(code, false, "사원증은 마감 창에서 스캔합니다");
            return new ScanResult(code, false, "알 수 없는 바코드 · " + code);
        }

        private ScanResult ScanOrder(string code)
        {
            if (_hasOrder) return new ScanResult(code, false, "진행 중 출하 지시 " + OrderNo + " · 먼저 출하 마감");
            if (code != OrderNo) return new ScanResult(code, false, "ERP에 없는 출하 지시 · " + code);
            _hasOrder = true;
            return new ScanResult(code, true, code + " 접수 · " + CustomerName);
        }

        private ScanResult ScanPallet(string code)
        {
            if (!_hasOrder) return new ScanResult(code, false, "출하 지시 스캔 필요");
            var open = _pallets.FirstOrDefault(x => !x.Closed);
            if (open != null && open.No == code) return new ScanResult(code, true, code + " 적재 중");
            if (open != null) return new ScanResult(code, false, "열린 팔레트 " + open.No + " · 먼저 마감");
            if (_pallets.Any(x => x.No == code)) return new ScanResult(code, false, "이미 마감한 팔레트 · " + code);
            _pallets.Add(new PalletState { No = code });
            _scaleKg = ShipRules.EmptyPalletKg;
            return new ScanResult(code, true, code + " 열림 · " + CustomerName);
        }

        private ScanResult ScanBox(string code)
        {
            var order = GetOrder();
            if (order == null) return Reject(code, "", "", "출하 지시 스캔 필요");
            var open = _pallets.FirstOrDefault(x => !x.Closed);
            if (open == null) return Reject(code, "", "", "팔레트를 먼저 스캔");
            int dash = code.LastIndexOf('-');
            string part = dash > 3 ? code.Substring(3, dash - 3) : "";
            int idx = Array.IndexOf(Parts, part);
            if (_boxes.Any(b => b.Code == code) || _log.Any(l => l.Accepted && l.Code == code)) return Reject(code, part, open.No, "이미 스캔한 박스");
            if (idx < 0) return Reject(code, part, open.No, "지시에 없는 품번 · " + part);
            if (order.Items[idx].RemainingBoxes == 0) return Reject(code, part, open.No, "수량 초과 · " + part + " 지시 " + OrderBoxes[idx] + "박스 완료");
            if (_boxes.Count(b => b.Pallet == open.No) >= ShipRules.MaxBoxesPerPallet) return Reject(code, part, open.No, "팔레트 24박스 가득 · 마감 필요");
            _boxes.Add(new Box { Code = code, Part = idx, Pallet = open.No, At = _now });
            _log.Insert(0, new ScanLogRow(_now, code, part, open.No, true, "적재"));
            _scaleKg += BoxKg[idx];
            return new ScanResult(code, true, Names[idx] + " · " + open.No);
        }

        private ScanResult Reject(string code, string part, string pallet, string reason)
        {
            _log.Insert(0, new ScanLogRow(_now, code, part, pallet, false, reason));
            return new ScanResult(code, false, reason);
        }

        private PalletInfo ToInfo(PalletState p)
        {
            var parts = _boxes.Where(b => b.Pallet == p.No).Select(b => Parts[b.Part]).ToList();
            var kg = new Dictionary<string, decimal>();
            var names = new Dictionary<string, string>();
            for (int i = 0; i < Parts.Length; i++) { kg[Parts[i]] = BoxKg[i]; names[Parts[i]] = Names[i]; }
            return new PalletInfo(p.No, CustomerName, p.Closed, parts, kg, names, p.MeasuredKg, p.LabelTime);
        }

        // ---- 샘플 데이터 ----
        private void SeedInProgress()
        {
            _hasOrder = true;
            int[] partOrder = Enumerable.Repeat(0, 24).Concat(Enumerable.Repeat(1, 18)).Concat(Enumerable.Repeat(2, 6)).ToArray();
            AddPallet("PL-30415", partOrder.Take(24).ToArray(), new DateTime(2026, 12, 3, 13, 12, 0), 83, 316.9m, new DateTime(2026, 12, 3, 13, 48, 12));
            AddPallet("PL-30416", partOrder.Skip(24).ToArray(), new DateTime(2026, 12, 3, 13, 52, 0), 96, 281.52m, new DateTime(2026, 12, 3, 14, 31, 5));
            AddPallet("PL-30418", new[] { 2, 2, 3, 3, 3, 3, 3, 3, 3, 3, 3 }, new DateTime(2026, 12, 3, 14, 44, 0), 117, null, null);
            _scaleKg = 165.1m;

            var events = new List<ScanLogRow>();
            foreach (var b in _boxes) events.Add(new ScanLogRow(b.At, b.Code, Parts[b.Part], b.Pallet, true, "적재"));
            events.Add(new ScanLogRow(new DateTime(2026, 12, 3, 15, 1, 48), "BX-86510-2T000-004251", Parts[0], "PL-30418", false, "수량 초과 · 86510-2T000 지시 24박스 완료"));
            events.Add(new ScanLogRow(new DateTime(2026, 12, 3, 14, 57, 10), _boxes[_boxes.Count - 5].Code, Parts[3], "PL-30418", false, "이미 스캔한 박스"));
            events.Add(new ScanLogRow(new DateTime(2026, 12, 3, 14, 52, 31), "BX-86100-3A000-002217", "86100-3A000", "PL-30418", false, "지시에 없는 품번 · 86100-3A000"));
            _log.AddRange(events.OrderByDescending(e => e.At).Take(LogRows));
            var last = _boxes[_boxes.Count - 1];
            _lastScan = new ScanResult(last.Code, true, Names[last.Part] + " · " + last.Pallet);
        }

        private void AddPallet(string no, int[] partIdx, DateTime start, int stepSeconds, decimal? measured, DateTime? label)
        {
            var at = start;
            for (int i = 0; i < partIdx.Length; i++)
            {
                at = at.AddSeconds(stepSeconds + i * 7 % 13);
                int p = partIdx[i];
                _serial[p] += 1 + i % 3;
                _boxes.Add(new Box { Code = "BX-" + Parts[p] + "-" + _serial[p].ToString("000000"), Part = p, Pallet = no, At = at });
            }
            _pallets.Add(new PalletState { No = no, Closed = measured.HasValue, MeasuredKg = measured, LabelTime = label });
        }

        private void SeedHistory()
        {
            for (int d = 2; d >= 0; d--)
            {
                DateTime day = _now.Date.AddDays(-d);
                int count = d == 0 ? 23 : 9;
                for (int k = 0; k < count; k++)
                {
                    int pallets = 2 + (k * 3 + d) % 4;
                    int boxes = pallets * ShipRules.MaxBoxesPerPallet - (k * 5 + d * 2) % 17;
                    DateTime closed = day.AddHours(d == 0 ? 15 : 17).AddMinutes(2 - k * 19 - k * k % 5).AddSeconds(17 + k * 11 % 40);
                    bool sent = !((d == 0 && k == 3) || (d == 1 && k == 2));
                    int no = d == 0 ? 86 - k : 80 - d * 11 - k;
                    _history.Add(new ShipHistoryRow("SO-" + day.ToString("yyMMdd") + "-" + no.ToString("0000"), CustomerNames[(k + d) % CustomerNames.Length], Dock,
                        pallets, boxes, closed, Workers[(k + d) % Workers.Length], sent));
                }
            }
        }
    }
}
