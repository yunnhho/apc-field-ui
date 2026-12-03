using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 메인 화면: 판정판(전체 살균기 중 가장 나쁜 것) → 투입 줄(호기 + 카트 스캔 + [배치 시작]) → 투입 카트 → 살균기 4대 타일 → 선택 호기의 현재 배치.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int MachineCount = 4;

        private readonly IMainViewSource _source;
        private IList<MachineState> _machines;
        private int _selected;
        private readonly List<CartInfo> _carts = new List<CartInfo>();
        private string _rejectNote = "";

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcComboBox _target = new ApcComboBox();
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _start = Button("배치 시작", ApcButtonVariant.Primary, 130);
        private readonly Label _startReason = Caption("");
        private readonly ApcGrid _cartGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly Panel _cartTitled;
        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[MachineCount];

        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcValueCard _pv2 = Card("냉점 온도 (PV2)", "℃");
        private readonly ApcValueCard _pv1 = Card("기준 온도 (PV1)", "℃");
        private readonly ApcValueCard _pressure = Card("압력", "kgf/cm²");
        private readonly ApcValueCard _f0 = Card("F0 누적", "분");
        private readonly ApcValueCard _deviation = Card("온도 편차 누적", "초");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly Label _qaReason = Caption("");
        private readonly ApcButton _qa = Button("QA 출고 판정", ApcButtonVariant.Normal, 150);
        private readonly Panel _detail;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("레토르트 살균 배치 기록")
        {
            _source = source;
            _scan.Width = S(300);
            _target.Width = S(120);

            _strip.SetItems("배치", "제품", "살균 조건", "유지 남은");
            _strip.Dock = DockStyle.Fill;

            _cartGrid.Columns.Add(new ApcLampColumn());
            AddColumn("cart", "카트", 100, false);
            AddColumn("lot", "생산 Lot", 130, false);
            AddColumn("product", "제품", 250, true);
            AddColumn("qty", "수량(개)", 90, false);
            AddColumn("fill", "충전 완료", 110, false);
            AddColumn("wait", "충전 후(분)", 100, false);
            AddColumn("cond", "살균 조건", 100, false);
            AddColumn("verdict", "판정", 0, true);
            _cartGrid.Columns.Add(new ApcIconColumn { Name = "remove", HeaderText = "빼기", IconName = "icon_reset", Width = S(70) });
            _cartGrid.Columns["verdict"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _cartTitled = Titled("투입 카트", _cartGrid);

            var history = Button("배치 기록 조회", ApcButtonVariant.Normal, 150);
            history.Click += (s, e) => OpenHistory();
            _detail = Titled("선택 호기 현재 배치", BuildDetailBody(), _qaReason, _qa, history);
            _detail.Dock = DockStyle.Fill;

            var tileCells = new Control[MachineCount];
            for (int i = 0; i < MachineCount; i++)
            {
                _tiles[i] = new ApcStatusTile { Dock = DockStyle.Fill };
                tileCells[i] = _tiles[i];
            }

            // Fill 먼저, 그다음 아래 줄부터 위 줄 순서
            Body.Controls.Add(_detail);
            Body.Controls.Add(Columns(S(96), tileCells));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(Judge.MaxCarts)), new Control[] { _cartTitled }));
            Body.Controls.Add(Row(Caption("투입 호기"), _target, Caption("카트 바코드"), _scan, _start, _startReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            foreach (var code in _source.GetStagedCartCodes())
            {
                var info = _source.FindCart(code);
                if (info != null) _carts.Add(info);
            }
            Reload(true);

            for (int i = 0; i < MachineCount; i++)
            {
                int index = i;
                _tiles[i].Click += (s, e) => { _selected = index; ShowSelection(); };
            }
            _scan.Scanned += (s, e) => e.Accepted = OnScanned(e.Code);
            _start.Click += (s, e) => StartBatch();
            _cartGrid.CellClick += OnCartCellClick;
            _qa.Click += (s, e) => OpenQaJudge();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ---- 화면 조립 ----

        private Control BuildDetailBody()
        {
            var body = new Panel { Dock = DockStyle.Fill };
            body.Controls.Add(FillColumns(new Control[] { Titled("냉점 온도 (℃)", _tempChart), Titled("F0 누적 (분)", _f0Chart) }));
            body.Controls.Add(Columns(S(130), new Control[] { _pv2, _pv1, _pressure, _f0, _deviation }));
            body.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));
            return body;
        }

        private void AddColumn(string name, string header, int width, bool leftAligned)
        {
            var col = new DataGridViewTextBoxColumn { Name = name, HeaderText = header };
            if (width > 0) col.Width = S(width);
            if (leftAligned) col.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _cartGrid.Columns.Add(col);
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, ShowLamp = true, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        // ---- 데이터 → 화면 ----

        private void Reload(bool pickWorst)
        {
            _machines = _source.GetMachines();
            var verdicts = _machines.Select(Judge.Machine).ToList();
            for (int i = 0; i < MachineCount; i++)
            {
                _tiles[i].Text = _machines[i].No + "호기  " + Judge.StageWord(_machines[i].Stage);
                _tiles[i].Status = verdicts[i].Kind;
            }
            if (pickWorst)
            {
                int worst = verdicts.FindIndex(v => v.Kind == StatusKind.Alarm);
                _selected = worst >= 0 ? worst : 0;
            }
            ShowLine(verdicts);
            ShowTargets();
            ShowCarts();
            ShowSelection();
        }

        // 판정판 = 전체 살균기 중 가장 나쁜 것(타일 선택과 무관). 사유 문장은 여기 한 곳에만.
        private void ShowLine(IList<Verdict> verdicts)
        {
            var alarms = new List<string>();
            var warns = new List<string>();
            string firstAlarmReason = "", firstAlarmText = "";
            for (int i = 0; i < verdicts.Count; i++)
            {
                string item = _machines[i].No + "호기 " + verdicts[i].Word;
                if (verdicts[i].Kind == StatusKind.Alarm)
                {
                    alarms.Add(item);
                    if (firstAlarmReason == "")
                    {
                        firstAlarmReason = verdicts[i].Reason;
                        firstAlarmText = _machines[i].No + "호기 " + (verdicts[i].Word == "자동 보류" ? "자동 보류" : "알람");
                    }
                }
                else if (verdicts[i].Kind == StatusKind.Warn) warns.Add(item);
            }
            if (alarms.Count > 0)
            {
                _judge.Status = StatusKind.Alarm;
                _judge.Text = alarms.Count == 1 ? firstAlarmText : "조치 필요 " + alarms.Count + "건";
                _judge.SubText = alarms.Count == 1 ? firstAlarmReason : string.Join(" · ", alarms.Take(2).ToArray());
            }
            else if (warns.Count > 0)
            {
                _judge.Status = StatusKind.Warn;
                _judge.Text = "주의 " + warns.Count + "건";
                _judge.SubText = string.Join(" · ", warns.Take(2).ToArray());
            }
            else if (_machines.All(m => m.Stage == Stage.Idle))
            {
                _judge.Status = StatusKind.Stop; _judge.Text = "대기"; _judge.SubText = "카트를 스캔해 배치를 시작하세요";
            }
            else
            {
                _judge.Status = StatusKind.Run; _judge.Text = "정상 가동"; _judge.SubText = "알람·주의 없음";
            }
        }

        private void ShowTargets()
        {
            _target.Items.Clear();
            foreach (var m in _machines.Where(x => x.Stage == Stage.Idle)) _target.Items.Add(m.No + "호기");
            if (_target.Items.Count > 0) _target.SelectedIndex = 0;
            _scan.Enabled = _target.Items.Count > 0;
        }

        private int TargetMachineNo()
        {
            return _target.SelectedItem == null ? 0 : int.Parse(_target.SelectedItem.ToString().Replace("호기", ""));
        }

        private void ShowCarts()
        {
            _cartGrid.Rows.Clear();
            string firstCondition = _carts.Count > 0 ? _carts[0].SterCode : "";
            foreach (var c in _carts)
            {
                bool match = c.SterCode == firstCondition;
                int waitMin = (int)(_source.Now - c.FillEnd).TotalMinutes;
                _cartGrid.Rows.Add(match ? StatusKind.Run : StatusKind.Alarm, c.Code, c.Lot, c.ProductName, c.Pouches.ToString("#,0"),
                    c.FillEnd.ToString("HH:mm:ss"), waitMin, c.SterCode,
                    match ? "투입 가능" : "제품 불일치 · " + c.SterCode + " ≠ " + firstCondition, true);
            }
            int no = TargetMachineNo();
            _cartTitled.Text = "투입 카트" + (no > 0 ? " · " + no + "호기" : "") + " (" + _carts.Count + "/" + Judge.MaxCarts + "대)";
            ShowStartState();
        }

        private void ShowStartState()
        {
            string block = "";
            bool alarm = true;
            var mismatch = _carts.FirstOrDefault(c => c.SterCode != _carts[0].SterCode);
            if (_target.Items.Count == 0) block = "투입 가능한 호기 없음";
            else if (_carts.Count == 0) { block = "카트를 스캔하세요"; alarm = false; }
            else if (mismatch != null) block = "제품 불일치 · " + mismatch.Code + " 빼기";
            _start.Enabled = block == "";
            string text = _rejectNote != "" ? _rejectNote : block;
            _startReason.Text = text;
            _startReason.ForeColor = text != "" && (alarm || _rejectNote != "") ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void ShowSelection()
        {
            var m = _machines[_selected];
            var v = Judge.Machine(m);
            for (int i = 0; i < MachineCount; i++) _tiles[i].Selected = i == _selected;
            _detail.Text = m.No + "호기 현재 배치";

            bool idle = m.Stage == Stage.Idle;
            var c = m.Condition;
            _strip.SetValue("배치", idle ? "" : m.BatchNo + " · 카트 " + m.Carts + "대");
            _strip.SetValue("제품", idle ? "" : m.ProductName);
            _strip.SetValue("살균 조건", idle ? "" : c.Code + " · " + Judge.TempText(c.Temp) + " ℃ · " + c.HoldMinutes + "분");
            _strip.SetValue("유지 남은", idle ? "" : Judge.MinSec(m.HoldRemainSec));

            StatusKind run = idle ? StatusKind.Stop : StatusKind.Run;
            _pv2.Value = Judge.TempText(m.TempPv2); _pv2.Status = run; _pv2.Footer = idle ? "" : "냉점 프로브";
            bool dev = !idle && m.Stage == Stage.Hold && Judge.IsDeviation(m.TempPv1, c.Temp);
            _pv1.Value = Judge.TempText(m.TempPv1);
            _pv1.Status = dev ? (m.DeviationSec >= Judge.DeviationHoldSec ? StatusKind.Alarm : StatusKind.Warn) : run;
            _pv1.Footer = m.Stage == Stage.Hold ? "기준 " + Judge.TempText(c.Temp) + " 이상" : "";
            _pressure.Value = Judge.PressureText(m.Pressure);
            _pressure.Status = Judge.IsLowCoolingPressure(m.Stage, m.Pressure) ? StatusKind.Alarm : run;
            _pressure.Footer = m.Stage == Stage.Cooling ? "기준 " + Judge.MinCoolingPressure.ToString("0.00") + " 이상" : "";
            _f0.Value = Judge.F0Text(m.F0);
            _f0.Status = m.Stage == Stage.Done ? Judge.StateKind(Judge.FinalState(m.F0, c, m.DeviationSec, m.Fault)) : run;
            _f0.Footer = idle ? "" : "목표 " + Judge.F0Text(c.TargetF0) + " · 최소 " + Judge.F0Text(c.MinF0);
            _deviation.Value = idle ? "" : m.DeviationSec.ToString();
            _deviation.Status = idle ? StatusKind.Stop : m.DeviationSec >= Judge.DeviationHoldSec ? StatusKind.Alarm : m.DeviationSec > 0 ? StatusKind.Warn : StatusKind.Run;
            _deviation.Footer = idle ? "" : "보류 기준 " + Judge.DeviationHoldSec + "초";

            ShowCharts(m);

            bool canJudge = m.Stage == Stage.Done && m.Judged == Judgement.None;
            _qa.Enabled = canJudge;
            _qaReason.Text = canJudge || idle ? "" : m.Stage == Stage.Done ? "판정 완료 · " + Judge.JudgementWord(m.Judged) : "진행 중 · 완료 후 판정 가능";
        }

        private void ShowCharts(MachineState m)
        {
            var s = m.Series;
            if (s == null)
            {
                _tempChart.SetValues(new double[0]); _f0Chart.SetValues(new double[0]);
                _tempChart.XLabels = new string[0]; _f0Chart.XLabels = new string[0];
                _f0Chart.Reference = null; _f0Chart.LowerLimit = null;
                return;
            }
            var labels = new[] { s.Start.ToString("HH:mm"), s.Start.AddMinutes(s.Temp.Length / 2).ToString("HH:mm"), s.Start.AddMinutes(s.Temp.Length - 1).ToString("HH:mm") };
            _tempChart.SetValues(s.Temp); _tempChart.XLabels = labels;
            _f0Chart.SetValues(s.F0); _f0Chart.XLabels = labels;
            _f0Chart.Reference = m.Condition.TargetF0;
            _f0Chart.LowerLimit = m.Condition.MinF0;
        }

        // ---- 동작 ----

        // 스캔 한 건: 형식 → 등록 여부 → 중복 → 이미 살균 → 4대 초과 → 90분 초과 순으로 막는다.
        private bool OnScanned(string code)
        {
            string reason = CheckCart(code);
            if (reason != null)
            {
                _rejectNote = code + " 거부 · " + reason;
                ShowStartState();
                BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), reason)));
                return false;
            }
            _rejectNote = "";
            _carts.Add(_source.FindCart(code));
            ShowCarts();
            return true;
        }

        private string CheckCart(string code)
        {
            if (_target.Items.Count == 0) return "투입 가능한 호기가 없습니다.";
            if (!(code.Length == 7 && code.StartsWith("CT-") && code.Substring(3).All(char.IsDigit))) return "카트 바코드(CT-0000)가 아닙니다.";
            var info = _source.FindCart(code);
            if (info == null) return "등록되지 않은 카트입니다.";
            if (_carts.Any(c => c.Code == code)) return "이미 담은 카트입니다.";
            if (info.AlreadyBatched) return "이미 살균한 카트입니다.";
            if (_carts.Count >= Judge.MaxCarts) return "카트는 " + Judge.MaxCarts + "대까지 담을 수 있습니다.";
            int waited = (int)(_source.Now - info.FillEnd).TotalMinutes;
            if (waited > Judge.MaxWaitMinutes) return "충전 후 " + waited + "분 경과 (" + Judge.MaxWaitMinutes + "분 이내 살균 시작)";
            return null;
        }

        private void OnCartCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || !(_cartGrid.Columns[e.ColumnIndex] is ApcIconColumn)) return;
            if (!ApcIconColumn.IsEnabled(_cartGrid.Rows[e.RowIndex].Cells[e.ColumnIndex])) return;
            _carts.RemoveAt(e.RowIndex);
            _rejectNote = "";
            ShowCarts();
        }

        private void StartBatch()
        {
            int no = TargetMachineNo();
            if (no == 0 || !_start.Enabled) return;
            _source.StartBatch(no, _carts.Select(c => c.Code).ToList());
            _carts.Clear();
            _rejectNote = "";
            Reload(false);
            _selected = no - 1;
            ShowSelection();
        }

        private void OpenQaJudge()
        {
            var m = _machines[_selected];
            var batch = _source.GetBatchForJudgement(m.No);
            if (batch == null) return;
            using (var dlg = new QaJudgeDialog(batch, _source))
            {
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK) Reload(false);
            }
        }

        private void OpenHistory()
        {
            using (var form = new HistoryForm(_source)) form.ShowDialog(FindForm());
        }
    }
}
