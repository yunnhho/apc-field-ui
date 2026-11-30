using System;
using APC.UI.Theming;

namespace SpotWeldMonitor.Data
{
    internal enum CellState { Running, Standby, Alarm, Stopped }

    /// <summary>용접 셀 한 대의 현재 값(읽기 전용).</summary>
    internal sealed class CellInfo
    {
        public CellInfo(string id, CellState state, string process, string robot, int todayHits, int todayNg, int tipHits, double[] currents)
        {
            Id = id; State = state; Process = process; Robot = robot;
            TodayHits = todayHits; TodayNg = todayNg; TipHits = tipHits; Currents = currents;
        }

        public string Id { get; private set; }
        public CellState State { get; private set; }
        public string Process { get; private set; }
        public string Robot { get; private set; }
        public int TodayHits { get; private set; }
        public int TodayNg { get; private set; }
        /// <summary>현재 팁의 사용 타점.</summary>
        public int TipHits { get; private set; }
        /// <summary>최근 1시간 용접 전류(kA), 과거 → 현재 순. 마지막 값 = 현재 전류.</summary>
        public double[] Currents { get; private set; }
        public double CurrentKa { get { return Currents[Currents.Length - 1]; } }
    }

    /// <summary>오늘 알람·이력 한 줄.</summary>
    internal sealed class AlarmRecord
    {
        public AlarmRecord(DateTime time, string cellId, StatusKind kind, string text, string action)
        {
            Time = time; CellId = cellId; Kind = kind; Text = text; Action = action;
        }

        public DateTime Time { get; private set; }
        public string CellId { get; private set; }
        public StatusKind Kind { get; private set; }
        public string Text { get; private set; }
        public string Action { get; private set; }
    }
}
