using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;
using RetortBatchRecorder.Domain;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 메인 화면: 판정판(라인 전체의 가장 나쁜 호기) → 배치 투입 줄(스캔 + Primary) → [호기 현황 표 + 이벤트 | 선택 호기 상세].
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private IList<UnitSnapshot> _units;
        private int _selected = 2;   // 0 기준 호기 번호. 처음엔 알람 호기(3호기)를 보여 준다
        private bool _loading = true;
        private readonly List<Cart> _picked = new List<Cart>();

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcComboBox _target = new ApcComboBox();
        private readonly ApcScanBox _scan = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _start, _clear, _qa, _history;
        private readonly Label _startReason = Caption(""), _qaReason = Caption("");
        private readonly ApcInfoStrip _cartStrip = new ApcInfoStrip();
        private readonly ApcGrid _unitGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcGrid _eventGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcInfoStrip _batchStrip = new ApcInfoStrip();
        private readonly ApcValueCard _pv1 = Card("온도 PV 1 (기준)", "℃", true), _pv2 = Card("온도 PV 2 (냉점)", "℃", false),
            _pressure = Card("압력", "kgf/cm²", true), _f0 = Card("F0 누적", "분", true), _hold = Card("유지 남은 시간", "", false);
        private readonly ApcBar _f0Bar = new ApcBar { Dock = DockStyle.Fill };
        private readonly ApcTrendChart _pvChart = new ApcTrendChart { Dock = DockStyle.Fill, XLabels = new[] { "시작", "현재" } };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, XLabels = new[] { "F0 상승 시작", "현재" } };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("레토르트 살균 배치 기록")
        {
            _source = source;
            _units = source.GetUnits();

            _target.Width = S(110);
            for (int i = 1; i <= _units.Count; i++) _target.Items.Add(i + "호기");
            _target.SelectedIndex = FirstIdleIndex();
            _scan.Width = S(260);
            _start = Button("배치 시작", ApcButtonVariant.Primary, 130);
            _clear = Button("카트 비우기", ApcButtonVariant.Normal, 130);
            _qa = Button("QA 출고 판정", ApcButtonVariant.Normal, 130);
            _history = Button("배치 기록 조회", ApcButtonVariant.Normal, 140);
            _cartStrip.SetItems("살균 조건", "카트 1", "카트 2", "카트 3", "카트 4");
            _cartStrip.Dock = DockStyle.None;
            _cartStrip.Width = _cartStrip.PreferredWidth + S(260);
            _batchStrip.SetItems("호기", "배치 번호", "제품", "카트");

            BuildUnitGrid();
            BuildEventGrid();
            Compose();
            Reload();

            _target.SelectedIndexChanged += (s, e) => UpdateStartState();
            _scan.Scanned += OnScanned;
            _start.Click += (s, e) => StartBatch();
            _clear.Click += (s, e) => { _picked.Clear(); ShowPicked(); };
            _qa.Click += (s, e) => OpenJudge();
            _history.Click += (s, e) => { using (var f = new BatchHistoryForm(_source)) f.ShowDialog(FindForm()); };
            _unitGrid.SelectionChanged += (s, e) =>
            {
                if (_loading || _unitGrid.CurrentRow == null) return;
                _selected = _unitGrid.CurrentRow.Index;
                ShowDetail();
                UpdateQaState();
            };
            _loading = false;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ---- 배치 ----

        private void Compose()
        {
            // 왼쪽: 호기 현황 표(4줄 고정) 위, 이벤트 이력(Fill) 아래
            var left = new Panel { Dock = DockStyle.Fill };
            left.Controls.Add(Titled("최근 이벤트", _eventGrid));
            var unitCell = Titled("살균기 현황", _unitGrid, _qaReason, _qa, _history);
            left.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4), true), new Control[] { unitCell }));

            // 오른쪽: 선택 호기 상세. 추이(Fill) 아래, 위로 F0 막대 → 카드 → 배치 정보
            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(FillColumns(new Control[]
            {
                Titled("냉점 온도 PV 2 추이 (회색 점선 = 살균 온도)", _pvChart),
                Titled("F0 누적 추이 (회색 점선 = 목표, 빨간 점선 = 최소)", _f0Chart),
            }));
            right.Controls.Add(Columns(TitledHeight(S(44)), new Control[] { Titled("F0 누적 대 최소·목표 (분)", _f0Bar) }));
            right.Controls.Add(Columns(S(120), new Control[] { _pv1, _pv2, _pressure, _f0, _hold }));
            right.Controls.Add(Columns(_batchStrip.Height, new Control[] { _batchStrip }));

            Body.Controls.Add(FillColumns(new Control[] { left, right }, new[] { 46f, 54f }));
            Body.Controls.Add(Row(Caption("투입 카트"), _cartStrip));
            Body.Controls.Add(Row(Caption("살균기"), _target, Caption("카트 바코드"), _scan, _clear, _start, _startReason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));
        }

        private void BuildUnitGrid()
        {
            _unitGrid.Columns.Add(new ApcLampColumn());
            _unitGrid.Columns.Add("unit", "호기");
            _unitGrid.Columns.Add("stage", "공정 단계");
            _unitGrid.Columns.Add("pv1", "PV 1(℃)");
            _unitGrid.Columns.Add("pv2", "PV 2(℃)");
            _unitGrid.Columns.Add("f0", "F0(분)");
            _unitGrid.Columns.Add("text", "내용");
            foreach (DataGridViewColumn c in _unitGrid.Columns)
                if (!(c is ApcLampColumn) && c.Name != "text") c.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            _unitGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _unitGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void BuildEventGrid()
        {
            _eventGrid.Columns.Add(new ApcLampColumn());
            _eventGrid.Columns.Add("time", "시각");
            _eventGrid.Columns.Add("unit", "호기");
            _eventGrid.Columns.Add("text", "내용");
            _eventGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _eventGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private int FirstIdleIndex()
        {
            for (int i = 0; i < _units.Count; i++) if (_units[i].Stage == Stage.Idle) return i;
            return 0;
        }

        private UnitSnapshot Target { get { return _units[_target.SelectedIndex]; } }

        // ---- 갱신 ----

        private void Reload()
        {
            bool wasLoading = _loading;
            _loading = true;
            _units = _source.GetUnits();
            _unitGrid.Rows.Clear();
            foreach (var u in _units)
            {
                var v = Sterilization.Judge(u);
                bool idle = u.Stage == Stage.Idle;
                _unitGrid.Rows.Add(v.Kind, u.Name, Sterilization.StageName(u.Stage),
                    idle ? "" : Sterilization.TempText(u.Pv1), idle ? "" : Sterilization.TempText(u.Pv2),
                    idle ? "" : Sterilization.F0Text(u.F0), v.Short);
            }
            _unitGrid.CurrentCell = _unitGrid.Rows[_selected].Cells[1];
            _unitGrid.Rows[_selected].Selected = true;

            _eventGrid.Rows.Clear();
            foreach (var e in _source.GetRecentEvents())
                _eventGrid.Rows.Add(e.Kind, e.Time.ToString("HH:mm:ss"), e.Unit + "호기", e.Text);

            UpdateJudge();
            ShowDetail();
            ShowPicked();
            UpdateQaState();
            _loading = wasLoading;
        }

        private void UpdateJudge()
        {
            int best = 0;
            var worst = new List<UnitSnapshot>();
            foreach (var u in _units)
            {
                int rank = Rank(Sterilization.Judge(u).Kind);
                if (rank > best) { best = rank; worst.Clear(); }
                if (rank == best) worst.Add(u);
            }
            if (best == 0) { _judge.Status = StatusKind.Stop; _judge.Text = "전 호기 대기"; _judge.SubText = "배치를 투입하세요"; return; }
            if (best == 1) { _judge.Status = StatusKind.Run; _judge.Text = "정상 가동"; _judge.SubText = "가동 중인 호기에 이상 없음"; return; }
            var kind = Sterilization.Judge(worst[0]).Kind;
            string word = kind == StatusKind.Alarm ? "알람" : "주의";
            _judge.Status = kind;
            if (worst.Count == 1)
            {
                _judge.Text = worst[0].Name + " " + word;
                _judge.SubText = Sterilization.Judge(worst[0]).Long;
                return;
            }
            var names = new List<string>();
            foreach (var u in worst) names.Add(u.Name);
            _judge.Text = word + " " + worst.Count + "건";
            _judge.SubText = string.Join(" · ", names.ToArray());
        }

        private static int Rank(StatusKind k)
        {
            return k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : k == StatusKind.Run ? 1 : 0;
        }

        private void ShowDetail()
        {
            var u = _units[_selected];
            var c = u.Condition;
            bool idle = u.Stage == Stage.Idle;
            var v = Sterilization.Judge(u);

            _batchStrip.SetValue("호기", u.Name);
            _batchStrip.SetValue("배치 번호", idle ? "" : u.BatchNo);
            _batchStrip.SetValue("제품", idle ? "" : c.Label);
            _batchStrip.SetValue("카트", idle ? "" : string.Join(" · ", u.Carts));

            _pv1.Value = idle ? "" : Sterilization.TempText(u.Pv1);
            _pv1.Footer = idle ? "" : "살균 온도 " + Sterilization.TempText(c.Temp);
            _pv1.Status = idle ? StatusKind.Stop
                : u.Stage == Stage.Hold && Sterilization.BelowSterilTemp(u.Pv1, c) ? StatusKind.Warn : StatusKind.Run;
            _pv2.Value = idle ? "" : Sterilization.TempText(u.Pv2);
            _pv2.Status = idle ? StatusKind.Stop : StatusKind.Run;
            _pressure.Value = idle ? "" : Sterilization.PressureText(u.Pressure);
            _pressure.Status = idle ? StatusKind.Stop
                : u.Stage == Stage.Cool && u.Pressure < Sterilization.MinCoolPressure ? StatusKind.Alarm : StatusKind.Run;

            _f0.Value = idle ? "" : Sterilization.F0Text(u.F0);
            _f0.Footer = idle ? "" : "최소 " + Sterilization.F0Text(c.MinF0) + " · 목표 " + Sterilization.F0Text(c.TargetF0);
            _f0.Status = idle ? StatusKind.Stop
                : u.Stage == Stage.Done ? Sterilization.KindOf(Sterilization.StateOf(u.F0, c, u.DeviationSec, u.Faulted)) : StatusKind.Run;

            bool holdStarted = u.Stage == Stage.Hold || u.Stage == Stage.Cool || u.Stage == Stage.Done;
            _hold.Value = holdStarted ? Sterilization.Clock(u.HoldTotalSec - u.HoldElapsedSec) : "";
            _hold.Footer = holdStarted ? "경과 " + Sterilization.Clock(u.HoldElapsedSec) + " / " + Sterilization.Clock(u.HoldTotalSec) : "";
            _hold.Status = holdStarted ? StatusKind.Run : StatusKind.Stop;

            _f0Bar.Minimum = 0;
            _f0Bar.Maximum = idle ? 1 : c.TargetF0 * 1.5;
            _f0Bar.BandLow = idle ? double.NaN : c.MinF0;
            _f0Bar.BandHigh = idle ? double.NaN : c.TargetF0;
            _f0Bar.Value = idle ? double.NaN : u.F0;
            _f0Bar.Text = idle ? "" : Sterilization.F0Text(u.F0);
            _f0Bar.Status = _f0.Status;

            _pvChart.Reference = idle ? (double?)null : c.Temp;
            _pvChart.SetValues(u.Pv2Trend);
            _f0Chart.Reference = idle ? (double?)null : c.TargetF0;
            _f0Chart.LowerLimit = idle ? (double?)null : c.MinF0;
            _f0Chart.SetValues(idle ? u.F0Trend : TrimLeadingZero(u.F0Trend, c.TargetF0));
        }

        // 차트 세로축은 값 범위 + 5% 여유로 눈금을 잡아 0 근처 값이 있으면 음수(-5)까지 내려간다.
        // F0는 음수가 없으므로, 여유 안으로 들어가는 0 근처 앞부분을 빼서 축이 0에서 시작하게 한다.
        private static double[] TrimLeadingZero(double[] values, double target)
        {
            double top = target;
            foreach (var v in values) top = Math.Max(top, v);
            double threshold = top * 0.06;
            int first = Array.FindIndex(values, v => v >= threshold);
            if (first < 0) return new double[0];
            var cut = new double[values.Length - first];
            Array.Copy(values, first, cut, 0, cut.Length);
            return cut;
        }

        // ---- 배치 투입 ----

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            string error;
            if (Target.Stage != Stage.Idle) error = Target.Name + "는 " + Sterilization.StageName(Target.Stage) + " 단계입니다 · 대기 호기를 고르세요";
            else if (!code.StartsWith("CT-")) error = "카트 바코드가 아닙니다 · " + code;
            else error = CartRules.Check(code, _source.FindCart(code), _picked, _source.Now);
            if (error != null)
            {
                e.Accepted = false;
                BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), error)));   // 스캔 처리가 끝난 뒤 경고창
                return;
            }
            _picked.Add(_source.FindCart(code));
            ShowPicked();
        }

        private void ShowPicked()
        {
            var cond = _picked.Count > 0 ? Sterilization.Find(_picked[0].ConditionCode) : null;
            _cartStrip.SetValue("살균 조건", cond == null ? "" : cond.Label);
            for (int i = 0; i < Sterilization.MaxCartsPerBatch; i++)
                _cartStrip.SetValue("카트 " + (i + 1), i < _picked.Count ? _picked[i].Code : "");
            UpdateStartState();
        }

        private void UpdateStartState()
        {
            string reason = "";
            if (Target.Stage != Stage.Idle) reason = Target.Name + " " + Sterilization.StageName(Target.Stage) + " 단계 · 투입 불가";
            else if (_picked.Count == 0) reason = "카트를 스캔하세요";
            _start.Enabled = reason.Length == 0;
            _startReason.Text = reason;
            _clear.Enabled = _picked.Count > 0;
        }

        private void StartBatch()
        {
            var unit = Target;
            var cond = Sterilization.Find(_picked[0].ConditionCode);
            string msg = unit.Name + "에 카트 " + _picked.Count + "대 (" + cond.Label + ")로 배치를 시작할까요?";
            if (!ApcDialog.Confirm(FindForm(), msg, "시작", ApcButtonVariant.Primary)) return;
            var codes = new List<string>();
            foreach (var c in _picked) codes.Add(c.Code);
            _source.StartBatch(unit.Number, cond.Code, codes);
            _picked.Clear();
            _selected = unit.Number - 1;
            _target.SelectedIndex = FirstIdleIndex();
            Reload();
        }

        // ---- QA 판정 ----

        private void UpdateQaState()
        {
            var u = _units[_selected];
            bool ready = u.Stage == Stage.Done && _source.GetPendingJudge(u.Number) != null;
            _qa.Enabled = ready;
            _qaReason.Text = ready ? "" : "완료 배치 없음 · " + u.Name + " " + Sterilization.StageName(u.Stage);
        }

        private void OpenJudge()
        {
            var u = _units[_selected];
            var rec = _source.GetPendingJudge(u.Number);
            if (rec == null) return;
            using (var dlg = new QaJudgeDialog(rec, _source.FindQaName))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SubmitJudgement(rec.BatchNo, dlg.Decision, dlg.Remark, dlg.QaName);
                Reload();
            }
        }

        private static ApcValueCard Card(string title, string unit, bool hasVerdict)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, ShowLamp = hasVerdict };
        }
    }
}
