using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using APC.UI.Theming;

namespace CaliperMES.Data
{
    /// <summary>화면 확인·render용 샘플 데이터 (2026-12-03 14:32 기준, WO-261203-007 진행 중).</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private static readonly DateTime Day = new DateTime(2026, 12, 3);
        private static readonly Regex SerialFormat = new Regex(@"^CP2-\d{6}-\d{4}$");
        private static readonly Regex LotFormat = new Regex(@"^([A-Z]+-\d+)-L(\d{2})(\d{2})(\d{2})$");
        private const int LotShelfDays = 180;   // 샘플: 유효기간 = LOT 생산일 + 180일 (실제는 LOT 라벨 정보)

        private readonly Random _random = new Random(11);
        private readonly List<AssemblyResult> _assembly = new List<AssemblyResult>();
        private readonly List<LeakResult> _leak = new List<LeakResult>();
        private readonly List<string[]> _openDefects = new List<string[]>();
        private readonly List<string[]> _defectHistory = new List<string[]>();
        private readonly List<BomLine> _bom = new List<BomLine>();
        private readonly List<string> _boxSerials = new List<string>();
        private readonly List<WorkOrderInfo> _orders = new List<WorkOrderInfo>();
        private int _good = 96;

        public SampleMainViewSource()
        {
            _orders.Add(new WorkOrderInfo("WO-261203-004", "58190-L1000", "프런트 캘리퍼 RH", 160, "2026-12-03", "마감", "전송됨"));
            _orders.Add(new WorkOrderInfo("WO-261203-005", "58180-L1000", "프런트 캘리퍼 LH", 200, "2026-12-03", "마감", "미전송"));
            _orders.Add(new WorkOrderInfo("WO-261203-006", "58190-L2000", "프런트 캘리퍼 RH 고성능", 150, "2026-12-03", "마감", "전송됨"));
            _orders.Add(new WorkOrderInfo("WO-261203-007", "58180-L1000", "프런트 캘리퍼 LH", 240, "2026-12-03", "진행", ""));
            _orders.Add(new WorkOrderInfo("WO-261203-008", "58190-L1000", "프런트 캘리퍼 RH", 180, "2026-12-03", "대기", ""));
            _orders.Add(new WorkOrderInfo("WO-261203-009", "58180-L2000", "프런트 캘리퍼 LH 고성능", 120, "2026-12-04", "대기", ""));
            _orders.Add(new WorkOrderInfo("WO-261203-010", "58190-L2000", "프런트 캘리퍼 RH 고성능", 96, "2026-12-04", "대기", ""));
            _orders.Add(new WorkOrderInfo("WO-261203-011", "58180-L1000", "프런트 캘리퍼 LH", 144, "2026-12-05", "대기", ""));

            _bom.Add(new BomLine("하우징", "HSG-21", 1, "HSG-21-L261105", 132, At(8, 12, 41), new DateTime(2027, 5, 4)));
            _bom.Add(new BomLine("피스톤", "PST-48", 1, "PST-48-L260917", 132, At(8, 15, 2), new DateTime(2027, 3, 16)));
            _bom.Add(new BomLine("가이드 핀", "GPN-10", 2, "GPN-10-L261020", 18, At(8, 15, 40), new DateTime(2027, 4, 18)));
            _bom.Add(new BomLine("브래킷 볼트", "BLT-12", 2, "BLT-12-L261111", 196, At(8, 16, 25), new DateTime(2027, 5, 10)));

            BuildAssembly();
            BuildLeak();

            _openDefects.Add(new[] { "CP2-261203-0141", "OP20", "토크 B2 상한 초과", "123.4 N·m", "14:31:40", "처분 대기" });
            _openDefects.Add(new[] { "CP2-261203-0138", "OP30", "누설량 상한 초과", "0.62 cc/min", "14:30:41", "처분 대기" });
            _openDefects.Add(new[] { "CP2-261203-0121", "OP20", "토크 B1 하한 미달", "106.8 N·m", "13:58:12", "재작업 승인 대기" });
            _openDefects.Add(new[] { "CP2-261203-0097", "OP10", "압입력 상한 초과", "12.4 kN", "11:42:35", "처분 대기" });

            _defectHistory.Add(new[] { "13:41:08", "CP2-261203-0102", "OP20", "체결 불량", "재작업", "EMP-80001" });
            _defectHistory.Add(new[] { "13:12:40", "CP2-261203-0089", "OP10", "압입 불량", "폐기", "" });
            _defectHistory.Add(new[] { "12:26:15", "CP2-261203-0075", "OP20", "체결 불량", "재작업", "EMP-80001" });
            _defectHistory.Add(new[] { "10:51:02", "CP2-261203-0066", "OP30", "누설", "폐기", "" });
            _defectHistory.Add(new[] { "09:37:49", "CP2-261203-0031", "OP30", "외관", "폐기", "" });
            // 이른 시간 처리 이력(샘플 18건)
            string[] procs = { "OP10", "OP20", "OP10", "OP30", "OP20", "OP10", "OP20", "OP10", "OP30", "OP20", "OP10", "OP20", "OP30", "OP10", "OP20", "OP20", "OP10", "OP30" };
            for (int i = 0; i < procs.Length; i++)
            {
                string p = procs[i];
                string type = p == "OP10" ? "압입 불량" : p == "OP20" ? "체결 불량" : i % 2 == 0 ? "누설" : "외관";
                bool rework = i % 3 == 0 && p != "OP30";
                DateTime at = Day.AddHours(9).AddMinutes(30).AddMinutes(-(i * 12 + i * i % 5)).AddSeconds(i * 23 % 60);
                _defectHistory.Add(new[] { at.ToString("HH:mm:ss"), "CP2-261203-" + (30 - i * 2).ToString("0000"), p, type, rework ? "재작업" : "폐기", rework ? "EMP-80001" : "" });
            }

            for (int i = 0; i < 8; i++) _boxSerials.Add("CP2-261203-" + (96 + i * 3 + (i % 2)).ToString("0000"));
        }

