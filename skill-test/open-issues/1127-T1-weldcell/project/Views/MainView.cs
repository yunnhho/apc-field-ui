using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SpotWeldMonitor.Data;

namespace SpotWeldMonitor.Views
{
    /// <summary>메인 화면: 라인 판정판 → 셀 타일 6 → 라인 값 카드 4 → 오늘 알람 이력. 데이터는 IMainViewSource에서만 받는다.</summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int CellCount = 6;

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[CellCount];
        private readonly ApcValueCard _availability = Card("가동률", "%");
        private readonly ApcValueCard _hits = Card("오늘 타점 수", "타점");
        private readonly ApcValueCard _ng = Card("용접 NG 수", "건");
        private readonly ApcValueCard _dressing = Card("팁 드레싱 대기 셀", "셀");
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("차체 스폿 용접 셀 모니터링")
        {
            _source = source;

            _grid.Columns.Add(new ApcLampColumn());
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("cell", "셀");
            _grid.Columns.Add("text", "내용");
            _grid.Columns.Add("action", "조치");
            _grid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _grid.Columns["action"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["action"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            for (int i = 0; i < CellCount; i++)
            {
                _tiles[i] = new ApcStatusTile { Dock = DockStyle.Fill };
                int index = i;
                _tiles[i].Click += (s, e) => OpenDetail(index);
            }
            _judge.Margin = new Padding(0);

            Reload();

            Body.Controls.Add(Titled("오늘 알람 이력", _grid));
            Body.Controls.Add(Columns(S(120), new Control[] { _availability, _hits, _ng, _dressing }));
            Body.Controls.Add(Columns(S(96), _tiles));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, ShowLamp = false, Dock = DockStyle.Fill };
        }

        /// <summary>데이터 인터페이스에서 값을 다시 받아 모든 표시를 갱신한다.</summary>
        private void Reload()
        {
            var cells = _source.GetCells();
            int hits = 0, ng = 0, dressing = 0;
            for (int i = 0; i < cells.Count; i++)
            {
                var c = cells[i];
                hits += c.TodayHits;
                ng += c.TodayNg;
                if (WeldRules.TipStatus(c.TipHits) == StatusKind.Warn) dressing++;
                _tiles[i].Status = WeldRules.CellStatus(c);
                _tiles[i].Text = c.Id + "  " + WeldRules.StateWord(c.State) + "  " + WeldRules.Hits(c.TodayHits) + "타점";
            }

            ShowJudge(cells);

            double avail = _source.GetAvailabilityPct();
            _availability.Value = WeldRules.Pct(avail);
            _availability.Status = WeldRules.AvailabilityStatus(avail);
            _availability.Footer = "목표 " + WeldRules.Pct(WeldRules.AvailabilityTarget) + " 이상";
            _hits.Value = WeldRules.Hits(hits);
            _hits.Status = StatusKind.Run;
            _ng.Value = WeldRules.Hits(ng);
            _ng.Status = StatusKind.Run;
            _ng.ValueStatus = ng > 0 ? StatusKind.Alarm : StatusKind.Run;   // 일 합계: 빨간 숫자만, 빨간 테두리 없음
            _dressing.Value = WeldRules.Hits(dressing);
            _dressing.Status = StatusKind.Run;
            _dressing.ValueStatus = dressing > 0 ? StatusKind.Warn : StatusKind.Run;

            _grid.Rows.Clear();
            foreach (var a in _source.GetTodayAlarms())
                _grid.Rows.Add(a.Kind, a.Time.ToString("HH:mm:ss"), a.CellId, a.Text, a.Action);
        }

        // 판정판 = 라인 전체에서 가장 나쁜 셀. 순위 알람 > 정지 > 경고, 대기 셀 제외. 타일 선택과 무관.
        private void ShowJudge(IList<CellInfo> cells)
        {
            var alarm = new List<CellInfo>();
            var stopped = new List<CellInfo>();
            var warn = new List<CellInfo>();
            foreach (var c in cells)
            {
                var k = WeldRules.CellStatus(c);
                if (k == StatusKind.Alarm) alarm.Add(c);
                else if (c.State == CellState.Stopped) stopped.Add(c);
                else if (k == StatusKind.Warn) warn.Add(c);
            }

            if (alarm.Count > 0) Show(alarm, StatusKind.Alarm, "알람");
            else if (stopped.Count > 0) Show(stopped, StatusKind.Stop, "정지");
            else if (warn.Count > 0) Show(warn, StatusKind.Warn, "경고");
            else
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "정상";
                _judge.SubText = "알람·정지·경고 셀 없음";
            }
        }

        // 같은 단계 여러 셀: 첫 셀 이름 + "외 N대", 사유는 첫 셀 것
        private void Show(IList<CellInfo> group, StatusKind kind, string word)
        {
            var first = group[0];
            _judge.Status = kind;
            _judge.Text = first.Id + (group.Count > 1 ? " 외 " + (group.Count - 1) + "대 " : " ") + word;
            _judge.SubText = kind == StatusKind.Stop ? "가동 중단 · 재가동 확인" : WeldRules.Reason(first) + " · " + WeldRules.Action(first);
        }

        private void OpenDetail(int index)
        {
            var cell = _source.GetCells()[index];
            using (var dlg = new CellDetailDialog(cell))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK || !dlg.Registered) return;
                _source.RegisterTipChange(cell.Id, dlg.BadgeId, DateTime.Now);
                Reload();
            }
        }
    }
}
