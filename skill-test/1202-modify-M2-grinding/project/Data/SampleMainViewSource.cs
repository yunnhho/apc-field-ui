using System;
using System.Collections.Generic;
using System.Globalization;

namespace GrindingBarcode.Data
{
    /// <summary>화면 확인·render용 샘플 데이터(VirtualSap.txt 값 활용). 동작(입력·전송·초기화)은 메모리 안에서만 바뀐다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        // 가상 연마 마스터: 자재코드 → 시간(분). 0 = 레시피 없음 (VirtualSap.txt)
        private static readonly string[] Specs =
        {
            "S3225X5R476K160NRLNN01F", "S3216X7R475K500NRINN02F", "S2012X5R474K500NRENN03F",
            "S2012X7R105K500NRENN03F", "Q2012X7R106K100NRENN03F", "S2012X7R103K500NRANN04F"
        };
        private static readonly int[] SpecMinutes = { 20, 420, 960, 960, 1560, 3480 };

        private sealed class SapLot
        {
            public string Lot, Spec, Kind;
            public SapLot(string lot, string kind, string spec) { Lot = lot; Kind = kind; Spec = spec; }
        }

        private static readonly SapLot[] SapLots =
        {
            new SapLot("B052610003412", "소성칩", "Q3216X7R105K101NRINN02F"),   // 마스터에 없음 → 레시피 없음
            new SapLot("B052611100101", "그린칩", Specs[0]), new SapLot("B052611100102", "그린칩", Specs[0]),
            new SapLot("B052611100103", "소성칩", Specs[0]), new SapLot("B052611100104", "소성칩", Specs[0]),
            new SapLot("B052611105614", "소성칩", Specs[1]), new SapLot("B052611105615", "그린칩", Specs[1]),
            new SapLot("B052611200201", "그린칩", Specs[2]), new SapLot("B052611200202", "소성칩", Specs[3]),
            new SapLot("B052611300301", "소성칩", Specs[4]), new SapLot("B052611300302", "그린칩", Specs[5])
        };

        private const string AdminPassword = "1111";   // App.config AdminPassword 샘플값(숫자 4자리 공용)

        private readonly BlockInfo[] _blocks =
        {
            new BlockInfo("저속 연마기 ST-GR-01~03", 2), new BlockInfo("저속 연마기 ST-GR-04~06", 2), new BlockInfo("고속 연마기 ST-GB-01~08", 4)
        };
        private readonly List<List<EquipmentRow>> _rows = new List<List<EquipmentRow>>();
        private SystemSettings _settings = DefaultSettings();
        private string _password = AdminPassword;
        private int _barrelSeed;
        private readonly List<ResetRecord> _resetLog = new List<ResetRecord>();

        public SampleMainViewSource()
        {
            // 코드: I 대기, S 전송됨, M 전송됨(CT 값이 다름), R 운전, X 정지, D 완료, O 끊김
            // 항목: 상태 / 자재(Specs 번호) / 현재운전시간(분) / 칸에 넣은 LOT 수
            _rows.Add(Block(0, 24, new[]
            {
                "R 0 12 2", "R 1 221 1", "D 2 960 2", "I 0 0 0", "S 0 0 2", "I 1 0 1", "R 4 687 1", "M 1 0 2",
                "R 5 2105 1", "I 0 0 0", "X 2 553 2", "R 1 419 2", "I 0 0 0", "D 0 20 1", "R 3 78 2", "I 0 0 0",
                "S 1 0 1", "R 2 905 1", "I 0 0 0", "I 0 0 0", "R 0 4 2", "I 0 0 0", "R 4 1499 1", "D 3 960 2"
            }));
            _rows.Add(Block(1, 24, new[]
            {
                "R 1 95 2", "I 0 0 0", "R 2 700 1", "S 0 0 2", "I 0 0 0", "D 1 420 2", "R 1 301 1", "I 0 0 0",
                "R 5 3300 2", "I 0 0 0", "R 0 7 1", "I 0 0 0", "O 2 0 2", "R 4 1200 1", "I 0 0 0", "R 3 288 2",
                "I 0 0 0", "I 0 0 0", "R 1 36 2", "D 0 20 1", "I 0 0 0", "R 2 15 1", "I 0 0 0", "S 4 0 2"
            }));
            _rows.Add(Block(2, 8, new[]
            {
                "R 1 130 4", "R 2 312 3", "I 0 0 0", "D 1 420 2", "R 3 45 4", "O 1 0 2", "S 2 0 4", "I 0 0 0"
            }));
        }

        public IList<BlockInfo> GetBlocks() { return _blocks; }

        public IList<EquipmentRow> GetRows(int block) { return _rows[block].ToArray(); }

        public LotInfo LookupLot(string lot, string equipmentName)
        {
            foreach (var s in SapLots)
            {
                if (s.Lot != lot) continue;
                int idx = System.Array.IndexOf(Specs, s.Spec);
                return new LotInfo(true, s.Spec, s.Kind, idx < 0 ? 0 : SpecMinutes[idx]);
            }
            return LotInfo.NotFound;
        }

        public void SetLots(int block, int row, IList<SlotInput> slots, int targetMinutes)
        {
            var old = _rows[block][row];
            if (old.State == EquipState.Run || old.State == EquipState.Offline) return;
            var values = new List<SlotValue>();
            foreach (var s in slots)
                values.Add(s.Lot.Length == 0 ? SlotValue.Empty : new SlotValue(s.Info.Spec, s.Lot, s.Barrel));
            _rows[block][row] = new EquipmentRow(old.Name, values, "", targetMinutes, 0, 0, EquipState.Idle);
        }