        public event EventHandler Changed;

        public WorkOrderInfo Current { get { return _orders[3]; } }
        public bool Started { get { return true; } }
        public DateTime Now { get { return Day.AddHours(14).AddMinutes(32).AddSeconds(10); } }

        public IList<WorkOrderInfo> WorkOrders() { return _orders; }
        public IList<BomLine> Bom() { return _bom; }

        public WorkProgress Progress()
        {
            return new WorkProgress(Current.Qty, 112, 108, 102, _good, _openDefects.Count + _defectHistory.Count, 92);
        }

        public string MaterialBlockReason() { return Started ? null : "작업지시 시작 전"; }

        public string AssemblyBlockReason()
        {
            if (!Started) return "작업지시 시작 전";
            foreach (BomLine b in _bom)
            {
                if (b.Lot.Length == 0) return "자재 미투입 · " + b.Material;
                if (b.Remain <= 0) return "자재 잔량 0 · " + b.Material;
            }
            return null;
        }

        public string CloseBlockReason()
        {
            var parts = new List<string>();
            if (_boxSerials.Count > 0) parts.Add("열린 박스 BX-0412");
            if (_openDefects.Count > 0) parts.Add("미처리 불량 " + _openDefects.Count + "건");
            return parts.Count == 0 ? null : string.Join(" · ", parts.ToArray());
        }

        // ---- 자재 투입 ----
        public string LoadLot(string lotCode)
        {
            Match m = LotFormat.Match(lotCode);
            if (!m.Success) return "LOT 형식이 아닙니다 · " + lotCode;
            BomLine line = _bom.Find(b => b.Code == m.Groups[1].Value);
            if (line == null) return "BOM에 없는 자재 · " + m.Groups[1].Value;
            var made = new DateTime(2000 + int.Parse(m.Groups[2].Value), int.Parse(m.Groups[3].Value), int.Parse(m.Groups[4].Value));
            if (made.AddDays(LotShelfDays) < Day) return "유효기간 지난 LOT · " + lotCode;
            if (line.Remain > 0) return "선입선출 위반 · " + line.Material + " 이전 LOT 잔량 " + line.Remain + "개";
            return null;
        }

        public void ReplaceLot(string material, string newLot, string reason, string supervisor) { RaiseChanged(); }

