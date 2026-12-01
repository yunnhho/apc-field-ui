using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 메인 화면. 위에서부터: 라인 전체 판정판 + 선택 도금조 전류·전압·온도 → 투입 처리(스캔 + 투입 확인) → 선택 조·투입 예정 조건
    /// → SAP 미전송 → 도금조 8개 현황 | 최근 알람 이력. 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed partial class MainView : ApcTemplateView
    {
        private const int DefaultSelectedTank = 5;   // 처음에는 가장 문제인 조를 보여 준다

        private readonly IMainViewSource _source;
        private IList<TankInfo> _tanks;
        private int _sel;
        private bool _loading;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _cur = new ApcValueCard { Dock = DockStyle.Fill, ShowLamp = true };
        private readonly ApcValueCard _volt = new ApcValueCard { Dock = DockStyle.Fill };
        private readonly ApcValueCard _temp = new ApcValueCard { Dock = DockStyle.Fill, ShowLamp = true };
        private readonly ApcInfoStrip _selStrip = new ApcInfoStrip { Dock = DockStyle.Fill };
        private readonly ApcInfoStrip _planStrip = new ApcInfoStrip { Dock = DockStyle.Fill };
        private readonly ApcNoticeBar _sap = new ApcNoticeBar();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false, FillRows = true };
        private readonly ApcGrid _alarmGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcButton _force = Button("강제 종료", ApcButtonVariant.Danger, 110);
        private readonly ApcButton _history = Button("실적 조회", ApcButtonVariant.Normal, 110);
        private readonly Label _forceReason = Caption("");

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("동도금 Lot 투입 관리")
        {
            _source = source;
            _sel = DefaultSelectedTank - 1;
            _selStrip.SetItems("선택 조", "랙", "Lot", "동두께 · 밀도", "도금 시간 (분)");
            _planStrip.SetItems("투입 판넬 (장)", "면적 (dm²)", "전류 SV (A)", "도금 시간 (분)");
            _selStrip.Height = _planStrip.Height = S(ApcLayout.FieldHeight);
            BuildTankGrid();
            BuildAlarmGrid();
            var inputRow = BuildInputRow();
            LoadAll();

            // Top 도킹은 나중에 Add한 것이 위 → Fill 먼저, 그다음 화면 아래쪽 줄부터
            var tankCell = new Panel { Dock = DockStyle.Fill };
            var tankTitled = Titled("도금조 현황", _grid, _history, _forceReason, _force);
            tankTitled.Dock = DockStyle.Fill;
            var sapRow = Columns(_sap.Height, new Control[] { _sap });
            sapRow.Dock = DockStyle.Bottom;
            tankCell.Controls.Add(tankTitled);
            var legend = new ApcStatusLegend { Dock = DockStyle.Left };
            legend.SetItems(new ApcLampValue(StatusKind.Run, "도금 중·정상"), new ApcLampValue(StatusKind.Stop, "대기"), new ApcLampValue(StatusKind.Warn, "경고"), new ApcLampValue(StatusKind.Alarm, "알람"));
            var legendRow = Columns(S(ApcLayout.FieldHeight), new Control[] { legend });
            legendRow.Dock = DockStyle.Bottom;
            tankCell.Controls.Add(legendRow);
            var selRow = Columns(_selStrip.Height, new Control[] { _selStrip });
            selRow.Dock = DockStyle.Bottom;
            tankCell.Controls.Add(selRow);
            tankCell.Controls.Add(sapRow);
            Body.Controls.Add(FillColumns(new Control[] { tankCell, Titled("최근 알람 이력", _alarmGrid) }, new[] { 58f, 42f }));
            Body.Controls.Add(Columns(_planStrip.Height, new Control[] { _planStrip }));
            Body.Controls.Add(inputRow);
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _cur, _volt, _temp }, new[] { 40f, 20f, 20f, 20f }));

            // 이벤트는 모든 컨트롤을 만든 뒤에 연결한다(Rows.Add·Clear가 생성 중에 이벤트를 일으킨다)
            _grid.SelectionChanged += (s, e) => OnTankSelected();
            _force.Click += (s, e) => ForceEnd();
            _history.Click += (s, e) => OpenHistory();
            WireInput();
            EvaluateInput();
        }

        private void BuildTankGrid()
        {
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("no", "도금조");
            _grid.Columns.Add("lot", "Lot");
            _grid.Columns.Add("sv", "전류 SV(A)");
            _grid.Columns.Add("pv", "전류 PV(A)");
            _grid.Columns.Add("temp", "온도(℃)");
            _grid.Columns.Add("left", "남은 시간");
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["lot"].FillWeight = 170;   // "P26110004087 외 1"이 잘리지 않게
        }

        private void BuildAlarmGrid()
        {
            _alarmGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _alarmGrid.Columns.Add("time", "시각");
            _alarmGrid.Columns.Add("unit", "대상");
            _alarmGrid.Columns.Add("text", "내용");
            _alarmGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _alarmGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;   // 긴 글만 왼쪽
        }

        private void LoadAll()
        {
            _loading = true;
            _tanks = _source.GetTanks();
            ShowTanks();
            _alarmGrid.Rows.Clear();
            foreach (var a in _source.GetRecentAlarms())
                _alarmGrid.Rows.Add(a.Kind, a.Time.ToString("HH:mm:ss"), a.Unit, a.Text);
            ShowUnsent();
            _loading = false;
            ShowSelected();
            ShowJudge();
        }

        private void ShowTanks()
        {
            var now = _source.Now;
            _grid.Rows.Clear();
            foreach (var t in _tanks)
            {
                var v = PlatingRules.Judge(t, now);
                string lot = t.Lots.Count == 0 ? "" : t.Lots.Count == 1 ? t.Lots[0].Code : t.Lots[0].Code + " 외 " + (t.Lots.Count - 1);
                string left = t.Mode == TankMode.Idle ? "" : PlatingRules.Clock(PlatingRules.Remaining(t, now));
                int i = _grid.Rows.Add(new ApcLampValue(v.Kind, v.Word), t.No + "조", lot,
                    t.CurrentSv.HasValue ? PlatingRules.F0(t.CurrentSv.Value) : "",
                    t.CurrentPv.HasValue ? PlatingRules.F0(t.CurrentPv.Value) : "",
                    t.TempC.HasValue ? PlatingRules.F1(t.TempC.Value) : "", left);
                if (v.CurrentOut) Emphasize(_grid.Rows[i].Cells["pv"], StatusKind.Alarm);
                if (v.TempOut) Emphasize(_grid.Rows[i].Cells["temp"], StatusKind.Warn);
            }
            _grid.CurrentCell = _grid.Rows[_sel].Cells["no"];
            _grid.Rows[_sel].Selected = true;
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void OnTankSelected()
        {
            if (_loading || _grid.CurrentRow == null) return;
            _sel = _grid.CurrentRow.Index;
            ShowSelected();
            EvaluateInput();
        }

        private TankInfo SelectedTank { get { return _tanks[_sel]; } }

        private void ShowSelected()
        {
            var t = SelectedTank;
            var v = PlatingRules.Judge(t, _source.Now);
            bool run = t.Mode != TankMode.Idle;
            string prefix = t.No + "조 ";

            _cur.Title = prefix + "전류 PV";
            _cur.Unit = "A";
            _cur.Value = t.CurrentPv.HasValue ? PlatingRules.F0(t.CurrentPv.Value) : "";
            _cur.Footer = t.CurrentSv.HasValue ? "SV " + PlatingRules.F0(t.CurrentSv.Value) + " A" : "";
            _cur.Status = !t.CurrentPv.HasValue ? StatusKind.Stop : v.CurrentOut ? StatusKind.Alarm : StatusKind.Run;

            _volt.Title = prefix + "전압 PV";
            _volt.Unit = "V";
            _volt.Value = t.VoltageV.HasValue ? PlatingRules.F2(t.VoltageV.Value) : "";
            _volt.Status = t.VoltageV.HasValue ? StatusKind.Run : StatusKind.Stop;

            _temp.Title = prefix + "온도 PV";
            _temp.Unit = "℃";
            _temp.Value = t.TempC.HasValue ? PlatingRules.F1(t.TempC.Value) : "";
            _temp.Footer = "관리 " + PlatingRules.F1(PlatingRules.TempWarnLow) + " ~ " + PlatingRules.F1(PlatingRules.TempWarnHigh) + " ℃";
            _temp.Status = !t.TempC.HasValue ? StatusKind.Stop : v.TempOut ? StatusKind.Warn : run ? StatusKind.Run : StatusKind.Stop;

            _selStrip.SetValue("선택 조", t.No + "조");
            _selStrip.SetValue("랙", t.Rack ?? "");
            var codes = new List<string>();
            foreach (var l in t.Lots) codes.Add(l.Code);
            _selStrip.SetValue("Lot", codes.Count == 0 ? "" : codes.Count == 1 ? codes[0] : codes[0] + " 외 " + (codes.Count - 1));
            _selStrip.SetValue("동두께 · 밀도", t.Lots.Count == 0 ? "" : t.Spec + " · " + PlatingRules.F1(PlatingRules.DensityAsd(t.Spec)) + " ASD");
            _selStrip.SetValue("도금 시간 (분)", t.Lots.Count == 0 ? "" : PlatingRules.Minutes(t.Spec).ToString());

            _force.Enabled = t.Mode == TankMode.Plating;
            _forceReason.Text = t.Mode == TankMode.Idle ? "종료할 랙 없음" : t.Mode == TankMode.Done ? "도금 완료 · 랙 인출 대기" : "";
        }

        // 라인 전체 판정: 가장 나쁜 조. 타일 선택과 무관.
        private void ShowJudge()
        {
            var now = _source.Now;
            int worst = 0, plating = 0;
            foreach (var t in _tanks)
            {
                if (t.Mode == TankMode.Plating) plating++;
                worst = Math.Max(worst, Rank(PlatingRules.Judge(t, now).Kind));
            }
            if (worst == 0)
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "전 도금조 정상";
                _judge.SubText = "도금 중 " + plating + "개 · 대기 " + (_tanks.Count - plating) + "개";
                return;
            }
            var hits = new List<string[]>();   // 조 이름, 짧은 사유, 상세
            foreach (var t in _tanks)
            {
                var v = PlatingRules.Judge(t, now);
                if (Rank(v.Kind) != worst) continue;
                hits.Add(new[] { t.No + "조", v.Word.Substring(v.Word.IndexOf("· ") + 2), v.Reason });
            }
            _judge.Status = worst == 3 ? StatusKind.Alarm : StatusKind.Warn;
            if (hits.Count == 1)
            {
                _judge.Text = hits[0][0] + " " + hits[0][1];
                _judge.SubText = hits[0][2];
                return;
            }
            _judge.Text = (worst == 3 ? "알람 " : "경고 ") + hits.Count + "건";
            _judge.SubText = hits[0][0] + " " + hits[0][1] + " · " + hits[1][0] + " " + hits[1][1] + (hits.Count > 2 ? " 외 " + (hits.Count - 2) : "");
        }

        private static int Rank(StatusKind k) { return k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : 0; }

        private void ShowUnsent()
        {
            var list = _source.GetUnsent();
            if (list.Count == 0)
            {
                _sap.Status = StatusKind.Run;
                _sap.Text = "SAP 전송 정상";
                _sap.Detail = "";
                return;
            }
            var parts = new List<string>();
            for (int i = 0; i < Math.Min(3, list.Count); i++) parts.Add(list[i].TankNo + "조 " + list[i].LotCode);
            _sap.Status = StatusKind.Warn;
            _sap.Text = "SAP 미전송 " + list.Count + "건";
            _sap.Detail = string.Join(" · ", parts.ToArray()) + (list.Count > 3 ? " 외 " + (list.Count - 3) : "") + " (완료 실적 재전송 대기)";
        }

        private void ForceEnd()
        {
            var t = SelectedTank;
            if (t.Mode != TankMode.Plating) return;
            var codes = new List<string>();
            foreach (var l in t.Lots) codes.Add(l.Code);
            string lots = codes.Count == 1 ? codes[0] : codes[0] + " 외 " + (codes.Count - 1);
            using (var dlg = new ForceEndDialog(t.No, t.Rack, lots, PlatingRules.Clock(PlatingRules.Remaining(t, _source.Now)), _source.IsForeman))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ForceEnd(t.No, dlg.Badge, dlg.Reason, dlg.Detail);
            }
            LoadAll();
            EvaluateInput();
        }

        private void OpenHistory()
        {
            using (var win = new ResultHistoryWindow(_source)) win.ShowDialog(FindForm());
        }
    }
}
