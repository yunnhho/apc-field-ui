using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace FinalTestYieldMonitor.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. T04만 Soft Bin 23이 높고 최종 수율이 기준 미달이다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private readonly List<TesterInfo> _testers = new List<TesterInfo>();
        private readonly List<LotResult> _lots = new List<LotResult>();

        public SampleMainViewSource()
        {
            _testers.Add(new TesterInfo("T01", true, "FT2611-0418", "C101", "PM-4421 QFN", "TP v3.12.4", 25.0m, 12000, 9600, 9257,
                new[] { 52, 48, 31, 44, 26, 19, 35 },
                Soft(S("SB07", 2, 30), S("SB31", 5, 28), S("SB52", 8, 24), S("SB12", 4, 21), S("SB45", 6, 17)),
                new[] { 97.4m, 97.0m, 96.9m, 97.2m, 97.0m, 96.8m, 97.5m, 97.2m, 97.1m, 97.3m }, ""));
            _testers.Add(new TesterInfo("T02", true, "FT2611-0419", "C204", "LD-2205 BGA", "TP v2.08.1", 85.0m, 8000, 6400, 6107,
                new[] { 44, 39, 29, 41, 22, 18, 30 },
                Soft(S("SB07", 2, 25), S("SB31", 5, 24), S("SB52", 8, 20), S("SB12", 4, 18), S("SB23", 3, 15)),
                new[] { 96.8m, 97.0m, 96.6m, 96.9m, 97.1m, 96.7m, 96.3m, 96.8m, 96.4m, 96.5m }, ""));
            _testers.Add(new TesterInfo("T03", true, "FT2611-0420", "C101", "PM-4421 QFN", "TP v3.12.4", 25.0m, 12000, 4800, 4505,
                new[] { 58, 50, 36, 40, 22, 14, 20 },
                Soft(S("SB07", 2, 33), S("SB31", 5, 25), S("SB12", 4, 22), S("SB23", 3, 18), S("SB45", 6, 12)),
                new[] { 96.4m, 96.1m, 95.7m, 96.3m, 95.9m, 96.2m, 95.6m, 96.5m, 96.0m, 95.0m }, ""));
            _testers.Add(new TesterInfo("T04", true, "FT2611-0415", "C317", "MC-1180 LGA", "TP v4.01.0", 125.0m, 10000, 8000, 7432,
                new[] { 61, 214, 47, 58, 33, 22, 37 },
                Soft(S("SB23", 3, 198), S("SB07", 2, 41), S("SB31", 5, 35), S("SB12", 4, 33), S("SB45", 6, 27)),
                new[] { 96.6m, 96.3m, 96.5m, 96.1m, 95.8m, 95.4m, 95.0m, 94.6m, 94.8m, 94.1m }, "Soft Bin 23 높음 (T04만)"));
            _testers.Add(new TesterInfo("T05", true, "FT2611-0421", "C204", "LD-2205 BGA", "TP v2.08.1", 85.0m, 8000, 2400, 2298,
                new[] { 17, 15, 11, 13, 8, 6, 10 },
                Soft(S("SB07", 2, 9), S("SB31", 5, 8), S("SB52", 8, 7), S("SB12", 4, 5), S("SB23", 3, 4)),
                new[] { 97.2m, 97.0m, 97.4m, 96.9m, 97.1m, 97.3m, 96.8m, 97.2m, 97.6m, 96.7m }, ""));
            _testers.Add(new TesterInfo("T06", false, "", "", "", "", 0m, 0, 0, 0,
                new[] { 0, 0, 0, 0, 0, 0, 0 }, new SoftBinCount[0],
                new[] { 96.8m, 97.0m, 96.6m, 96.9m, 97.2m, 96.7m }, ""));

            var today = new DateTime(2026, 11, 30);
            _lots.Add(new LotResult("FT2611-0415", "T04", "C317", "MC-1180 LGA", 10000, 92.9m, 94.1m, "SB23", 2.5m, Disposition.Hold, null));
            _lots.Add(new LotResult("FT2611-0414", "T02", "C204", "LD-2205 BGA", 8000, 95.2m, 96.4m, "SB07", 0.6m, "", today.AddHours(11).AddMinutes(8).AddSeconds(41)));
            _lots.Add(new LotResult("FT2611-0411", "T04", "C317", "MC-1180 LGA", 10000, 93.7m, 94.8m, "SB23", 2.3m, Disposition.Hold, today.AddHours(10).AddMinutes(42).AddSeconds(15)));
            _lots.Add(new LotResult("FT2611-0410", "T01", "C101", "PM-4421 QFN", 12000, 96.0m, 97.1m, "SB07", 0.4m, "", today.AddHours(10).AddMinutes(15).AddSeconds(3)));
            _lots.Add(new LotResult("FT2611-0409", "T04", "C317", "MC-1180 LGA", 10000, 93.9m, 94.6m, "SB23", 2.6m, Disposition.Retest, today.AddHours(9).AddMinutes(31).AddSeconds(50)));
            _lots.Add(new LotResult("FT2611-0408", "T03", "C101", "PM-4421 QFN", 12000, 95.1m, 96.0m, "SB12", 0.5m, "", today.AddHours(8).AddMinutes(57).AddSeconds(22)));
            _lots.Add(new LotResult("FT2611-0407", "T05", "C204", "LD-2205 BGA", 8000, 96.9m, 97.6m, "SB31", 0.4m, "", today.AddHours(8).AddMinutes(20).AddSeconds(9)));
            _lots.Add(new LotResult("FT2611-0406", "T06", "C204", "LD-2205 BGA", 8000, 96.0m, 96.7m, "SB52", 0.5m, "", today.AddHours(5).AddMinutes(12).AddSeconds(30)));
            _lots.Add(new LotResult("FT2611-0404", "T04", "C317", "MC-1180 LGA", 10000, 94.2m, 95.0m, "SB23", 1.9m, "", today.AddHours(-1).AddMinutes(-45).AddSeconds(-23)));
            _lots.Add(new LotResult("FT2611-0403", "T05", "C204", "LD-2205 BGA", 8000, 96.5m, 97.2m, "SB07", 0.5m, "", today.AddHours(-3).AddMinutes(-29).AddSeconds(-55)));
        }

        public IList<TesterInfo> GetTesters() { return _testers; }

        public IList<LotResult> GetLotResults() { return _lots; }

        public OcapCase GetOcapCase(string lotId)
        {
            LotResult lot = _lots.Find(l => l.LotId == lotId);
            if (lot == null) throw new ArgumentException("알 수 없는 Lot: " + lotId);
            bool causeDone = lot.Disposition == Disposition.Retest;   // 추가 검사 단계까지 갔으면 원인 확인은 끝난 상태
            var steps = new[]
            {
                new OcapStep("이탈 감지", StatusKind.Run, "완료"),
                new OcapStep("알람", StatusKind.Run, "완료"),
                new OcapStep("Lot Hold", StatusKind.Run, "완료"),
                new OcapStep("장비 사용 중지", StatusKind.Run, "완료"),
                causeDone ? new OcapStep("원인 확인", StatusKind.Run, "완료") : new OcapStep("원인 확인", StatusKind.Warn, "확인 중"),
                causeDone ? new OcapStep("고객 승인", StatusKind.Warn, "확인 중") : new OcapStep("고객 승인", StatusKind.Stop, "대기"),
            };
            return new OcapCase(lot.LotId, lot.Tester, lot.Customer, lot.FirstYield, lot.FinalYield, lot.SoftBin, lot.SoftBinPct, steps);
        }

        public void RecordDisposition(string lotId, string decision, string reason)
        {
            int i = _lots.FindIndex(l => l.LotId == lotId);
            if (i >= 0) _lots[i] = _lots[i].WithDisposition(decision);   // 사유 기록은 실제 구현에서
        }

        private static SoftBinCount S(string name, int hard, int count) { return new SoftBinCount(name, hard, count); }

        private static SoftBinCount[] Soft(params SoftBinCount[] items) { return items; }
    }
}