        public string[][] LotEvents()
        {
            var rows = new List<string[]>
            {
                new[] { "2026-12-03 08:16:25", "브래킷 볼트", "BLT-12-L261111", "투입", "400" },
                new[] { "2026-12-03 08:15:40", "가이드 핀", "GPN-10-L261020", "투입", "240" },
                new[] { "2026-12-03 08:15:02", "피스톤", "PST-48-L260917", "투입", "240" },
                new[] { "2026-12-03 08:12:41", "하우징", "HSG-21-L261105", "투입", "240" },
                new[] { "2026-12-03 07:58:30", "가이드 핀", "GPN-10-L261012", "반납", "6" },
                new[] { "2026-12-03 07:41:17", "피스톤", "PST-48-L260902", "교체", "14" },
            };
            // 전날 이력(샘플): 자재 4종을 번갈아 투입·교체·반납
            string[] materials = { "하우징", "피스톤", "가이드 핀", "브래킷 볼트" };
            string[] codes = { "HSG-21", "PST-48", "GPN-10", "BLT-12" };
            string[] kinds = { "투입", "반납", "교체" };
            for (int i = 0; i < 16; i++)
            {
                int m = i % 4;
                string kind = kinds[i % 3];
                DateTime t = Day.AddDays(-1).AddHours(17).AddMinutes(-(i * 37 + i * i % 11)).AddSeconds(i * 13 % 60);
                rows.Add(new[] { t.ToString("yyyy-MM-dd HH:mm:ss"), materials[m], codes[m] + "-L2610" + (5 + i * 2 % 23).ToString("00"),
                    kind, kind == "투입" ? (m == 3 ? "400" : "240") : (3 + i * 7 % 19).ToString() });
            }
            return rows.ToArray();
        }

        // ---- OP10·OP20 ----
        public string ScanAssembly(string serial, out AssemblyResult result)
        {
            result = null;
            if (!SerialFormat.IsMatch(serial)) return "시리얼 형식이 아닙니다 · " + serial;
            string block = AssemblyBlockReason();
            if (block != null) return block;
            if (_assembly.Exists(a => a.Serial == serial && a.Ok)) return "이미 완료 · " + serial;
            bool ng = _random.NextDouble() < 0.12;
            result = new AssemblyResult(serial, Day.AddHours(14).AddMinutes(32), Math.Round(9.5 + _random.NextDouble() * 2, 1),
                Math.Round(42.5 + _random.NextDouble() * 0.3, 2), ng ? 123.1 : Math.Round(110 + _random.NextDouble() * 10, 1), 30,
                Math.Round(112 + _random.NextDouble() * 8, 1), 33);
            _assembly.Insert(0, result);
            if (result.Ok)
            {
                for (int i = 0; i < _bom.Count; i++)
                {
                    BomLine b = _bom[i];
                    _bom[i] = new BomLine(b.Material, b.Code, b.PerUnit, b.Lot, Math.Max(0, b.Remain - b.PerUnit), b.LoadedAt, b.Expiry);
                }
            }
            RaiseChanged();
            return null;
        }

        public IList<AssemblyResult> RecentAssembly() { return _assembly; }
        public int HourlyCount() { return 22; }

        public IList<EquipmentState> Equipment()
        {
            return new[]
            {
                new EquipmentState("OP10", "피스톤 압입기", "가동", StatusKind.Run, 108, 8),
                new EquipmentState("OP20", "브래킷 체결기", "가동", StatusKind.Run, 102, 10),
            };
        }

        public string[][] EquipmentAlarms()
        {
            var rows = new List<string[]>
            {
                new[] { "14:23:40", "OP20", "체결 공구 통신 복귀", "복귀" },
                new[] { "14:21:07", "OP20", "체결 공구 통신 끊김", "발생" },
                new[] { "13:05:52", "OP10", "압입 지그 원점 복귀", "복귀" },
                new[] { "13:04:18", "OP10", "압입 지그 원점 이탈", "발생" },
            };
            // 이른 시간 알람(샘플): 발생 → 복귀 쌍. 목록은 최신순이라 복귀가 위
            string[] op10 = { "압입력 센서 통신 끊김", "압입 속도 편차", "피스톤 공급 지연" };
            string[] op20 = { "토크 센서 오프셋 경고", "볼트 공급 지연", "체결 공구 배터리 부족" };
            DateTime t = Day.AddHours(12).AddMinutes(41);
            for (int k = 0; k < 6; k++)
            {
                bool first = k % 2 == 0;
                string text = first ? op10[k / 2 % 3] : op20[k / 2 % 3];
                DateTime fault = t.AddMinutes(-(k * 43 + k * k % 7)).AddSeconds(k * 17 % 60);
                rows.Add(new[] { fault.AddSeconds(35 + k * 9).ToString("HH:mm:ss"), first ? "OP10" : "OP20", text + " 복귀", "복귀" });
                rows.Add(new[] { fault.ToString("HH:mm:ss"), first ? "OP10" : "OP20", text, "발생" });
            }
            return rows.ToArray();
        }