        public string Send(int block, int row)
        {
            var r = _rows[block][row];
            if (r.State == EquipState.Run) return "운전 중에는 전송할 수 없습니다.";
            if (r.State == EquipState.Offline) return "통신이 끊겨 전송할 수 없습니다.";
            if (r.State == EquipState.Done || r.State == EquipState.Stopped) return "초기화한 뒤 다시 입력하십시오.";
            if (r.TargetMinutes <= 0) return "LOT을 먼저 입력하십시오.";
            _rows[block][row] = new EquipmentRow(r.Name, r.Slots, "", r.TargetMinutes, r.TargetMinutes, 0, EquipState.Sent);
            return null;
        }

        public void Reset(int block, int row)
        {
            var r = _rows[block][row];
            if (r.State == EquipState.Offline) return;
            _rows[block][row] = new EquipmentRow(r.Name, EmptySlots(r.Slots.Count), "", 0, 0, 0, EquipState.Idle);
        }

        public void ResetRunning(int block, int row, string reason)
        {
            var r = _rows[block][row];
            if (r.State != EquipState.Run && r.State != EquipState.Stopped) return;
            _resetLog.Add(new ResetRecord(r.Name, DateTime.Now, reason));
            Reset(block, row);
        }

        public IList<ResetRecord> GetResetLog() { return _resetLog.ToArray(); }

        public bool CheckAdminPassword(string password) { return password == _password; }

        public SystemSettings GetSettings() { return _settings; }

        public void SaveSettings(SystemSettings settings, string newPasswordOrNull)
        {
            _settings = settings;
            if (newPasswordOrNull != null) _password = newPasswordOrNull;
        }

        public string TryConnect(int block)
        {
            // 샘플: 실제는 블럭별 CT·LP 연결 대수를 센다
            int[] ct = { 24, 23, 8 };
            return _blocks[block].Name + " — CT " + ct[block] + "대 · LP " + ct[block] + "대 연결";
        }

        private static SystemSettings DefaultSettings()
        {
            return new SystemSettings
            {
                Blocks = new[]
                {
                    new BlockComm { Name = "#1  저속 연마기 ST-GR-01~03", Com = "COM1", Signal = "INB", Logic = "LOW", LpIp = "", LpPort = 502 },
                    new BlockComm { Name = "#2  저속 연마기 ST-GR-04~06", Com = "COM2", Signal = "INB", Logic = "LOW", LpIp = "", LpPort = 502 },
                    new BlockComm { Name = "#3  고속 연마기 ST-GB-01~08", Com = "COM3", Signal = "RESET", Logic = "LOW", LpIp = "", LpPort = 502 }
                },
                ResponseTimeoutMs = 100, PollIntervalMs = 0, Baud = 9600
            };
        }

        private static IList<SlotValue> EmptySlots(int count)
        {
            var list = new List<SlotValue>();
            for (int i = 0; i < count; i++) list.Add(SlotValue.Empty);
            return list;
        }

        private static string EquipName(int block, int i)
        {
            if (block == 2) return "고속 연마기 ST-GB-0" + (i + 1);
            int unit = (block == 0 ? 1 : 4) + i / 8;
            return "저속 연마기 ST-GR-0" + unit + " (" + ((i % 8) / 4 + 1) + "열 " + (i % 4 + 1) + "단)";
        }

        private List<EquipmentRow> Block(int block, int count, string[] defs)
        {
            var list = new List<EquipmentRow>();
            int slotCount = _blocks[block].SlotCount;
            for (int i = 0; i < count; i++) list.Add(Make(block, i, defs[i], slotCount));
            return list;
        }

        private EquipmentRow Make(int block, int i, string def, int slotCount)
        {
            string[] p = def.Split(' ');
            char code = p[0][0];
            int spec = int.Parse(p[1], CultureInfo.InvariantCulture), elapsed = int.Parse(p[2], CultureInfo.InvariantCulture), lots = int.Parse(p[3], CultureInfo.InvariantCulture);
            var slots = new List<SlotValue>();
            for (int s = 0; s < slotCount; s++)
            {
                if (s >= lots) { slots.Add(SlotValue.Empty); continue; }
                _barrelSeed++;
                string lot = "B0526111" + (10000 + block * 4000 + i * 97 + s * 13 + spec * 331).ToString("00000", CultureInfo.InvariantCulture);
                slots.Add(new SlotValue(Specs[spec], lot, (20 + _barrelSeed * 53 % 290).ToString(CultureInfo.InvariantCulture)));
            }
            if (lots == 0) return new EquipmentRow(EquipName(block, i), slots, "", 0, 0, 0, EquipState.Idle);

            int target = SpecMinutes[spec];
            int device = code == 'M' ? target - 20 : target;
            EquipState state = code == 'S' || code == 'M' ? EquipState.Sent : code == 'R' ? EquipState.Run
                : code == 'X' ? EquipState.Stopped : code == 'D' ? EquipState.Done : code == 'O' ? EquipState.Offline : EquipState.Idle;
            if (state == EquipState.Idle) return new EquipmentRow(EquipName(block, i), slots, "", target, 0, 0, state);   // 입력만 하고 전송 전
            string rpm = state == EquipState.Run ? (351 + (i * 5 + block) % 8).ToString(CultureInfo.InvariantCulture)
                : state == EquipState.Stopped ? "0" : "";
            if (state == EquipState.Sent || state == EquipState.Offline) elapsed = 0;
            return new EquipmentRow(EquipName(block, i), slots, rpm, target, device, elapsed, state);
        }
    }
}
