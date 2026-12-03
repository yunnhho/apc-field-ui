using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using TireCureOps.Data;

namespace TireCureOps.Views
{
    /// <summary>
    /// 금형 교체 계획: 판정판(교체 필요 대수) → [금형 교체 시작] → 일정 막대판(16대 × 24시간) + 교체 대기 목록.
    /// 가류 중인 가류기는 버튼이 막히고 이유가 버튼 옆에 나온다(dialog도 같은 조건을 다시 막는다).
    /// </summary>
    internal sealed class MoldPlanView : ApcTemplateView
    {
        private const int PressCount = 16;
        private const int AxisStartHour = 8;

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _start = Button("금형 교체 시작", ApcButtonVariant.Primary, 170);
        private readonly Label _reason = Caption("");
        private readonly GanttBoard _board = new GanttBoard();
        private readonly ApcGrid _grid = new ApcGrid { ReadOnly = true, ClearInitialSelection = false, FillRows = true };   // 16대 전부가 계획에 있는 고정 목록
        private readonly Panel _boardTitled;
        private IList<PlanItem> _plan = new List<PlanItem>();
        private int _selectedNo = 3;
        private bool _loading;

        public MoldPlanView() : this(new SampleMainViewSource(), false) { }

        public MoldPlanView(IMainViewSource source, bool hosted) : base("금형 교체 계획")
        {
            _source = source;
            if (hosted) Body.Padding = new Padding(0);

            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("press", "가류기");
            _grid.Columns.Add("current", "현재 규격");
            _grid.Columns.Add("next", "다음 규격");
            _grid.Columns.Add("at", "예정 시각");
            _grid.Columns.Add("shots", "남은 타수");
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "교체 중"), new ApcLampValue(StatusKind.Warn, "타수 경고 (200타 이하)"),
                new ApcLampValue(StatusKind.Stop, "예정"));
            _boardTitled = Titled("교체 일정", _board, legend);

            Body.Controls.Add(FillColumns(new Control[] { _boardTitled, Titled("교체 대기 목록", _grid) }, new[] { 58f, 42f }));
            Body.Controls.Add(Row(_start, _reason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            _grid.SelectionChanged += (s, e) => OnRowSelected();
            _grid.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) StartChange(); };
            _board.BarClicked += no => { _selectedNo = no; SelectRow(); ShowSelection(); };
            _start.Click += (s, e) => StartChange();
            Reload();
        }

        /// <summary>다시 읽어 그린다(교체 시작 직후, 다른 화면에서 가류기 상태가 바뀐 뒤).</summary>
        public void Reload()
        {
            _plan = _source.GetMoldPlan();
            var now = _source.Now;
            var axisStart = new DateTime(now.Year, now.Month, now.Day, AxisStartHour, 0, 0);
            _boardTitled.Text = "교체 일정 · " + axisStart.ToString("HH:mm") + " ~ 다음날 " + axisStart.ToString("HH:mm") + " · 현재 " + now.ToString("HH:mm") + " (검은 세로선)";
            _board.SetPlan(_plan, axisStart, now, PressCount, _selectedNo);

            _loading = true;
            _grid.Rows.Clear();
            foreach (var i in _plan)
            {
                int row = _grid.Rows.Add(new ApcLampValue(CureRules.PlanStatus(i), CureRules.PlanWord(i)), i.PressName, i.CurrentSpec, i.NextSpec,
                    i.Start.ToString("HH:mm"), CureRules.Shots(i.ShotsLeft));
                _grid.Rows[row].Tag = i.PressNo;
                if (i.ShotsLeft <= CureRules.WarnShots)   // 한계값 이하 칸: 굵은 글자 + 상태색 글자(바탕은 칠하지 않는다)
                {
                    var style = _grid.Rows[row].Cells["shots"].Style;
                    style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
                    style.Font = ApcTheme.GetFont(FontStyle.Bold);
                }
            }
            _loading = false;
            ShowJudge();
            SelectRow();
            ShowSelection();
        }

        private void ShowJudge()
        {
            var warn = new List<PlanItem>();
            foreach (var i in _plan) if (!i.InProgress && i.ShotsLeft <= CureRules.WarnShots) warn.Add(i);
            if (warn.Count == 0)
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "교체 필요 없음";
                _judge.SubText = "남은 타수 " + CureRules.WarnShots + " 이하인 가류기가 없습니다";
                return;
            }
            warn.Sort((a, b) => a.ShotsLeft.CompareTo(b.ShotsLeft));
            _judge.Status = StatusKind.Warn;
            _judge.Text = "금형 교체 필요 " + warn.Count + "대";
            string first = warn[0].PressName + " " + CureRules.Shots(warn[0].ShotsLeft) + "타";
            _judge.SubText = warn.Count > 1 ? first + " · " + warn[1].PressName + " " + CureRules.Shots(warn[1].ShotsLeft) + "타" : first;
        }

        private void SelectRow()
        {
            _loading = true;
            _grid.ClearSelection();
            for (int r = 0; r < _grid.Rows.Count; r++)
            {
                if ((int)_grid.Rows[r].Tag != _selectedNo) continue;
                _grid.Rows[r].Selected = true;
                _grid.CurrentCell = _grid.Rows[r].Cells[1];
                break;
            }
            _loading = false;
        }

        private void OnRowSelected()
        {
            if (_loading || _grid.CurrentRow == null || _grid.CurrentRow.Tag == null) return;
            _selectedNo = (int)_grid.CurrentRow.Tag;
            ShowSelection();
        }

        private void ShowSelection()
        {
            _board.Select(_selectedNo);
            string reason;
            var item = FindItem(_selectedNo);
            var press = _source.GetPresses()[_selectedNo - 1];
            var st = CureRules.Effective(press);
            if (item == null) reason = "교체할 가류기를 표에서 선택";
            else if (CureRules.IsCuring(st)) reason = press.Name + " 가류 중 · 교체 시작 불가";
            else if (st == PressState.MoldChange) reason = press.Name + " 금형 교체 중";
            else reason = "";
            _start.Enabled = reason.Length == 0;
            _reason.Text = reason;
        }

        private PlanItem FindItem(int pressNo)
        {
            foreach (var i in _plan) if (i.PressNo == pressNo) return i;
            return null;
        }

        private void StartChange()
        {
            var item = FindItem(_selectedNo);
            if (item == null) return;
            var press = _source.GetPresses()[_selectedNo - 1];
            using (var dlg = new MoldChangeDialog(press.Name, item.CurrentSpec, item.NextSpec, CureRules.IsCuring(CureRules.Effective(press))))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.StartMoldChange(press.No, dlg.MoldBarcode, dlg.BadgeNo);
                Reload();
            }
        }
    }
}
