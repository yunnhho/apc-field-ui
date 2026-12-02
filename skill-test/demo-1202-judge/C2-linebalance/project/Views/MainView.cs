using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using LineBalanceBoard.Data;

namespace LineBalanceBoard.Views
{
    /// <summary>
    /// 라인 밸런스 화면: 판정판(병목) + 시간당 생산량·택트 카드 → 선택 공정 줄 + [작업자 배치 변경] → 공정 흐름 타일(작업자·자격) → 사이클 타임 막대 + 공정 표.
    /// 타일·막대·표 행 어디서 골라도 같은 공정이 선택되고, 버튼·더블클릭은 선택 공정의 배치 변경 dialog를 연다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int ColLamp = 0, ColId = 1, ColWork = 2, ColCycle = 3, ColPercent = 4, ColWorker = 5, ColQual = 6;

        private readonly IMainViewSource _source;
        private IList<ProcessInfo> _processes;
        private int _selected;
        private bool _loading;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _perHour = new ApcValueCard { Title = "예상 시간당 생산량", Unit = "대/h", Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcValueCard _takt = new ApcValueCard { Title = "택트 타임", Unit = "초", Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.None, Height = S(ApcLayout.FieldHeight) };
        private readonly ApcButton _change;
        private readonly Label _reason = Caption("");
        private readonly ApcStatusTile[] _tiles;
        private readonly Label[] _qualLabels;
        private readonly CycleBarChart _chart = new CycleBarChart();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("라인 밸런스")
        {
            _source = source;
            _processes = source.GetProcesses();
            int n = _processes.Count;

            _strip.SetItems("선택 공정", "작업 내용", "작업자", "자격");
            _change = Button("작업자 배치 변경", ApcButtonVariant.Primary, 170);

            _tiles = new ApcStatusTile[n];
            _qualLabels = new Label[n];
            var cells = new Control[n];
            for (int i = 0; i < n; i++) cells[i] = FlowCell(i);

            var ids = new string[n];
            for (int i = 0; i < n; i++) ids[i] = _processes[i].Id;
            _chart.Build(ids, ScaleMax(), source.TaktSec);

            BuildGrid();

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "정상"), new ApcLampValue(StatusKind.Warn, "경고"), new ApcLampValue(StatusKind.Alarm, "병목"));