        // ---- OP30 ----
        public string ScanLeak(string serial, out LeakResult result)
        {
            result = null;
            if (!SerialFormat.IsMatch(serial)) return "시리얼 형식이 아닙니다 · " + serial;
            AssemblyResult a = _assembly.Find(x => x.Serial == serial);
            if (a == null || !a.Ok) return "OP20 미완료 · " + serial;
            if (_leak.Exists(l => l.Serial == serial && l.Valid && l.Leak <= Spec.LeakMax)) return "이미 완료 · " + serial;
            int retest = _leak.FindAll(l => l.Serial == serial).Count;
            if (retest > Spec.RetestMax) return "재시험 " + Spec.RetestMax + "회 초과 · 불량 등록";
            double pressure = _random.NextDouble() < 0.1 ? 9.5 : Math.Round(9.9 + _random.NextDouble() * 0.3, 1);
            result = new LeakResult(serial, Day.AddHours(14).AddMinutes(32), Math.Round(_random.NextDouble() * 0.7, 2), pressure, retest);
            _leak.Insert(0, result);
            return null;
        }

        public IList<LeakResult> RecentLeak() { return _leak; }

        // ---- 불량 ----
        public string[][] OpenDefects() { return _openDefects.ToArray(); }
        public string[][] DefectHistory() { return _defectHistory.ToArray(); }

        public void RegisterDefect(string serial, string type, string disposition, string worker)
        {
            string[] row = _openDefects.Find(r => r[0] == serial);
            if (row == null) return;
            if (disposition == "폐기")
            {
                _openDefects.Remove(row);
                _defectHistory.Insert(0, new[] { "14:32:10", serial, row[1], type, disposition, "" });
            }
            else row[5] = "재작업 승인 대기";
            RaiseChanged();
        }

        public void ApproveRework(string serial, string supervisor)
        {
            string[] row = _openDefects.Find(r => r[0] == serial);
            if (row == null) return;
            _openDefects.Remove(row);
            _defectHistory.Insert(0, new[] { "14:32:10", serial, row[1], row[2], "재작업", supervisor });
            RaiseChanged();
        }

        // ---- 포장 ----
        public BoxState CurrentBox()
        {
            var cells = new string[Spec.BoxSize];
            for (int i = 0; i < cells.Length; i++) cells[i] = i < _boxSerials.Count ? _boxSerials[i] : "";
            return new BoxState("BX-0412", cells);
        }

        public string ScanPack(string code)
        {
            if (!SerialFormat.IsMatch(code)) return "시리얼 형식이 아닙니다 · " + code;
            if (_boxSerials.Contains(code)) return "이미 담김 · " + code;
            LeakResult l = _leak.Find(x => x.Serial == code && x.Valid);
            if (l == null) return "OP30 미완료 · " + code;
            if (l.Leak > Spec.LeakMax) return "누설 NG · 불량 처리 대기";
            if (_boxSerials.Count >= Spec.BoxSize) return "박스가 찼습니다 · 박스 마감";
            _boxSerials.Add(code);
            return null;
        }

        public string[][] ClosedBoxes()
        {
            return new[]
            {
                new[] { "BX-0411", "14:12:33", "12", "EMP-31207" },
                new[] { "BX-0410", "13:41:50", "12", "EMP-31207" },
                new[] { "BX-0409", "13:08:21", "12", "EMP-30984" },
                new[] { "BX-0408", "12:35:07", "12", "EMP-30984" },
                new[] { "BX-0407", "11:44:59", "12", "EMP-31207" },
                new[] { "BX-0406", "10:52:16", "12", "EMP-31207" },
                new[] { "BX-0405", "09:58:44", "12", "EMP-30984" },
            };
        }

        public void CloseBox(string worker) { _boxSerials.Clear(); RaiseChanged(); }

        // ---- 시작·마감 ----
        public DateTime ToolCalibrationDate() { return Day.AddDays(-31); }
        public void StartWork(string workOrderNo, string worker) { RaiseChanged(); }
        public void CloseWorkOrder(string supervisor) { RaiseChanged(); }
        public void ResendResult(string workOrderNo) { RaiseChanged(); }

        public string[][] LotUsage()
        {
            return new[]
            {
                new[] { "HSG-21-L261105", "하우징", "108" },
                new[] { "PST-48-L260917", "피스톤", "108" },
                new[] { "GPN-10-L261020", "가이드 핀", "222" },
                new[] { "BLT-12-L261111", "브래킷 볼트", "204" },
            };
        }

