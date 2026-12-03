using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace SpotWeldMonitor.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 셀 값·알람 이력·합계가 서로 맞는다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int TrendPoints = 61;   // 최근 1시간, 1분 간격
        private static readonly DateTime Today = new DateTime(2026, 11, 30);

        private readonly List<CellInfo> _cells = new List<CellInfo>();
        private readonly List<AlarmRecord> _alarms = new List<AlarmRecord>();

        public SampleMainViewSource()
        {
            // 마지막 전류 = 현재 전류. WR-02 11.5·WR-03 9.5는 기준 경계(OK). WR-01 추이에는 11.7 한 점(NG)
            _cells.Add(new CellInfo("WR-01", CellState.Running, "도어 인너", "RB-0101", 2486, 3, 1248, Trend(10.5, 0.6, 0.0, 10.8, 28, 11.7)));
            _cells.Add(new CellInfo("WR-02", CellState.Running, "사이드 아웃터", "RB-0102", 2305, 1, 2730, Trend(10.6, 0.5, 1.3, 11.5, -1, 0)));
            _cells.Add(new CellInfo("WR-03", CellState.Running, "루프 레일", "RB-0103", 2118, 0, 2700, Trend(10.4, 0.5, 2.1, 9.5, -1, 0)));
            _cells.Add(new CellInfo("WR-04", CellState.Alarm, "플로어 크로스멤버", "RB-0104", 2764, 2, 3000, Trend(10.3, 0.7, 0.7, 10.2, -1, 0)));
            _cells.Add(new CellInfo("WR-05", CellState.Stopped, "프런트 필러", "RB-0105", 1342, 0, 860, Trend(10.7, 0.4, 3.0, 10.6, -1, 0)));
            _cells.Add(new CellInfo("WR-06", CellState.Standby, "리어 휠하우스", "RB-0106", 1870, 1, 1615, Trend(10.5, 0.6, 1.8, 10.4, -1, 0)));

            Add(14, 52, 10, "WR-04", StatusKind.Alarm, "팁 한계 도달 3,000 타점", "팁 교체 필요");
            Add(14, 38, 41, "WR-03", StatusKind.Warn, "팁 드레싱 대기 2,700 타점", "드레싱 필요");
            Add(14, 12, 7, "WR-02", StatusKind.Warn, "팁 드레싱 대기 2,730 타점", "다음 정지 시 드레싱");
            Add(13, 56, 48, "WR-01", StatusKind.Run, "용접 전류 정상 복귀 10.8 kA", "");
            Add(13, 56, 33, "WR-01", StatusKind.Alarm, "용접 전류 상한 초과 11.7 kA (상한 11.5)", "재용접 완료");
            Add(13, 21, 15, "WR-05", StatusKind.Stop, "계획 정지", "금형 점검");
            Add(12, 45, 9, "WR-06", StatusKind.Run, "용접 전류 정상 복귀 10.4 kA", "");
            Add(12, 44, 52, "WR-06", StatusKind.Alarm, "용접 전류 하한 미달 9.3 kA (하한 9.5)", "재용접 완료");
            Add(11, 58, 20, "WR-02", StatusKind.Info, "용접 전류 조건 변경 10.8 → 11.0 kA", "조건표 갱신");
            Add(11, 17, 46, "WR-06", StatusKind.Stop, "자재 대기", "");
            Add(10, 38, 29, "WR-04", StatusKind.Run, "안전 펜스 닫힘 · 재가동", "");
            Add(10, 36, 4, "WR-04", StatusKind.Alarm, "안전 펜스 도어 열림", "도어 닫고 재가동");
            Add(9, 42, 18, "WR-01", StatusKind.Alarm, "용접 전류 상한 초과 11.6 kA (상한 11.5)", "재용접 완료");
            Add(9, 15, 37, "WR-03", StatusKind.Info, "팁 드레싱 완료", "작업자 기록");
            Add(8, 31, 2, "WR-02", StatusKind.Run, "가동 시작", "");
            Add(8, 14, 51, "WR-05", StatusKind.Run, "가동 재개 · 점검 종료", "");
            Add(7, 52, 16, "WR-03", StatusKind.Info, "1교대 용접 조건표 적용", "");
            Add(7, 40, 33, "WR-06", StatusKind.Stop, "금형 교환 중", "교환 후 시운전");
        }

        public IList<CellInfo> GetCells() { return new List<CellInfo>(_cells); }

        public double GetAvailabilityPct() { return 82.4; }

        public IList<AlarmRecord> GetTodayAlarms() { return new List<AlarmRecord>(_alarms); }

        public bool RegisterTipChange(string cellId, string badge, DateTime at)
        {
            for (int i = 0; i < _cells.Count; i++)
            {
                var c = _cells[i];
                if (c.Id != cellId) continue;
                if (c.State == CellState.Running) return false;
                // 교체로 알람 원인이 사라지면 재가동 대기(정지)로 바꾼다
                var state = c.State == CellState.Alarm ? CellState.Stopped : c.State;
                _cells[i] = new CellInfo(c.Id, state, c.Process, c.Robot, c.TodayHits, c.TodayNg, 0, c.Currents);
                _alarms.Insert(0, new AlarmRecord(at, c.Id, StatusKind.Info, "팁 교체 등록 · " + badge, "타점 0으로 초기화"));
                return true;
            }
            return false;
        }

        private void Add(int h, int m, int s, string cell, StatusKind kind, string text, string action)
        {
            _alarms.Add(new AlarmRecord(Today.AddHours(h).AddMinutes(m).AddSeconds(s), cell, kind, text, action));
        }

        // 중심값 ± 진폭의 완만한 흔들림, 0.1 kA로 반올림. spikeAt >= 0이면 그 지점 값을 spike로, 마지막 점은 last로 고정
        private static double[] Trend(double center, double amp, double phase, double last, int spikeAt, double spike)
        {
            var v = new double[TrendPoints];
            for (int i = 0; i < TrendPoints; i++)
            {
                double x = center + amp * Math.Sin(i / 6.0 + phase) * Math.Cos(i / 17.0);
                v[i] = Math.Round(Math.Min(WeldRules.CurrentMaxKa, Math.Max(WeldRules.CurrentMinKa, x)), 1);
            }
            if (spikeAt >= 0) v[spikeAt] = spike;
            v[TrendPoints - 1] = last;
            return v;
        }
    }
}