            // Top 도킹은 나중에 Add한 것이 위 → 막대·표(Fill) 먼저, 그다음 아래 줄부터
            Body.Controls.Add(Titled("공정별 사이클 타임 (초) · 기준선 = 택트 타임", _chart, legend));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(n)), new Control[] { Titled("공정별 현황", _grid) }));
            Body.Controls.Add(Columns(S(112), cells));
            Body.Controls.Add(Row(_strip, _change, _reason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _perHour, _takt }, new[] { 50f, 25f, 25f }));

            _selected = IndexOfLongest();   // 처음엔 병목 공정을 골라 둔다
            Reload();

            // 이벤트는 모두 만든 뒤에 연결(Clear·Rows.Add가 SelectionChanged를 일으킨다)
            _chart.BarClicked += Select;
            _grid.SelectionChanged += (s, e) => { if (!_loading && _grid.CurrentRow != null) Select(_grid.CurrentRow.Index); };
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) { Select(e.RowIndex); OpenAssign(); } };
            _change.Click += (s, e) => OpenAssign();
        }

        // 공정 하나의 흐름 칸: 타일(공정·작업자) + 아래 줄에 자격 상태
        private Control FlowCell(int i)
        {
            var tile = new ApcStatusTile { Dock = DockStyle.Fill };
            tile.Click += (s, e) => Select(i);
            tile.DoubleClick += (s, e) => { Select(i); OpenAssign(); };
            var qual = new Label { Dock = DockStyle.Bottom, Height = S(ApcLayout.FieldHeight), AutoSize = false, TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent, Font = ApcTheme.GetFont() };
            _tiles[i] = tile;
            _qualLabels[i] = qual;
            var cell = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Margin = new Padding(0) };
            cell.Controls.Add(tile);
            cell.Controls.Add(qual);
            return cell;
        }

        private void BuildGrid()
        {
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("id", "공정");
            _grid.Columns.Add("work", "작업 내용");
            _grid.Columns.Add("cycle", "사이클 타임(초)");
            _grid.Columns.Add("percent", "택트 대비(%)");
            _grid.Columns.Add("worker", "작업자");
            _grid.Columns.Add("qual", "자격");
            // 긴 글 열 없음 → 램프 열 빼고 모두 Fill
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private int IndexOfLongest()
        {
            int best = 0;
            for (int i = 1; i < _processes.Count; i++) if (_processes[i].CycleSec > _processes[best].CycleSec) best = i;
            return best;
        }

        // 막대 눈금 끝: 택트의 125 %(택트 초과 막대도 눈금 안에 들어오게)
        private double ScaleMax()
        {
            double max = _source.TaktSec * 1.25;
            foreach (var p in _processes) max = Math.Max(max, p.CycleSec * 1.1);
            return Math.Ceiling(max / 5) * 5;
        }

        // 데이터 → 화면 전체(처음, 배치 변경 뒤)
        private void Reload()
        {
            _loading = true;
            _processes = _source.GetProcesses();
            double takt = _source.TaktSec;
            DateTime today = _source.Today;

            _grid.Rows.Clear();
            ProcessInfo worst = _processes[0];
            foreach (var p in _processes) if (p.CycleSec > worst.CycleSec) worst = p;

            for (int i = 0; i < _processes.Count; i++)
            {
                var p = _processes[i];
                var kind = LineJudge.Cycle(p.CycleSec, takt);
                var worker = _source.FindWorker(p.WorkerBadge);
                var qual = LineJudge.Qualify(worker, p.Id, today);
                string workerName = worker == null ? "" : worker.Name;
                string cycleText = p.CycleSec.ToString("0.0", CultureInfo.InvariantCulture);

                _tiles[i].Text = p.Id + "  " + workerName;
                _tiles[i].Status = kind;
                _chart.SetBar(i, p.CycleSec, kind, cycleText);

                var expiry = worker == null ? null : worker.ExpiryOf(p.Id);
                _qualLabels[i].Text = qual == QualState.Valid ? "자격 유효"
                    : qual == QualState.Expired ? "자격 만료 " + expiry.Value.ToString("yyyy-MM-dd") : "자격 없음";
                _qualLabels[i].ForeColor = qual == QualState.Valid ? ApcTheme.C(ApcTheme.Current.Colors.Text) : ApcTheme.StatusText(StatusKind.Alarm);

                int row = _grid.Rows.Add(new ApcLampValue(kind, LineJudge.CycleWord(kind)), p.Id, p.Work, cycleText,
                    LineJudge.Percent(p.CycleSec, takt).ToString(CultureInfo.InvariantCulture), workerName, LineJudge.QualWord(qual));
                if (kind != StatusKind.Run)
                    Emphasize(_grid.Rows[row].Cells[ColPercent], kind);
                if (qual != QualState.Valid) Emphasize(_grid.Rows[row].Cells[ColQual], StatusKind.Alarm);
            }

            ShowHeadline(worst, takt);
            _loading = false;
            Select(_selected);
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        // 판정판 = 라인에서 가장 긴 공정(병목). 사유는 여기 한 곳에만
        private void ShowHeadline(ProcessInfo worst, double takt)
        {
            var kind = LineJudge.Cycle(worst.CycleSec, takt);
            string sec = worst.CycleSec.ToString("0.0", CultureInfo.InvariantCulture);
            _judge.Status = kind;
            _judge.Text = kind == StatusKind.Alarm ? worst.Id + " 병목" : kind == StatusKind.Warn ? worst.Id + " 택트 근접" : "병목 없음";
            _judge.SubText = (kind == StatusKind.Run ? worst.Id + " " : "") + worst.Work + " " + sec + "초 · 택트 대비 "
                + LineJudge.Percent(worst.CycleSec, takt) + " %";
            _perHour.Value = LineJudge.PerHour(worst.CycleSec).ToString(CultureInfo.InvariantCulture);
            _perHour.Status = StatusKind.Run;
            _perHour.Footer = "최대 사이클 타임 " + worst.CycleSec.ToString("0.0", CultureInfo.InvariantCulture) + "초 기준";
            _takt.Value = takt.ToString("0.0", CultureInfo.InvariantCulture);
            _takt.Status = StatusKind.Run;
            _takt.Footer = "경고 " + (takt * LineJudge.WarnPercent / 100).ToString("0.0", CultureInfo.InvariantCulture) + " 이상 · 병목 "
                + takt.ToString("0.0", CultureInfo.InvariantCulture) + " 초과";
        }

        private void Select(int index)
        {
            if (index < 0 || index >= _processes.Count) return;
            _selected = index;
            var p = _processes[index];
            var worker = _source.FindWorker(p.WorkerBadge);
            var qual = LineJudge.Qualify(worker, p.Id, _source.Today);

            bool wasLoading = _loading;
            _loading = true;
            for (int i = 0; i < _tiles.Length; i++) _tiles[i].Selected = i == index;
            _chart.Mark(index);
            if (_grid.Rows.Count > index) _grid.CurrentCell = _grid.Rows[index].Cells[ColId];
            _loading = wasLoading;

            _strip.SetValue("선택 공정", p.Id);
            _strip.SetValue("작업 내용", p.Work);
            _strip.SetValue("작업자", worker == null ? "" : worker.Name);
            _strip.SetValue("자격", LineJudge.QualWord(qual));
            _strip.Width = _strip.PreferredWidth;
            _change.Enabled = true;
            _reason.Text = "";
        }

        private void OpenAssign()
        {
            var p = _processes[_selected];
            using (var dlg = new AssignWorkerDialog(_source, p.Id))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.AssignWorker(p.Id, dlg.NewBadge);
                Reload();
            }
        }
    }
}
