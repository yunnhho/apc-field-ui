using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace CaliperMES.Data
{
    /// <summary>화면 확인·render용 샘플. 지금 10:42, 작업지시 WO-261203-007 진행 중(양품 136 / 240), 열린 박스 BX-0412, 미처리 불량 1건.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const string DayCode = "261203";
        private const int ExpiryDays = 180;           // 유효기간 = LOT 일자 + 180일 (LOT 라벨 정보 대신 샘플 규칙)
        private const int SecondsPerUnit = 118;       // 샘플 시각: 06:00 시작, 시리얼 한 개 약 118초
        private static readonly DateTime Today = new DateTime(2026, 12, 3);
        private static readonly DateTime Clock = new DateTime(2026, 12, 3, 10, 42, 18);
        private static readonly DateTime ToolCalibration = new DateTime(2026, 10, 30);   // 34일 경과 → 시작 점검에서 체크 불가
        private const int LastAssembled = 143, Op20Pending = 141, LeakNgOpen = 139, ReworkInProgress = 127;

        private readonly List<BomLine> _bom = new List<BomLine>
        {
            new BomLine("HSG-21", "하우징", 1, "HSG-21-L261101", 96, new DateTime(2026, 12, 3, 8, 2, 30), new DateTime(2027, 5, 1)),
            new BomLine("PST-48", "피스톤", 1, "PST-48-L260917", 84, new DateTime(2026, 12, 3, 9, 15, 48), new DateTime(2027, 3, 16)),
            new BomLine("GPN-10", "가이드 핀", 2, "GPN-10-L261029", 18, new DateTime(2026, 12, 3, 9, 48, 12), new DateTime(2027, 4, 27)),
            new BomLine("BLT-12", "브래킷 볼트", 2, "BLT-12-L261110", 62, new DateTime(2026, 12, 3, 9, 30, 7), new DateTime(2027, 5, 9)),
        };

        public string WorkerName(string badge)
        {
            return badge == "EMP-31207" ? "김민수" : badge == "EMP-80012" ? "박지훈" : badge == "EMP-80105" ? "이정호" : "";
        }

        // 샘플 규칙: 유효기간 = LOT 일자 + 180일. 실제는 MES가 LOT 라벨 정보의 유효기간 날짜를 준다.
        public DateTime? LotExpiryDate(string lot)
        {
            int at = lot.IndexOf("-L", StringComparison.Ordinal);
            DateTime made;
            if (at >= 0 && DateTime.TryParseExact(lot.Substring(at + 2), "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out made))
                return made.AddDays(ExpiryDays);
            return null;
        }

        public IList<LotUsageRow> LotUsage()
        {
            return new List<LotUsageRow>
            {
                new LotUsageRow("하우징 (HSG-21)", "HSG-21-L261101", 147),
                new LotUsageRow("피스톤 (PST-48)", "PST-48-L260902", 62),
                new LotUsageRow("피스톤 (PST-48)", "PST-48-L260917", 85),
                new LotUsageRow("가이드 핀 (GPN-10)", "GPN-10-L261015", 192),
                new LotUsageRow("가이드 핀 (GPN-10)", "GPN-10-L261029", 102),
                new LotUsageRow("브래킷 볼트 (BLT-12)", "BLT-12-L261026", 164),
                new LotUsageRow("브래킷 볼트 (BLT-12)", "BLT-12-L261110", 130),
            };
        }

        public DateTime Now() { return Clock; }
        public DateTime ToolCalibrationDate() { return ToolCalibration; }

        public WorkOrderRow CurrentOrder() { return TodayOrders().First(o => o.State == "진행"); }

        public IList<WorkOrderRow> TodayOrders()
        {
            return new List<WorkOrderRow>
            {
                Order("002", 180, "마감", "전송됨"), Order("003", 240, "마감", "전송됨"), Order("004", 120, "마감", "미전송"),
                Order("005", 240, "마감", "전송됨"), Order("006", 200, "마감", "전송됨"),
                Order("007", 240, "진행", ""), Order("008", 240, "대기", ""), Order("009", 160, "대기", ""),
            };
        }

        private static WorkOrderRow Order(string no, int qty, string state, string transmit)
        {
            return new WorkOrderRow("WO-" + DayCode + "-" + no, "58180-L1000", "프런트 캘리퍼 LH", qty, Today, state, transmit);
        }

        public IList<BomLine> Bom() { return _bom; }

        public OrderProgress Progress()
        {
            return new OrderProgress(147, 146, 142, 136, 10, 4, 128, 22, 2, 4, 4, 1, "BX-0412", 1);
        }

        public IList<MaterialEvent> MaterialLog()
        {
            return new List<MaterialEvent>
            {
                Log(10, 36, 2, "GPN-10", "GPN-10-L261029", "잔량 경고 · 20개 이하"),
                Log(9, 48, 12, "GPN-10", "GPN-10-L261029", "투입"),
                Log(9, 48, 2, "GPN-10", "GPN-10-L261015", "소진"),
                Log(9, 46, 30, "GPN-10", "GPN-10-L261029", "투입 거부 · 선입선출 위반"),
                Log(9, 44, 55, "GPN-10", "GPN-10-L261015", "잔량 경고 · 20개 이하"),
                Log(9, 30, 7, "BLT-12", "BLT-12-L261110", "투입"),
                Log(9, 29, 51, "BLT-12", "BLT-12-L261026", "반납 14개 · 불량 자재"),
                Log(9, 26, 40, "BLT-12", "BLT-12-L261026", "잔량 경고 · 20개 이하"),
                Log(9, 15, 48, "PST-48", "PST-48-L260917", "투입"),
                Log(9, 15, 31, "PST-48", "PST-48-L260902", "소진"),
                Log(9, 13, 20, "PST-48", "PST-48-L260902", "잔량 경고 · 20개 이하"),
                Log(9, 3, 41, "HSG-21", "HSG-21-L250214", "투입 거부 · 유효기간 지남"),
                Log(8, 44, 12, "PST-52", "PST-52-L260811", "투입 거부 · BOM에 없는 품번"),
                Log(8, 2, 30, "HSG-21", "HSG-21-L261101", "투입"),
                Log(8, 2, 11, "GPN-10", "GPN-10-L261015", "투입"),
                Log(8, 1, 58, "PST-48", "PST-48-L260902", "투입"),
                Log(8, 1, 40, "BLT-12", "BLT-12-L261026", "투입"),
                Log(8, 1, 22, "HSG-21", "HSG-21-L261020", "반납 3개 · 작업 시작 전 회수"),
                Log(7, 58, 9, "HSG-21", "HSG-21-L261020", "투입"),
            };
        }

        private static MaterialEvent Log(int h, int m, int s, string material, string lot, string kind)
        {
            return new MaterialEvent(new DateTime(2026, 12, 3, h, m, s), material, lot, kind);
        }

        // 최근 20개: 0143부터 거꾸로, OP20 대기 중인 0141은 빠진다. 경계값(8.0 / 12.0 kN, 42.50 / 42.80 mm, 122.0 N·m, 25 °)을 섞는다.
        public IList<AssemblyRecord> AssemblyHistory()
        {
            var list = new List<AssemblyRecord>();
            int i = 0;
            for (int n = LastAssembled; list.Count < 20; n--)
            {
                if (n == Op20Pending) continue;
                list.Add(BuildAssembly(n, i));
                i++;
            }
            return list;
        }

        private static AssemblyRecord BuildAssembly(int n, int i)
        {
            double force = 9.0 + (i * 7 % 25) / 10.0, depth = 42.55 + (i * 3 % 24) / 100.0;
            double torque1 = 110.0 + (i * 11 % 110) / 10.0, torque2 = 110.0 + (i * 17 % 105) / 10.0;
            int angle1 = 27 + i * 5 % 12, angle2 = 26 + i * 7 % 13;
            if (i == 0) { force = 10.4; depth = 42.66; torque1 = 118.2; angle1 = 31; torque2 = 122.0; angle2 = 25; }   // 현재 시리얼: 경계값 OK
            if (i == 3) force = Rules.ForceMin;
            if (i == 5) force = Rules.ForceMax;
            if (i == 6) depth = Rules.DepthMax;
            if (i == 9) depth = Rules.DepthMin;
            if (n == ReworkInProgress) angle1 = 41;   // OP20 NG → 재작업 처분됨
            var at = Clock.Date.AddHours(6).AddSeconds(n * SecondsPerUnit);
            return new AssemblyRecord(Serial(n), at, force, depth, torque1, angle1, torque2, angle2);
        }

        public IList<LeakRecord> LeakHistory()
        {
            // 0131은 시험 압력 10.4 bar로 무효 → 재시험(2회째)에서 OK
            int[] serial = { 139, 138, 137, 136, 135, 134, 133, 132, 131, 131, 130, 129, 128, 126, 125, 124, 123, 122, 120, 119, 117, 116 };
            int[] attempt = { 1, 1, 1, 1, 1, 1, 1, 1, 2, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1, 1 };
            double[] leak = { .62, .18, .43, .27, .50, .31, .12, .40, .22, .22, .35, .09, .29, .24, .16, .38, .21, .14, .33, .26, .19, .30 };
            double[] press = { 10.0, 9.9, 10.1, 10.2, 9.8, 10.0, 9.9, 10.1, 10.0, 10.4, 10.0, 9.9, 10.1, 10.0, 9.9, 10.2, 10.0, 9.9, 10.1, 10.0, 9.8, 10.1 };
            var list = new List<LeakRecord>();
            var at = new DateTime(2026, 12, 3, 10, 38, 44);
            for (int i = 0; i < serial.Length; i++)
            {
                list.Add(new LeakRecord(Serial(serial[i]), at, leak[i], press[i], attempt[i]));
                at = at.AddSeconds(-(73 + i * 11 % 37));
            }
            return list;
        }

        public IList<DefectRecord> Defects()
        {
            return DefectRows().Select(d => d.WithOrder(OrderOf(SerialNo(d.Serial)))).ToList();
        }

        // 샘플: 시리얼 번호 구간으로 어느 작업지시의 불량인지 정한다(이 작업지시 007은 41번부터).
        private static string OrderOf(int n) { return "WO-" + DayCode + (n >= 41 ? "-007" : n >= 21 ? "-006" : "-005"); }

        private static IList<DefectRecord> DefectRows()
        {
            return new List<DefectRecord>
            {
                new DefectRecord(Serial(LeakNgOpen), "OP30", "누설량", "0.62 cc/min", At(10, 38, 44), ""),
                new DefectRecord(Serial(ReworkInProgress), "OP20", "볼트 1 각도", "41 °", At(10, 5, 51), "재작업"),
                new DefectRecord(Serial(118), "OP10", "압입 깊이", "42.84 mm", At(9, 58, 30), "폐기"),
                new DefectRecord(Serial(105), "OP30", "누설량", "0.71 cc/min", At(9, 47, 10), "폐기"),
                new DefectRecord(Serial(98), "OP30", "누설량", "0.52 cc/min", At(9, 41, 2), "재작업"),
                new DefectRecord(Serial(89), "OP20", "볼트 2 각도", "24 °", At(9, 30, 22), "재작업"),
                new DefectRecord(Serial(77), "OP20", "볼트 1 토크", "123.5 N·m", At(9, 12, 5), "재작업"),
                new DefectRecord(Serial(63), "OP30", "누설량", "0.58 cc/min", At(8, 55, 47), "폐기"),
                new DefectRecord(Serial(52), "OP10", "압입력", "12.4 kN", At(8, 31, 40), "폐기"),
                new DefectRecord(Serial(41), "OP20", "볼트 2 토크", "106.8 N·m", At(8, 12, 19), "재작업"),
                new DefectRecord(Serial(38), "OP10", "압입력", "12.6 kN", At(8, 5, 12), "폐기"),
                new DefectRecord(Serial(35), "OP10", "압입 깊이", "42.46 mm", At(7, 55, 40), "재작업"),
                new DefectRecord(Serial(33), "OP20", "볼트 1 토크", "107.4 N·m", At(7, 41, 3), "재작업"),
                new DefectRecord(Serial(30), "OP20", "볼트 2 각도", "42 °", At(7, 33, 58), "재작업"),
                new DefectRecord(Serial(27), "OP30", "누설량", "0.66 cc/min", At(7, 19, 25), "폐기"),
                new DefectRecord(Serial(24), "OP30", "누설량", "0.53 cc/min", At(7, 8, 47), "재작업"),
                new DefectRecord(Serial(21), "OP10", "압입력", "7.6 kN", At(6, 59, 9), "폐기"),
                new DefectRecord(Serial(17), "OP20", "볼트 2 토크", "124.1 N·m", At(6, 48, 30), "폐기"),
                new DefectRecord(Serial(14), "OP20", "볼트 1 각도", "23 °", At(6, 37, 52), "재작업"),
                new DefectRecord(Serial(9), "OP30", "누설량", "0.58 cc/min", At(6, 24, 16), "재작업"),
                new DefectRecord(Serial(5), "OP10", "압입 깊이", "42.88 mm", At(6, 12, 41), "폐기"),
            };
        }

        private static DateTime At(int h, int m, int s) { return new DateTime(2026, 12, 3, h, m, s); }

        public BoxState CurrentBox()
        {
            return new BoxState("BX-0412", Enumerable.Range(121, 8).Select(Serial).ToArray());
        }

        public IList<string[]> ClosedBoxes()
        {
            var list = new List<string[]>();
            var at = new DateTime(2026, 12, 3, 10, 31, 20);
            for (int b = 411; b >= 386; b--)
            {
                list.Add(new[] { "BX-0" + b, Rules.BoxSize.ToString(), Rules.Time(at) });
                at = at.AddSeconds(-(530 + b * 37 % 190));
            }
            return list;
        }

        public string AssemblyBlockReason()
        {
            var empty = _bom.FirstOrDefault(b => b.Lot.Length == 0);
            if (empty != null) return "자재 미투입 · " + empty.Name;
            var gone = _bom.FirstOrDefault(b => b.Remaining <= 0);
            return gone == null ? null : "잔량 0 · " + gone.Name;
        }

        public string CheckMaterialScan(string code)
        {
            int at = code.IndexOf("-L", StringComparison.Ordinal);
            if (at < 0 || code.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal)) return "자재 LOT 바코드가 아닙니다 · " + code;
            string material = code.Substring(0, at);
            var line = _bom.FirstOrDefault(b => b.Code == material);
            if (line == null) return "BOM에 없는 품번 · " + material;
            var expiry = LotExpiryDate(code);
            if (expiry.HasValue && expiry.Value < Clock)
                return "유효기간 지난 LOT · " + code + " (" + Rules.Date(expiry.Value) + ")";
            if (line.Lot == code) return "이미 투입된 LOT · " + code;
            if (line.Lot.Length > 0 && line.Remaining > 0)
                return "선입선출 위반 · 이전 LOT " + line.Lot + " 잔량 " + Rules.Count(line.Remaining) + "개";
            return null;
        }

        public string CheckAssemblyScan(string serial)
        {
            int n = SerialNo(serial);
            if (n < 0) return "제품 시리얼이 아닙니다 · " + serial;
            return AssemblyHistory().Any(r => r.Serial == serial) ? "이미 완료 · " + serial : null;
        }

        public string CheckLeakScan(string serial)
        {
            int n = SerialNo(serial);
            if (n < 0) return "제품 시리얼이 아닙니다 · " + serial;
            if (n == Op20Pending || n > LastAssembled) return "OP20 미완료 · " + serial;
            if (n == ReworkInProgress) return "재작업 중 · " + serial;
            return LeakHistory().Any(r => r.Serial == serial && Rules.Leak(r.Leak, r.Pressure) != LeakVerdict.Invalid && Rules.Leak(r.Leak, r.Pressure) != LeakVerdict.Ng)
                ? "이미 완료 · " + serial : null;
        }

        public string CheckPackScan(string serial)
        {
            int n = SerialNo(serial);
            if (n < 0) return "제품 시리얼이 아닙니다 · " + serial;
            if (n == LeakNgOpen) return "누설 NG · 불량 처리 대기";
            if (n == ReworkInProgress) return "재시험 필요 · 재작업품";
            if (n == Op20Pending || n > 138) return "OP30 미완료 · " + serial;
            if (CurrentBox().Serials.Contains(serial)) return "이미 담음 · " + CurrentBox().BoxNo;
            return n < 129 ? "이미 포장 · BX-0409" : null;
        }

        public AssemblyRecord ReadAssembly(string serial) { return BuildAssembly(Math.Max(SerialNo(serial), 0), 4); }

        public LeakRecord ReadLeak(string serial) { return new LeakRecord(serial, Clock, 0.27, 10.0, 1); }

        public IList<string[]> SearchSerials(string kind, string key, DateTime from, DateTime to)
        {
            // 샘플은 어떤 조건이든 박스 BX-0409(0085~0096)의 시리얼을 돌려준다.
            return Enumerable.Range(85, 12).Reverse().Select(n => new[]
            {
                Serial(n), Rules.Time(Clock.Date.AddHours(6).AddSeconds(n * SecondsPerUnit)), "BX-0409", n == 89 ? "재작업 후 OK" : "OK"
            }).ToList();
        }

        public SerialDetail GetSerial(string serial)
        {
            int n = Math.Max(SerialNo(serial), 0);
            var t = Clock.Date.AddHours(6).AddSeconds(n * SecondsPerUnit);
            var rows = new List<string[]>
            {
                new[] { "OP10 압입", Rules.Time(t), "OK", "압입력 10.2 kN · 깊이 42.64 mm" },
            };
            if (n == 89)
            {
                rows.Add(new[] { "OP20 체결", Rules.Time(t.AddSeconds(40)), "NG", "볼트 2 각도 24 ° (하한 25) 미만" });
                rows.Add(new[] { "OP20 재작업", Rules.Time(t.AddMinutes(52)), "OK", "토크 115.4 / 119.0 N·m · 각도 33 / 31 °" });
            }
            else rows.Add(new[] { "OP20 체결", Rules.Time(t.AddSeconds(40)), "OK", "토크 116.8 / 120.2 N·m · 각도 30 / 34 °" });
            rows.Add(new[] { "OP30 누설", Rules.Time(t.AddMinutes(n == 89 ? 58 : 3)), "OK", "누설량 0.21 cc/min · 압력 10.0 bar" });
            var lots = _bom.Select(b => new[] { b.Name + " (" + b.Code + ")", b.Code + "-L2610" + (10 + n % 7).ToString("00") }).ToArray();
            return new SerialDetail(Serial(n), "WO-" + DayCode + "-007", "BX-0409", n == 89 ? "OP20 NG 1회 · 재작업 승인 박지훈 (EMP-80012) · 재작업 OK" : "없음",
                rows.ToArray(), lots);
        }

        public IList<string[]> SerialsByLot(string lot)
        {
            bool current = _bom.Any(b => b.Lot == lot);
            int top = current ? LastAssembled : 99;
            var list = new List<string[]>();
            for (int n = top; list.Count < 20; n--)
            {
                if (n == Op20Pending) continue;
                list.Add(new[] { Serial(n), Rules.Time(Clock.Date.AddHours(6).AddSeconds(n * SecondsPerUnit)), n == ReworkInProgress ? "재작업" : "OK" });
            }
            return list;
        }

        private static string Serial(int n) { return Rules.SerialPrefix + DayCode + "-" + n.ToString("0000"); }

        /// <summary>CP2-yyMMdd-nnnn 형식이면 뒤 4자리 번호, 아니면 -1.</summary>
        private static int SerialNo(string serial)
        {
            int n;
            string head = Rules.SerialPrefix + DayCode + "-";
            if (serial.StartsWith(head, StringComparison.Ordinal) && serial.Length == head.Length + 4
                && int.TryParse(serial.Substring(head.Length), out n)) return n;
            return -1;
        }
    }
}
