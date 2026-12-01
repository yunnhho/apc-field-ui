using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 살균 배치 기록·출고 판정 메인 화면.
    /// 판정판(전 호기 최악) → 투입 줄(호기 선택·카트 스캔·[배치 시작]) → 왼쪽: 호기 현황·투입 카트·이벤트 / 오른쪽: 선택 호기 배치 상세·추이.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int RetortCount = 4;
        private const int InitialSelectedRetort = 1;   // 샘플: 알람 중인 2호기 (인덱스)

        private readonly IMainViewSource _source;
        private readonly List<string> _staged = new List<string>();
        private IList<RetortState> _retorts;
        private bool _loading;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcComboBox _startRetort = new ApcComboBox();
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _start = Button("배치 시작", ApcButtonVariant.Primary, 130);
        private readonly Label _startReason = Caption("");

        private readonly ApcGrid _retortGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcButton _qa = Button("QA 출고 판정", ApcButtonVariant.Normal, 140);
        private readonly ApcButton _history = Button("배치 기록 조회", ApcButtonVariant.Normal, 150);
        private readonly Label _qaReason = Caption("");
        private readonly ApcGrid _stageGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcGrid _eventGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly Panel _stagePanel;

        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcValueCard _pv1 = Card("PV 1", "℃");
        private readonly ApcValueCard _pv2 = Card("PV 2", "℃");
        private readonly ApcValueCard _pressure = Card("압력", "kgf/cm²");
        private readonly ApcValueCard _f0 = Card("F0 누적", "분");
        private readonly ApcValueCard _elapsed = Card("유지 경과", "");
        private readonly ApcValueCard _remain = Card("유지 남은 시간", "");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("살균 배치 기록")
        {
            _source = source;
            _retorts = source.GetRetorts();

            for (int i = 1; i <= RetortCount; i++) _startRetort.Items.Add(i + "호기");
            _startRetort.SelectedIndex = 2;
            _startRetort.Width = S(110);
            _scan.Width = S(280);

            BuildRetortGrid();
            BuildStageGrid();
            BuildEventGrid();
            _stagePanel = Titled("투입 카트", _stageGrid);
            _strip.SetItems("배치 번호", "제품", "조건", "카트");
            _tempChart.XLabels = _f0Chart.XLabels = new[] { "30분 전", "15분 전", "현재" };

            var retortPanel = Titled("살균기 현황", _retortGrid, _qaReason, _qa, _history);
            var left = new Panel { Dock = DockStyle.Fill };
            left.Controls.Add(Titled("최근 이벤트", _eventGrid));
            left.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(BatchRules.MaxCarts)), new Control[] { _stagePanel }));
            left.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(RetortCount), true), new Control[] { retortPanel }));

            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(FillColumns(new Control[] { Titled("PV 2 온도 추이 (℃)", _tempChart), Titled("F0 누적 추이 (분)", _f0Chart) }));
            right.Controls.Add(Columns(S(110), new Control[] { _f0, _elapsed, _remain }));
            right.Controls.Add(Columns(S(110), new Control[] { _pv1, _pv2, _pressure }));
            right.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));

            Body.Controls.Add(FillColumns(new Control[] { left, right }, new[] { 50f, 50f }));
            Body.Controls.Add(Row(Caption("살균기"), _startRetort, Caption("카트 바코드"), _scan, _start, _startReason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));

            foreach (var code in source.GetPendingCartCodes()) StageCart(code);
            LoadEvents();
            RefreshStageGrid();
            ReloadStates(InitialSelectedRetort);

            // 이벤트는 모든 컨트롤을 만든 뒤 마지막에 연결한다
            _scan.Scanned += OnScanned;
            _startRetort.SelectedIndexChanged += (s, e) => UpdateStart();
            _start.Click += (s, e) => StartBatch();
            _retortGrid.SelectionChanged += (s, e) => { if (!_loading) ShowSelected(); };
            _qa.Click += (s, e) => OpenQaDialog();
            _history.Click += (s, e) => OpenHistory();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ---- 표 구성 ----

        private void BuildRetortGrid()
        {
            _retortGrid.Columns.Add("no", "호기");
            _retortGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _retortGrid.Columns.Add("stage", "단계");
            _retortGrid.Columns.Add("pv1", "PV 1(℃)");
            _retortGrid.Columns.Add("f0", "F0(분)");
            _retortGrid.Columns.Add("remain", "유지 남은(mm:ss)");
            _retortGrid.Columns.Add("note", "내용");
            for (int i = 0; i < _retortGrid.Columns.Count; i++)
            {
                var c = _retortGrid.Columns[i];
                if (c is ApcLampColumn) continue;
                if (c.Name == "note") { c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft; }
                else c.Width = S(c.Name == "remain" ? 150 : 90);
            }
        }

        private void BuildStageGrid()
        {
            _stageGrid.Columns.Add("cart", "카트");
            _stageGrid.Columns.Add("lot", "Lot");
            _stageGrid.Columns.Add("product", "제품");
            _stageGrid.Columns.Add("cond", "조건");
            _stageGrid.Columns.Add("filled", "충전 완료");
            _stageGrid.Columns.Add("age", "충전 후(분)");
            foreach (DataGridViewColumn c in _stageGrid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void BuildEventGrid()
        {
            _eventGrid.Columns.Add("time", "시각");
            _eventGrid.Columns.Add("no", "호기");
            _eventGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _eventGrid.Columns.Add("text", "내용");
            _eventGrid.Columns[0].Width = _eventGrid.Columns[1].Width = S(80);
            _eventGrid.Columns[3].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _eventGrid.Columns[3].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void LoadEvents()
        {
            _eventGrid.Rows.Clear();
            foreach (var e in _source.GetEvents())
                _eventGrid.Rows.Add(e.Time.ToString("HH:mm:ss"), e.RetortNo + "호기", e.Kind, e.Text);
        }

        // ---- 호기 현황 ----

        /// <summary>데이터 원본을 다시 읽어 호기 현황·판정판·상세를 갱신한다(주기 갱신에도 이것을 부른다).</summary>
        public void ReloadStates(int selectIndex)
        {
            _retorts = _source.GetRetorts();
            _loading = true;
            _retortGrid.Rows.Clear();
            foreach (var r in _retorts)
            {
                var v = BatchRules.Live(r);
                _retortGrid.Rows.Add(r.No + "호기", new ApcLampValue(v.Kind, v.Text), BatchRules.StageText(r.Stage),
                    double.IsNaN(r.Pv1) ? "" : BatchRules.F1(r.Pv1), double.IsNaN(r.F0) ? "" : BatchRules.F1(r.F0),
                    RemainText(r), NoteText(r, v));
            }
            var row = _retortGrid.Rows[selectIndex];
            _retortGrid.CurrentCell = row.Cells[0];
            row.Selected = true;
            _loading = false;
            ShowJudge();
            ShowSelected();
            UpdateStart();
        }

        private static string RemainText(RetortState r)
        {
            if (r.Stage < Stage.Holding) return "";
            var c = BatchRules.Find(r.ConditionCode);
            return BatchRules.Mmss(Math.Max(0, c.HoldMin * 60 - r.HoldElapsedSec));
        }

        private static string NoteText(RetortState r, Verdict v)
        {
            var parts = new List<string>();
            if (v.ShortReason.Length > 0) parts.Add(v.ShortReason);
            if (r.Stage == Stage.Done) parts.Add(r.Judged ? "판정 완료" : "QA 판정 대기");
            return string.Join(" · ", parts.ToArray());
        }

        private int SelectedIndex()
        {
            return _retortGrid.CurrentRow == null ? InitialSelectedRetort : _retortGrid.CurrentRow.Index;
        }

        /// <summary>판정판은 전 호기 중 가장 나쁜 것을 말한다(타일 선택과 무관).</summary>
        private void ShowJudge()
        {
            StatusKind worst = StatusKind.Stop;
            foreach (var r in _retorts) worst = Worse(worst, BatchRules.Live(r).Kind);
            var hits = new List<RetortState>();
            foreach (var r in _retorts) if (BatchRules.Live(r).Kind == worst) hits.Add(r);

            _judge.Status = worst;
            if (worst == StatusKind.Stop) { _judge.Text = "전 호기 대기"; _judge.SubText = "카트를 스캔해 배치를 시작하세요"; return; }
            if (worst == StatusKind.Run)
            {
                _judge.Text = "전 호기 정상";
                _judge.SubText = "가동 " + CountRunning() + "대 · 대기 " + (RetortCount - CountRunning()) + "대";
                return;
            }
            if (hits.Count == 1)
            {
                var v = BatchRules.Live(hits[0]);
                _judge.Text = hits[0].No + "호기 " + v.Text;
                _judge.SubText = v.Reason + " · " + hits[0].BatchNo;
                return;
            }
            var names = new List<string>();
            foreach (var r in hits) names.Add(r.No + "호기");
            _judge.Text = BatchRules.Live(hits[0]).Text + " " + hits.Count + "건";
            _judge.SubText = string.Join(" · ", names.ToArray());
        }

        private int CountRunning()
        {
            int n = 0;
            foreach (var r in _retorts) if (r.Stage != Stage.Idle) n++;
            return n;
        }

        private static StatusKind Worse(StatusKind a, StatusKind b)
        {
            return Rank(b) > Rank(a) ? b : a;
        }

        private static int Rank(StatusKind k)
        {
            switch (k)
            {
                case StatusKind.Alarm: return 3;
                case StatusKind.Warn: return 2;
                case StatusKind.Run: return 1;
                default: return 0;
            }
        }

        // ---- 선택 호기 상세 ----

        private void ShowSelected()
        {
            var r = _retorts[SelectedIndex()];
            ShowDetail(r);
            UpdateQaButton(r);
        }

        private void ShowDetail(RetortState r)
        {
            bool idle = r.Stage == Stage.Idle;
            var c = BatchRules.Find(r.ConditionCode);
            var v = BatchRules.Live(r);
            bool done = r.Stage == Stage.Done;

            _strip.SetValue("배치 번호", r.BatchNo);
            _strip.SetValue("제품", idle ? "" : c.Product);
            _strip.SetValue("조건", idle ? "" : c.Code);
            _strip.SetValue("카트", string.Join(" · ", r.Carts));

            SetCard(_pv1, idle ? "" : BatchRules.F1(r.Pv1), idle ? "" : "기준 온도계 · 살균 " + BatchRules.F1(c.TempC),
                idle || done ? StatusKind.Stop : (r.Stage == Stage.Holding && r.Pv1 < c.TempC ? StatusKind.Alarm : StatusKind.Run));
            SetCard(_pv2, idle ? "" : BatchRules.F1(r.Pv2), idle ? "" : "냉점 프로브", idle || done ? StatusKind.Stop : StatusKind.Run);
            SetCard(_pressure, idle ? "" : BatchRules.P2(r.Pressure), "",
                idle || done ? StatusKind.Stop : (r.Stage == Stage.Cooling && r.Pressure < BatchRules.CoolPressureMin ? StatusKind.Alarm : StatusKind.Run));
            SetCard(_f0, idle ? "" : BatchRules.F1(r.F0), idle ? "" : "최소 " + BatchRules.F1(c.MinF0) + " · 목표 " + BatchRules.F1(c.TargetF0),
                idle ? StatusKind.Stop : (done ? v.Kind : StatusKind.Run));
            bool hold = r.Stage >= Stage.Holding;
            SetCard(_elapsed, hold ? BatchRules.Mmss(r.HoldElapsedSec) : "", hold ? "유지 설정 " + BatchRules.Mmss(c.HoldMin * 60) : "",
                hold ? StatusKind.Run : StatusKind.Stop);
            SetCard(_remain, hold ? RemainText(r) : "", "", hold ? StatusKind.Run : StatusKind.Stop);

            _tempChart.Reference = idle ? (double?)null : c.TempC;
            _tempChart.SetValues(r.Pv2Trend);
            _f0Chart.Reference = idle ? (double?)null : c.TargetF0;
            _f0Chart.LowerLimit = idle ? (double?)null : c.MinF0;
            _f0Chart.SetValues(r.F0Trend);
        }

        private static void SetCard(ApcValueCard card, string value, string footer, StatusKind status)
        {
            card.Value = value;
            card.Footer = footer;
            card.Status = status;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }

        // ---- QA 판정 · 조회 ----

        private void UpdateQaButton(RetortState r)
        {
            string reason = "";
            if (r.Stage == Stage.Idle) reason = r.No + "호기 대기 중 · 판정할 배치 없음";
            else if (r.Stage != Stage.Done) reason = r.No + "호기 " + BatchRules.StageText(r.Stage) + " 중 · 판정 불가";
            else if (r.Judged) reason = "판정 완료";
            _qa.Enabled = reason.Length == 0;
            _qaReason.Text = reason;
        }

        private void OpenQaDialog()
        {
            var r = _retorts[SelectedIndex()];
            if (!_qa.Enabled) return;
            using (var dlg = new QaJudgeDialog(_source.GetQaBatch(r.BatchNo), _source.IsQa))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SaveJudgement(r.BatchNo, dlg.Decision, dlg.Remark, dlg.Badge);
                ReloadStates(SelectedIndex());
            }
        }

        private void OpenHistory()
        {
            using (var form = new HistoryForm(_source)) form.ShowDialog(FindForm());
        }

        // ---- 배치 투입 ----

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string error = StageCart(e.Code);
            e.Accepted = error == null;
            if (error != null) WarnAfterScan(error);
            else RefreshStageGrid();
        }

        /// <summary>카트를 투입 목록에 올린다. 거부하면 이유 문장을, 올렸으면 null.</summary>
        private string StageCart(string code)
        {
            if (!code.StartsWith("CT-")) return "카트 바코드(CT-nnnn)가 아닙니다 · " + code;
            if (_staged.Count >= BatchRules.MaxCarts) return "한 배치는 카트 " + BatchRules.MaxCarts + "대까지입니다 · " + code;
            if (_staged.Contains(code)) return "이미 스캔한 카트입니다 · " + code;
            var cart = _source.FindCart(code);
            if (cart == null) return "등록되지 않은 카트입니다 · " + code;
            if (cart.Sterilized) return "이미 살균한 카트입니다 · " + code;
            int minutes = (int)(_source.Now - cart.FilledAt).TotalMinutes;
            if (minutes > BatchRules.FillLimitMin)
                return "충전 완료 후 " + minutes + "분 경과 (한계 " + BatchRules.FillLimitMin + "분) · " + code;
            if (_staged.Count > 0 && _source.FindCart(_staged[0]).ConditionCode != cart.ConditionCode)
                return "살균 조건이 다릅니다 · 현재 " + _source.FindCart(_staged[0]).ConditionCode + ", 이 카트 " + cart.ConditionCode;
            _staged.Add(code);
            return null;
        }

        private void RefreshStageGrid()
        {
            _stageGrid.Rows.Clear();
            for (int i = 0; i < BatchRules.MaxCarts; i++)
            {
                if (i >= _staged.Count) { _stageGrid.Rows.Add("", "", "", "", "", ""); continue; }
                var cart = _source.FindCart(_staged[i]);
                var cond = BatchRules.Find(cart.ConditionCode);
                _stageGrid.Rows.Add(cart.Code, cart.Lot, cond.Product, cond.Code,
                    cart.FilledAt.ToString("HH:mm:ss"), (int)(_source.Now - cart.FilledAt).TotalMinutes);
            }
            _stagePanel.Text = "투입 카트 " + _staged.Count + "/" + BatchRules.MaxCarts;
            UpdateStart();
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));   // 스캔 이벤트 처리 뒤에 띄운다
        }

        private void UpdateStart()
        {
            if (_retorts == null) return;
            var r = _retorts[_startRetort.SelectedIndex];
            string reason = "";
            if (r.Stage != Stage.Idle && !(r.Stage == Stage.Done && r.Judged))
                reason = r.No + "호기 " + BatchRules.StageText(r.Stage) + (r.Stage == Stage.Done ? " · QA 판정 전" : " 중") + " · 투입 불가";
            else if (_staged.Count == 0) reason = "카트를 스캔하세요";
            _start.Enabled = reason.Length == 0;
            _startReason.Text = reason;
        }

        private void StartBatch()
        {
            if (!_start.Enabled) return;
            int no = _startRetort.SelectedIndex + 1;
            string ask = no + "호기에서 카트 " + _staged.Count + "대로 배치를 시작할까요?";
            if (!ApcDialog.Confirm(FindForm(), ask, "시작", ApcButtonVariant.Primary)) return;
            string batchNo = _source.StartBatch(no, _staged);
            _staged.Clear();
            RefreshStageGrid();
            ReloadStates(no - 1);
            ApcDialog.Alert(FindForm(), "배치를 시작했습니다 · " + batchNo);
        }
    }
}
