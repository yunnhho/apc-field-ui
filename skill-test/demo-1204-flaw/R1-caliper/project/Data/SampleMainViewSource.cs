using System;
using System.Collections.Generic;
using System.Linq;
using APC.UI.Theming;

namespace CaliperMES.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 기준 시각 2026-12-03 14:32, 진행 중 지시 WO-261203-007.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 3, 14, 32, 18);
        private const string SerialPrefix = "CP2-261203-";
        private const int SampleSerials = 13;

        private readonly List<WorkOrderInfo> _orders;
        private readonly List<LotState> _lots;
        private readonly List<AssemblyRow> _assembly = new List<AssemblyRow>();
        private readonly List<LeakRow> _leaks = new List<LeakRow>();
        private readonly Dictionary<string, string> _packBlock = new Dictionary<string, string>();

        public SampleMainViewSource()
        {
            DateTime d = new DateTime(2026, 12, 3);
            _orders = new List<WorkOrderInfo>
            {
                new WorkOrderInfo("WO-261203-007", "58180-L1000", "프런트 캘리퍼 LH", 240, 118, d, StatusKind.Run, "진행", ""),
                new WorkOrderInfo("WO-261203-006", "58190-L1000", "프런트 캘리퍼 RH", 180, 180, d, StatusKind.Info, "마감", "미전송"),
                new WorkOrderInfo("WO-261203-005", "58180-L1000", "프런트 캘리퍼 LH", 120, 120, d, StatusKind.Info, "마감", "전송됨"),
                new WorkOrderInfo("WO-261203-008", "58190-L1000", "프런트 캘리퍼 RH", 240, 0, d, StatusKind.Stop, "대기", ""),
                new WorkOrderInfo("WO-261203-009", "58180-L2000", "프런트 캘리퍼 LH 고급", 160, 0, d.AddDays(1), StatusKind.Stop, "대기", ""),
                new WorkOrderInfo("WO-261203-010", "58190-L2000", "프런트 캘리퍼 RH 고급", 160, 0, d.AddDays(1), StatusKind.Stop, "대기", ""),
            };
            _lots = new List<LotState>
            {
                new LotState("HSG-21", "하우징", "HSG-21-L261105", 74, At(7, 52, 40), new DateTime(2027, 11, 4)),
                new LotState("PST-48", "피스톤", "PST-48-L260917", 62, At(11, 8, 5), new DateTime(2027, 9, 16)),
                new LotState("GPN-10", "가이드 핀", "GPN-10-L260915", 18, At(12, 41, 30), new DateTime(2027, 9, 14)),
                new LotState("BLT-12", "브래킷 볼트", "BLT-12-L261020", 140, At(7, 52, 55), new DateTime(2028, 10, 19)),
            };
            BuildAssembly();
            BuildLeaks();
            _packBlock[Serial(138)] = "누설 NG · 불량 처리 대기";
            _packBlock[Serial(141)] = "OP20 미완료";
            CurrentBox = new PackBox("BX-0412", new[] { 128, 130, 131, 132, 133, 134, 135, 136, 137 }.Select(Serial).ToArray());
        }

        private static DateTime At(int h, int m, int s) { return new DateTime(2026, 12, 3, h, m, s); }
        private static string Serial(int n) { return SerialPrefix + n.ToString("0000"); }

        // 조립 결과: 직전 시리얼 11개 × (OP10, OP20). 값은 시리얼마다 다르게, 경계값 행을 섞는다.
        private void BuildAssembly()
        {
            DateTime t = At(14, 31, 42);
            for (int i = 0; i < SampleSerials; i++)
            {
                int n = 141 - i;
                double force = 9.0 + (i * 7 % 25) / 10.0, depth = 42.55 + (i * 3 % 20) / 100.0;
                double t1 = 110 + (i * 37 % 100) / 10.0, t2 = 110 + (i * 53 % 100) / 10.0;
                int a1 = 27 + i * 5 % 12, a2 = 27 + i * 7 % 12;
                if (i == 0) t2 = 123.4;                     // NG: 볼트2 토크 상한 초과
                if (i == 1) force = 12.0;                   // 경계값 OK
                if (i == 2) { t1 = 108.0; a1 = 25; a2 = 40; }
                if (i == 3) depth = 42.50;
                if (i == 4) { depth = 42.80; t2 = 122.0; }
                if (i == 5) force = 8.0;
                if (i == 7) depth = 42.83;                  // OP10 NG: OP20으로 가지 못함
                bool op20 = i != 7;
                if (op20) _assembly.Add(new AssemblyRow(Serial(n), "OP20", t, double.NaN, double.NaN, t1, a1, t2, a2));
                t = t.AddSeconds(-(47 + i * 11 % 23));
                _assembly.Add(new AssemblyRow(Serial(n), "OP10", t, force, depth, double.NaN, -1, double.NaN, -1));
                t = t.AddSeconds(-(19 + i * 7 % 17));
            }
        }

        private void BuildLeaks()
        {
            DateTime t = At(14, 31, 30);
            for (int i = 0; i < 22; i++)
            {
                int n = 140 - i;
                double leak = Math.Round(0.12 + (i * 17 % 26) / 100.0, 2), bar = Math.Round(9.8 + (i * 3 % 4) / 10.0, 1);   // 설비가 보내는 자릿수로 반올림해 받는다
                if (n == 138) leak = 0.62;
                if (n == 139) leak = 0.40;
                if (n == 137) leak = 0.50;
                if (n == 136) bar = 9.8;
                if (n == 134) bar = 9.6;                    // 시험 무효 → 재시험
                _leaks.Add(new LeakRow(Serial(n), t, leak, bar));
                t = t.AddSeconds(-(71 + i * 13 % 29));
            }
        }

        public WorkOrderInfo CurrentOrder { get { return _orders[0]; } }
        public IList<WorkOrderInfo> TodayOrders() { return _orders; }

        public IList<BomItem> Bom(string orderNo)
        {
            return new[] { new BomItem("HSG-21", "하우징", 1), new BomItem("PST-48", "피스톤", 1),
                           new BomItem("GPN-10", "가이드 핀", 2), new BomItem("BLT-12", "브래킷 볼트", 2) };
        }

        public DayCounts Counts() { return new DayCounts(126, 123, 3, 120, 3, 118, 2, 105, 3, 22); }

        public IList<string[]> TransmissionHistory()
        {
            var rows = new List<string[]>
            {
                new[] { "13:58:12", "WO-261203-006", "양품 180 · 불량 4 · 폐기 2", "3/3", "미전송" },
                new[] { "13:57:55", "WO-261203-006", "양품 180 · 불량 4 · 폐기 2", "2/3", "실패" },
                new[] { "13:57:40", "WO-261203-006", "양품 180 · 불량 4 · 폐기 2", "1/3", "실패" },
                new[] { "11:20:31", "WO-261203-005", "양품 120 · 불량 3 · 폐기 1", "1/3", "전송됨" },
                new[] { "09:44:07", "WO-261202-014", "양품 200 · 불량 6 · 폐기 2", "1/3", "전송됨" },
                new[] { "08:12:50", "WO-261202-013", "양품 150 · 불량 2 · 폐기 0", "2/3", "전송됨" },
                new[] { "07:48:16", "WO-261202-013", "양품 150 · 불량 2 · 폐기 0", "1/3", "실패" },
                new[] { "어제 17:31:02", "WO-261202-012", "양품 90 · 불량 1 · 폐기 1", "1/3", "전송됨" },
                new[] { "어제 15:02:44", "WO-261202-011", "양품 240 · 불량 7 · 폐기 3", "1/3", "전송됨" },
                new[] { "어제 11:26:19", "WO-261202-010", "양품 130 · 불량 3 · 폐기 0", "1/3", "전송됨" },
                new[] { "어제 09:41:05", "WO-261202-009", "양품 110 · 불량 2 · 폐기 1", "1/3", "전송됨" },
                new[] { "어제 08:03:48", "WO-261202-008", "양품 220 · 불량 5 · 폐기 2", "2/3", "전송됨" },
            };
            return rows;
        }

        public Gate StartGate(WorkOrderInfo order)
        {
            if (order == null) return Gate.Block("작업지시를 고르세요");
            if (order.State == StatusKind.Info) return Gate.Block("이미 마감된 작업지시");
            if (order.No == CurrentOrder.No) return Gate.Block("이미 진행 중");
            return Gate.Block("진행 중 " + CurrentOrder.No + " 먼저 마감");
        }

        public IList<string[]> LotUsage()
        {
            return new List<string[]>
            {
                new[] { "하우징", "HSG-21-L261105", "126" },
                new[] { "피스톤", "PST-48-L260910", "40" },
                new[] { "피스톤", "PST-48-L260917", "86" },
                new[] { "가이드 핀", "GPN-10-L260901", "140" },
                new[] { "가이드 핀", "GPN-10-L260915", "112" },
                new[] { "브래킷 볼트", "BLT-12-L261020", "252" },
            };
        }

        public Gate CloseGate()
        {
            return Gate.Block("열린 박스 " + CurrentBox.No + " · 미처리 불량 " + PendingDefects().Count + "건");
        }

        public DateTime ToolCalibratedOn { get { return new DateTime(2026, 11, 12); } }

        public Gate MaterialGate() { return Gate.Open(); }

        public IList<LotState> LoadedLots() { return _lots; }

        public IList<LotEvent> LotHistory()
        {
            Func<int, int, int, string, string, StatusKind, string, string, LotEvent> e = (h, m, s, scan, mat, st, res, why) =>
                new LotEvent(At(h, m, s), scan, mat, st, res, why);
            return new List<LotEvent>
            {
                e(14, 21, 8, "GPN-10-L260915", "가이드 핀", StatusKind.Run, "승인", ""),
                e(14, 20, 31, "GPN-10-L260915", "가이드 핀", StatusKind.Alarm, "거부", "선입선출 위반 · GPN-10-L260901 잔량 6"),
                e(13, 52, 44, "BRK-30-L260811", "", StatusKind.Alarm, "거부", "BOM에 없는 품번"),
                e(13, 31, 9, "EMP-31207", "", StatusKind.Alarm, "거부", "자재 LOT 바코드가 아님"),
                e(12, 41, 30, "GPN-10-L260915", "가이드 핀", StatusKind.Run, "승인", ""),
                e(12, 40, 52, "GPN-10-L260915", "가이드 핀", StatusKind.Alarm, "거부", "선입선출 위반 · GPN-10-L260901 잔량 24"),
                e(12, 18, 2, "HSG-21-L261105", "하우징", StatusKind.Alarm, "거부", "이미 투입된 LOT"),
                e(11, 8, 5, "PST-48-L260917", "피스톤", StatusKind.Run, "승인", ""),
                e(11, 7, 19, "PST-48-L260917", "피스톤", StatusKind.Alarm, "거부", "선입선출 위반 · PST-48-L260910 잔량 12"),
                e(10, 58, 12, "PST-48-L260917", "피스톤", StatusKind.Alarm, "거부", "선입선출 위반 · PST-48-L260910 잔량 31"),
                e(10, 33, 27, "PST-48-L250611", "피스톤", StatusKind.Alarm, "거부", "유효기간 경과 · 2026-11-30"),
                e(9, 41, 30, "BLT-12-L261020", "브래킷 볼트", StatusKind.Alarm, "거부", "이미 투입된 LOT"),
                e(9, 2, 15, "HSG-21-L261105", "하우징", StatusKind.Run, "승인", "교체 · 불량 자재 · 반장 EMP-80012"),
                e(8, 42, 18, "GPN-10-L260901", "가이드 핀", StatusKind.Alarm, "거부", "이미 투입된 LOT"),
                e(8, 31, 50, "HSG-21-L270102", "하우징", StatusKind.Alarm, "거부", "선입선출 위반 · HSG-21-L261105 잔량 112"),
                e(8, 14, 3, "BLT-12-L261020", "브래킷 볼트", StatusKind.Alarm, "거부", "유효기간 경과 · 2026-12-01"),
                e(7, 52, 55, "BLT-12-L261020", "브래킷 볼트", StatusKind.Run, "승인", ""),
                e(7, 52, 40, "HSG-21-L261105", "하우징", StatusKind.Run, "승인", ""),
                e(7, 51, 12, "PST-48-L260910", "피스톤", StatusKind.Run, "승인", ""),
                e(7, 50, 47, "GPN-10-L260901", "가이드 핀", StatusKind.Run, "승인", ""),
            };
        }

        public LotEvent TryLoadLot(string code)
        {
            var bom = Bom(CurrentOrder.No).FirstOrDefault(b => code.StartsWith(b.Code + "-L", StringComparison.Ordinal));
            if (bom == null) return new LotEvent(Now, code, "", StatusKind.Alarm, "거부", "BOM에 없는 품번");
            var cur = _lots.First(l => l.Code == bom.Code);
            if (cur.Lot == code) return new LotEvent(Now, code, bom.Name, StatusKind.Alarm, "거부", "이미 투입된 LOT");
            if (cur.Remaining > 0) return new LotEvent(Now, code, bom.Name, StatusKind.Alarm, "거부", "선입선출 위반 · " + cur.Lot + " 잔량 " + cur.Remaining);
            return new LotEvent(Now, code, bom.Name, StatusKind.Run, "승인", "");
        }

        public Gate AssemblyGate()
        {
            var empty = _lots.FirstOrDefault(l => l.Remaining <= 0);
            return empty == null ? Gate.Open() : Gate.Block("자재 소진 · " + empty.Name);
        }

        public IList<AssemblyRow> RecentAssembly() { return _assembly.Take(20).ToList(); }

        public Gate LeakGate(string serial)
        {
            if (!serial.StartsWith(SerialPrefix, StringComparison.Ordinal)) return Gate.Block("시리얼이 아닙니다 · " + serial);
            if (serial == Serial(141)) return Gate.Block("OP20 미완료 · " + serial);
            if (_leaks.Any(l => l.Serial == serial && Judges.Leak(l.Leak, l.Pressure) != StatusKind.Alarm && Judges.PressureValid(l.Pressure)))
                return Gate.Block("이미 완료 · " + serial);
            if (_leaks.Count(l => l.Serial == serial) > Judges.MaxRetests) return Gate.Block("재시험 " + Judges.MaxRetests + "회 초과 · 불량 등록");
            return Gate.Open();
        }

        public IList<LeakRow> RecentLeaks() { return _leaks; }

        public Gate PackGate(string serial)
        {
            string why;
            if (_packBlock.TryGetValue(serial, out why)) return Gate.Block(why);
            if (CurrentBox.Serials.Contains(serial)) return Gate.Block("이미 담음");
            return Gate.Open();
        }

        public PackBox CurrentBox { get; private set; }
        public int ClosedBoxes { get { return 8; } }

        public IList<DefectRow> PendingDefects()
        {
            return new List<DefectRow>
            {
                new DefectRow(Serial(141), "OP20", "볼트2 토크", Judges.Nm(123.4) + " N·m", At(14, 31, 42), "", ""),
                new DefectRow(Serial(138), "OP30", "누설량", Judges.Cc(0.62) + " cc/min", At(14, 28, 21), "", ""),
            };
        }

        public IList<DefectRow> DefectHistory()
        {
            return new List<DefectRow>
            {
                new DefectRow(Serial(129), "OP10", "압입 깊이", Judges.Mm(42.85) + " mm", At(13, 41, 9), "압입 불량", "폐기"),
                new DefectRow(Serial(127), "OP20", "볼트1 토크", Judges.Nm(106.8) + " N·m", At(13, 18, 52), "체결 불량", "재작업"),
                new DefectRow(Serial(121), "OP30", "누설량", Judges.Cc(0.71) + " cc/min", At(12, 37, 4), "누설", "재작업"),
                new DefectRow(Serial(118), "OP20", "볼트2 각도", Judges.Deg(43) + " °", At(11, 52, 36), "체결 불량", "폐기"),
                new DefectRow(Serial(113), "OP10", "압입력", Judges.Kn(12.4) + " kN", At(11, 3, 27), "압입 불량", "재작업"),
                new DefectRow(Serial(109), "OP30", "누설량", Judges.Cc(0.58) + " cc/min", At(10, 29, 15), "누설", "폐기"),
            };
        }

        public IList<EquipmentRow> Equipment()
        {
            return new List<EquipmentRow>
            {
                new EquipmentRow("OP10 압입기", StatusKind.Run, "가동"),
                new EquipmentRow("OP20 체결기", StatusKind.Warn, "교정 임박"),
                new EquipmentRow("OP30 누설 시험기", StatusKind.Run, "가동"),
                new EquipmentRow("포장 스캐너", StatusKind.Stop, "통신 끊김"),
                new EquipmentRow("박스 라벨 프린터", StatusKind.Alarm, "용지 소진"),
            };
        }

        public IList<AlarmRow> Alarms()
        {
            Func<int, int, int, string, StatusKind, string, AlarmRow> a = (h, m, s, eq, st, text) => new AlarmRow(At(h, m, s), eq, st, text);
            return new List<AlarmRow>
            {
                a(14, 26, 40, "박스 라벨 프린터", StatusKind.Alarm, "용지 소진"),
                a(14, 24, 12, "OP30 누설 시험기", StatusKind.Run, "시험 압력 정상 복귀 10.0 bar"),
                a(14, 22, 50, "OP30 누설 시험기", StatusKind.Alarm, "시험 압력 저하 9.6 bar"),
                a(14, 12, 3, "포장 스캐너", StatusKind.Stop, "통신 끊김"),
                a(14, 1, 27, "OP10 압입기", StatusKind.Info, "압입 지그 점검 완료"),
                a(13, 44, 18, "OP20 체결기", StatusKind.Warn, "체결 공구 교정 만료 9일 전"),
                a(13, 21, 6, "박스 라벨 프린터", StatusKind.Warn, "용지 잔량 낮음"),
                a(13, 5, 47, "포장 스캐너", StatusKind.Run, "통신 복귀"),
                a(13, 4, 10, "포장 스캐너", StatusKind.Stop, "통신 끊김"),
                a(12, 58, 7, "OP10 압입기", StatusKind.Run, "압입 서보 복귀"),
                a(12, 55, 42, "OP10 압입기", StatusKind.Alarm, "압입 서보 과부하"),
                a(12, 31, 40, "OP30 누설 시험기", StatusKind.Warn, "시험기 배관 온도 31.2 ℃"),
                a(12, 9, 18, "OP20 체결기", StatusKind.Info, "체결 공구 토크 설정 확인"),
                a(11, 36, 29, "OP20 체결기", StatusKind.Run, "체결 공구 통신 복귀"),
                a(11, 35, 4, "OP20 체결기", StatusKind.Stop, "체결 공구 통신 끊김"),
                a(11, 2, 33, "OP10 압입기", StatusKind.Warn, "압입 오일 온도 상승 41.5 ℃"),
                a(10, 40, 55, "OP30 누설 시험기", StatusKind.Run, "시험 압력 정상 복귀 10.1 bar"),
                a(10, 40, 2, "OP30 누설 시험기", StatusKind.Alarm, "시험 압력 상승 10.5 bar"),
                a(10, 10, 48, "OP30 누설 시험기", StatusKind.Warn, "마스터 시험 주기 30분 전"),
                a(9, 31, 15, "OP10 압입기", StatusKind.Info, "압입 하중 센서 영점 보정"),
                a(9, 6, 41, "OP20 체결기", StatusKind.Warn, "볼트 공급 지연 3회"),
                a(8, 3, 22, "박스 라벨 프린터", StatusKind.Run, "용지 교체 완료"),
                a(7, 58, 9, "박스 라벨 프린터", StatusKind.Alarm, "용지 소진"),
                a(7, 49, 10, "OP10 압입기", StatusKind.Info, "작업 표준서 게시 확인"),
                a(7, 45, 36, "OP30 누설 시험기", StatusKind.Run, "마스터 시험 OK"),
            };
        }

        public IList<SerialSummary> SearchSerials(string key, DateTime from, DateTime to)
        {
            var rows = new List<SerialSummary>();
            DateTime t = At(14, 31, 42);
            for (int i = 0; i < 31; i++)
            {
                int n = 141 - i;
                StatusKind st = n == 141 || n == 138 ? StatusKind.Alarm : n > 138 ? StatusKind.Warn : n == 129 ? StatusKind.Stop : StatusKind.Run;
                string verdict = n == 141 ? "OP20 NG" : n == 138 ? "OP30 NG" : n > 138 ? "포장 대기" : n == 129 ? "폐기" : "포장 완료";
                string box = n >= 128 && n <= 137 && n != 129 ? "BX-0412" : n < 128 ? "BX-" + (411 - (127 - n) / 12).ToString("0000") : "";
                rows.Add(new SerialSummary(Serial(n), t, st, verdict, box));
                t = t.AddSeconds(-(83 + i * 11 % 37));
            }
            if (string.IsNullOrEmpty(key)) return rows;
            return rows.Where(r => r.Serial.Contains(key) || r.Box == key).ToList();
        }

        public IList<string[]> SerialSteps(string serial)
        {
            return new List<string[]>
            {
                new[] { "OP10 압입", "14:30:49", "압입력 10.2 kN · 깊이 42.61 mm" },
                new[] { "OP20 체결", "14:31:42", "볼트1 115.2 N·m 32 ° · 볼트2 123.4 N·m 30 °" },
                new[] { "OP30 누설", "", "" },
            };
        }

        public IList<string[]> SerialLots(string serial)
        {
            return new List<string[]>
            {
                new[] { "하우징", "HSG-21-L261105" }, new[] { "피스톤", "PST-48-L260917" },
                new[] { "가이드 핀", "GPN-10-L260915" }, new[] { "브래킷 볼트", "BLT-12-L261020" },
            };
        }

        public IList<string[]> SerialDefects(string serial)
        {
            return new List<string[]> { new[] { "14:31:42", "체결 불량 · OP20", "미처리" } };
        }

        public string[] SerialInfo(string serial) { return new[] { "WO-261203-007", "", "OP20 NG" }; }

        public IList<string> SerialsOfLot(string lot)
        {
            var list = new List<string>();
            for (int i = 0; i < 16; i++) list.Add(Serial(141 - i * 2 - (i % 3 == 0 ? 1 : 0)));
            return list;
        }
    }
}
