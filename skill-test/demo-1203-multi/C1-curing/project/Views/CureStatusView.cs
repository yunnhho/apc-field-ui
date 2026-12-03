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
    /// 가류기 현황: 판정판(라인 전체의 이상) → [이상 보류] 버튼 → 집계 카드 5 → 16대 배치도(2열 × 8대) + 선택 가류기 상세.
    /// 배치도는 ApcStatusTile을 ApcLayout.Slots로 놓은 판이고, 타일을 누르면 상세가 그 가류기로 바뀐다.
    /// </summary>
    internal sealed class CureStatusView : ApcTemplateView
    {
        private const int TileCols = 2, TileRows = 8;
        private const double TileFill = 0.92;

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _hold = Button("이상 보류", ApcButtonVariant.Primary, 140);
        private readonly Label _holdReason = Caption("");
        private readonly ApcValueCard _run = Card("가동", "대"), _idle = Card("대기", "대"), _fault = Card("이상", "대"),
            _mold = Card("금형교체", "대"), _today = Card("오늘 가류 수", "개");
        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[TileCols * TileRows];
        private readonly PressBoard _board = new PressBoard();
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.Fill };
        private readonly ApcValueCard _time = Card("현재 가류 시간", ""), _temp = Card("온도", "℃"), _press = Card("압력", "bar");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart(), _pressChart = new ApcTrendChart();
        private readonly Panel _detailTitled;
        private int _selected;

        public CureStatusView() : this(new SampleMainViewSource(), false) { }

        public CureStatusView(IMainViewSource source, bool hosted) : base("가류기 현황")
        {
            _source = source;
            if (hosted) Body.Padding = new Padding(0);
            _selected = FirstFault() ?? 1;

            for (int i = 0; i < _tiles.Length; i++)
            {
                _tiles[i] = new ApcStatusTile();
                _board.Controls.Add(_tiles[i]);
            }
            _board.Tiles = _tiles;
            _strip.SetItems("상태", "금형 L", "금형 R");
            _strip.Height = ApcTheme.Px(ApcLayout.FieldHeight);
            _tempChart.Reference = CureRules.TempRef;
            _tempChart.UpperLimit = CureRules.TempRef + CureRules.TempTol;
            _tempChart.LowerLimit = CureRules.TempRef - CureRules.TempTol;
            _pressChart.Reference = CureRules.PressRef;
            _pressChart.UpperLimit = CureRules.PressRef + CureRules.PressTol;
            _pressChart.LowerLimit = CureRules.PressRef - CureRules.PressTol;
            _tempChart.XLabels = _pressChart.XLabels = new[] { "11분 전", "현재" };

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "가동"), new ApcLampValue(StatusKind.Stop, "대기"),
                new ApcLampValue(StatusKind.Alarm, "이상"), new ApcLampValue(StatusKind.Info, "금형교체"));

            // 상세: 위부터 상태·금형 줄 → 값 카드 3 → 온도·압력 추이(남는 높이). Fill을 먼저 Add
            var detail = new Panel { Dock = DockStyle.Fill };
            detail.Controls.Add(FillColumns(new Control[] { Titled("온도 추이 (℃)", _tempChart), Titled("압력 추이 (bar)", _pressChart) }));
            detail.Controls.Add(Columns(S(120), new Control[] { _time, _temp, _press }));
            detail.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));
            _detailTitled = Titled("선택 가류기 상세", detail);

            // Top 도킹은 나중에 Add한 것이 위 → 배치도·상세(Fill) 먼저, 그다음 아래 줄부터
            Body.Controls.Add(FillColumns(new Control[] { Titled("가류기 배치 · 1열 CP-01~08 · 2열 CP-09~16", _board, legend), _detailTitled },
                new[] { 50f, 50f }));
            Body.Controls.Add(Columns(S(120), new Control[] { _run, _idle, _fault, _mold, _today }));
            Body.Controls.Add(Row(_hold, _holdReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            for (int i = 0; i < _tiles.Length; i++)
            {
                int no = i + 1;
                _tiles[i].Click += (s, e) => SelectPress(no);
                _tiles[i].DoubleClick += (s, e) => { SelectPress(no); OpenHold(); };
            }
            _hold.Click += (s, e) => OpenHold();
            Reload();
        }

        /// <summary>데이터가 바뀐 뒤(다른 화면에서 투입·교체·보류) 다시 읽어 그린다.</summary>
        public void Reload()
        {
            var presses = _source.GetPresses();
            int run = 0, idle = 0, fault = 0, mold = 0;
            var faults = new List<string>();
            for (int i = 0; i < _tiles.Length; i++)
            {
                var p = presses[i];
                var st = CureRules.Effective(p);
                string text = p.Name + "  " + CureRules.StateWord(st);
                if (CureRules.IsCuring(st)) text += "  " + CureRules.MmSs(CureRules.RemainingSec(p));
                _tiles[i].Text = text;
                _tiles[i].Status = CureRules.StatusOf(st);
                _tiles[i].Selected = p.No == _selected;
                if (st == PressState.Running) run++;
                else if (st == PressState.Idle) idle++;
                else if (st == PressState.MoldChange) mold++;
                else { fault++; faults.Add(p.Name + " " + CureRules.AnomalyKind(p)); }
            }
            _run.Footer = _idle.Footer = _fault.Footer = _mold.Footer = "전체 " + presses.Count + "대 중";
            _today.Footer = "오늘 누적";
            _run.Value = run.ToString(); _idle.Value = idle.ToString(); _mold.Value = mold.ToString();
            _fault.Value = fault.ToString();
            _fault.ValueStatus = fault > 0 ? StatusKind.Alarm : (StatusKind?)null;   // 집계라 테두리 없이 글자색만
            _today.Value = _source.GetTodayCureCount().ToString("#,##0");

            // 판정판 = 라인 전체의 이상(선택과 무관). 여럿이면 건수 + 앞의 둘
            if (fault > 0)
            {
                _judge.Status = StatusKind.Alarm;
                _judge.Text = "가류 이상 " + fault + "대";
                _judge.SubText = faults.Count > 1 ? faults[0] + " · " + faults[1] : faults[0];
            }
            else
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "이상 없음";
                _judge.SubText = "가동 " + run + "대 · 대기 " + idle + "대";
            }
            ShowDetail(presses[_selected - 1]);
        }

        private int? FirstFault()
        {
            foreach (var p in _source.GetPresses()) if (CureRules.AnomalyKind(p) != null) return p.No;
            return null;
        }

        private void SelectPress(int no)
        {
            _selected = no;
            Reload();
        }

        private void ShowDetail(PressInfo p)
        {
            var st = CureRules.Effective(p);
            bool judged = CureRules.IsCuring(st);   // 대기·교체 중인 가류기의 값은 판정하지 않는다
            _detailTitled.Text = p.Name + " 상세";
            _strip.SetValue("상태", CureRules.StateWord(st));
            _strip.SetValue("금형 L", p.MoldLSpec);
            _strip.SetValue("금형 R", p.MoldRSpec);

            _time.Value = judged ? CureRules.MmSs(p.ElapsedSec) : "";
            _time.Footer = "설정 " + CureRules.MmSs(CureRules.SetSeconds);
            _time.Status = judged ? (CureRules.TimeOver(p.ElapsedSec) ? StatusKind.Alarm : StatusKind.Run) : StatusKind.Stop;
            _temp.Value = CureRules.Temp0(p.TempC);
            _temp.Footer = "기준 " + CureRules.Temp0(CureRules.TempRef) + " ± " + CureRules.Temp0(CureRules.TempTol);
            _temp.Status = judged ? (CureRules.TempOut(p.TempC) ? StatusKind.Alarm : StatusKind.Run) : StatusKind.Stop;
            _press.Value = CureRules.Bar1(p.PressBar);
            _press.Footer = "기준 " + CureRules.Bar1(CureRules.PressRef) + " ± " + CureRules.Bar1(CureRules.PressTol);
            _press.Status = judged && !double.IsNaN(p.PressBar) ? (CureRules.PressOut(p.PressBar) ? StatusKind.Alarm : StatusKind.Run) : StatusKind.Stop;
            _time.ShowLamp = _temp.ShowLamp = _press.ShowLamp = judged;

            _tempChart.SetValues(_source.GetTrend(p.No, true));
            _pressChart.SetValues(_source.GetTrend(p.No, false));

            bool canHold = CureRules.AnomalyKind(p) != null;
            _hold.Enabled = canHold;
            _holdReason.Text = canHold ? "" : p.Name + " 이상 없음 · 보류 대상 아님";
        }

        private void OpenHold()
        {
            var p = _source.GetPresses()[_selected - 1];
            if (CureRules.AnomalyKind(p) == null) return;
            using (var dlg = new FaultHoldDialog(p.Name, p.TireL, p.TireR, CureRules.AnomalyText(p), _source.GetHoldReasons()))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.HoldFault(p.No, dlg.Reason, dlg.ChiefBadge);
                int? next = FirstFault();
                if (next.HasValue) _selected = next.Value;
                Reload();
            }
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        /// <summary>16대 타일을 2열 × 8행으로 놓는 판: 1열 = CP-01~08, 2열 = CP-09~16(위에서 아래로).</summary>
        private sealed class PressBoard : Panel
        {
            public ApcStatusTile[] Tiles;

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                if (Tiles == null) return;
                var slots = ApcLayout.Slots(ClientRectangle, TileCols, TileRows, TileFill, false);   // 행 단위(row-major)
                for (int i = 0; i < Tiles.Length; i++)
                {
                    var r = slots[(i % TileRows) * TileCols + i / TileRows];
                    Tiles[i].SetBounds(r.X, r.Y, r.Width, r.Height);
                }
            }
        }
    }
}