        // ---- 이력 ----
        public SerialHistory FindSerial(string code)
        {
            if (!SerialFormat.IsMatch(code)) return null;
            bool ng = code.EndsWith("0138");
            string box = ng ? "" : "BX-0410";
            return new SerialHistory(code, "WO-261203-007", box, ng ? "NG" : "OK",
                ng ? "OP30 누설 0.62 cc/min (상한 0.50) · 처분 대기" : "OP10 OK · OP20 OK · OP30 OK",
                ng ? StatusKind.Alarm : StatusKind.Run,
                new[]
                {
                    new[] { "OP10 압입", "13:21:07", "압입력 10.2 kN · 깊이 42.64 mm", "OK" },
                    new[] { "OP20 체결", "13:21:58", "토크 114.6 / 116.2 N·m · 각도 31 / 34 °", "OK" },
                    ng ? new[] { "OP30 누설", "13:23:12", "누설량 0.62 cc/min · 압력 10.0 bar", "NG" }
                       : new[] { "OP30 누설", "13:23:12", "누설량 0.18 cc/min · 압력 10.0 bar", "OK" },
                },
                new[]
                {
                    new[] { "하우징", "HSG-21", "HSG-21-L261105" },
                    new[] { "피스톤", "PST-48", "PST-48-L260917" },
                    new[] { "가이드 핀", "GPN-10", "GPN-10-L261020" },
                    new[] { "브래킷 볼트", "BLT-12", "BLT-12-L261111" },
                },
                ng ? new[] { new[] { "14:30:41", "OP30", "누설", "처분 대기" } } : new string[0][]);
        }

        public string[][] SerialsByLot(string lotCode)
        {
            var rows = new List<string[]>();
            for (int i = 0; i < 20; i++)
            {
                int n = 8 + i * 5 + i % 3;
                rows.Add(new[] { "CP2-261203-" + n.ToString("0000"), "WO-261203-007", n < 95 ? "BX-" + (400 + n / 12).ToString("0000") : "BX-0412", i == 5 ? "NG" : "OK" });
            }
            return rows.ToArray();
        }

        // ---- 샘플 이력 만들기 ----
        private void BuildAssembly()
        {
            DateTime t = Day.AddHours(14).AddMinutes(31).AddSeconds(40);
            for (int i = 0; i < 20; i++)
            {
                double force = Math.Round(9.0 + (i * 7 % 25) / 10.0, 1);
                if (i == 5) force = 12.0; else if (i == 9) force = 8.0; else if (i == 12) force = 12.4;
                double depth = Math.Round(42.50 + (i * 3 % 31) / 100.0, 2);
                double t1 = Math.Round(110.0 + (i * 11 % 100) / 10.0, 1);
                if (i == 7) t1 = 122.0;
                double t2 = Math.Round(111.0 + (i * 13 % 90) / 10.0, 1);
                if (i == 0) t2 = 123.4;
                _assembly.Add(new AssemblyResult("CP2-261203-" + (141 - i).ToString("0000"), t, force, depth, t1, 25 + i * 7 % 16, t2, 26 + i * 5 % 15));
                t = t.AddSeconds(-(71 + i * 13 % 29));
            }
        }

        private void BuildLeak()
        {
            double[] leaks = { 0.62, 0.18, 0.43, 0.07, 0.50, 0.31, 0.22, 0.40, 0.12, 0.26, 0.05, 0.34 };
            int[] serials = { 138, 137, 136, 135, 134, 132, 132, 131, 130, 129, 128, 127 };
            int[] retests = { 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 };
            DateTime t = Day.AddHours(14).AddMinutes(30).AddSeconds(41);
            for (int i = 0; i < leaks.Length; i++)
            {
                double pressure = i == 6 ? 9.6 : Math.Round(10.0 + (i * 3 % 5 - 2) / 10.0, 1);
                _leak.Add(new LeakResult("CP2-261203-" + serials[i].ToString("0000"), t, leaks[i], pressure, retests[i]));
                t = t.AddSeconds(-(83 + i * 17 % 31));
            }
            for (int i = leaks.Length; i < 27; i++)   // 표 높이만큼 더 이른 시험
            {
                double pressure = Math.Round(10.0 + (i * 3 % 5 - 2) / 10.0, 1);
                _leak.Add(new LeakResult("CP2-261203-" + (126 - (i - leaks.Length)).ToString("0000"), t, (i * 13 % 40) / 100.0, pressure, 0));
                t = t.AddSeconds(-(83 + i * 17 % 31));
            }
        }

        private static DateTime At(int h, int m, int s) { return Day.AddHours(h).AddMinutes(m).AddSeconds(s); }

        private void RaiseChanged() { var h = Changed; if (h != null) h(this, EventArgs.Empty); }
    }
}
