using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 메인 화면(JudgeView·EquipmentView 템플릿 기반): 판정판(4대 중 가장 나쁜 호기) → 배치 투입 줄(스캔 + 배치 시작) →
    /// 살균기 현황 표 + 카트 목록 → 선택 호기 배치 줄 → 현재값 카드 6 → 추이 2 + 이벤트 이력.
    /// 호기는 표 행을 눌러 고른다(투입 호기 콤보와 같은 선택). 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int RetortCount = 4;
        private static readonly Regex CartCode = new Regex(@"^CT-\d{4}$");

        private readonly IMainViewSource _source;
        private readonly Dictionary<int, List<CartInfo>> _pending = new Dictionary<int, List<CartInfo>>();   // 호기별 스캔한 투입 카트
        private IList<RetortSnapshot> _retorts;
        private int _selected;
        private bool _loading;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcComboBox _target = new ApcComboBox();
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _start = Button("배치 시작", ApcButtonVariant.Primary, 130);
        private readonly Label _startReason = Caption("");
        private readonly ApcGrid _retortGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcGrid _cartGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcGrid _eventGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcButton _qaButton = Button("출고 판정", ApcButtonVariant.Normal, 130);
        private readonly Label _qaReason = Caption("");
        private readonly ApcButton _lookupButton = Button("배치 기록 조회", ApcButtonVariant.Normal, 160);
        private readonly ApcButton _clearButton = Button("카트 비우기", ApcButtonVariant.Normal, 130);
        private readonly Label _clearReason = Caption("");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcValueCard _pv1 = Card("PV 1 (기준 온도계)", "℃");
        private readonly ApcValueCard _pv2 = Card("PV 2 (냉점)", "℃");
        private readonly ApcValueCard _pressure = Card("압력", "kgf/cm²");
        private readonly ApcValueCard _f0 = Card("F0 누적", "분");
        private readonly ApcValueCard _hold = Card("유지 경과", "");
        private readonly ApcValueCard _deviation = Card("PV 1 이탈 누적", "초");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart();
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart();
        private readonly Panel _tempCell, _f0Cell, _cartCell;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("레토르트 살균 배치 기록")
        {
            _source = source;
            for (int no = 1; no <= RetortCount; no++) _pending[no] = new List<CartInfo>();

            SetupGrids();
            _strip.SetItems("호기", "배치 번호", "제품", "살균 조건");
            for (int no = 1; no <= RetortCount; no++) _target.Items.Add(no + "호기");
            _target.Width = S(130);
            _scan.Width = S(300);
            _tempCell = Titled("PV 2 온도 추이", _tempChart);
            _f0Cell = Titled("F0 누적 추이", _f0Chart);
            _cartCell = Titled("카트 목록", _cartGrid, _clearReason, _clearButton);

            // Top 도킹은 나중에 Add한 것이 위 → 추이·이력(Fill) 먼저, 그다음 아래 줄부터
            Body.Controls.Add(FillColumns(new Control[] { _tempCell, _f0Cell, Titled("최근 이벤트", _eventGrid) }, new[] { 30f, 30f, 40f }));
            Body.Controls.Add(Columns(S(120), new Control[] { _pv1, _pv2, _pressure, _f0, _hold, _deviation }));
            Body.Controls.Add(Row(_strip));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(RetortCount), true),
                new Control[] { Titled("살균기 현황", _retortGrid, _qaReason, _qaButton, _lookupButton), _cartCell }, new[] { 60f, 40f }));
            Body.Controls.Add(Row(Caption("투입 호기"), _target, Caption("카트 바코드"), _scan, _start, _startReason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));

            _retorts = _source.GetRetorts();
            _selected = WorstIndex();
            Reload();

            // 이벤트는 화면을 다 만든 뒤에 연결(Rows.Add·Clear가 SelectionChanged를 일으킨다)
            _retortGrid.SelectionChanged += (s, e) => { if (!_loading && _retortGrid.CurrentRow != null && _retortGrid.CurrentRow.Index != _selected) SelectRetort(_retortGrid.CurrentRow.Index); };
            _target.SelectedIndexChanged += (s, e) => { if (!_loading && _target.SelectedIndex >= 0 && _target.SelectedIndex != _selected) SelectRetort(_target.SelectedIndex); };
            _scan.Scanned += (s, e) => e.Accepted = OnCartScanned(e.Code);
            _start.Click += (s, e) => StartBatch();
            _clearButton.Click += (s, e) => { Pending().Clear(); ShowSelected(); };
            _qaButton.Click += (s, e) => OpenJudgement();
            _lookupButton.Click += (s, e) => { using (var f = new BatchHistoryForm(_source)) f.ShowDialog(FindForm()); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ── 표 구성 ────────────────────────────────────────────────

        private void SetupGrids()
        {
            _retortGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _retortGrid.Columns.Add("no", "호기");
            _retortGrid.Columns.Add("step", "단계");
            _retortGrid.Columns.Add("batch", "배치 번호");
            _retortGrid.Columns.Add("pv1", "PV 1(℃)");
            _retortGrid.Columns.Add("pv2", "PV 2(℃)");
            _retortGrid.Columns.Add("f0", "F0(분)");
            _retortGrid.Columns.Add("text", "내용");
            _retortGrid.Columns.Add("qa", "QA 판정");
            _retortGrid.Columns["batch"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            _retortGrid.Columns["qa"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            _retortGrid.Columns["no"].Width = S(70);       // 짧은 값 열은 고정 폭, 남는 폭은 내용 열이 쓴다
            _retortGrid.Columns["step"].Width = S(70);
            _retortGrid.Columns["pv1"].Width = _retortGrid.Columns["pv2"].Width = S(100);
            _retortGrid.Columns["f0"].Width = S(90);
            _retortGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _retortGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;   // 긴 글만 왼쪽

            _cartGrid.Columns.Add("cart", "카트");
            _cartGrid.Columns.Add("lot", "생산 Lot");
            _cartGrid.Columns.Add("product", "제품");
            _cartGrid.Columns.Add("filled", "충전 완료");
            _cartGrid.Columns.Add("cond", "살균 조건");
            foreach (DataGridViewColumn c in _cartGrid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _eventGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _eventGrid.Columns.Add("time", "시각");
            _eventGrid.Columns.Add("unit", "호기");
            _eventGrid.Columns.Add("text", "내용");
            _eventGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _eventGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        // ── 읽기·표시 ──────────────────────────────────────────────

        private List<CartInfo> Pending() { return _pending[_retorts[_selected].No]; }

        private int WorstIndex()
        {
            int best = 0, bestRank = -1;
            for (int i = 0; i < _retorts.Count; i++)
            {
                int rank = RetortRules.Rank(RetortRules.Judge(_retorts[i]).Kind);
                if (rank > bestRank) { best = i; bestRank = rank; }
            }
            return best;
        }

        private void Reload()
        {
            _loading = true;
            _retorts = _source.GetRetorts();
            _retortGrid.Rows.Clear();
            foreach (var r in _retorts)
            {
                var v = RetortRules.Judge(r);
                _retortGrid.Rows.Add(v.Kind, r.No + "호기", r.Step, r.BatchNo, Num(r.Pv1, "0.0"), Num(r.Pv2, "0.0"), Num(r.F0, "0.0"), v.Text,
                    r.Step == RetortStep.Done ? (r.Judgement ?? "판정 대기") : "");
            }
            _eventGrid.Rows.Clear();
            foreach (var e in _source.GetRecentEvents())
                _eventGrid.Rows.Add(e.Kind, e.At.ToString("HH:mm:ss"), e.RetortNo + "호기", e.Text);
            ShowLine();
            _loading = false;
            SelectRetort(_selected);
        }

        /// <summary>판정판 = 라인 전체의 가장 나쁜 호기(선택과 무관). 같은 등급이 여럿이면 건수 + 앞의 둘.</summary>
        private void ShowLine()
        {
            var worst = StatusKind.Stop;
            foreach (var r in _retorts) if (RetortRules.Rank(RetortRules.Judge(r).Kind) > RetortRules.Rank(worst)) worst = RetortRules.Judge(r).Kind;
            var hits = new List<RetortSnapshot>();
            foreach (var r in _retorts) if (RetortRules.Judge(r).Kind == worst) hits.Add(r);
            _judge.Status = worst;

            if (worst == StatusKind.Alarm || worst == StatusKind.Warn)
            {
                string word = worst == StatusKind.Alarm ? "알람" : "주의";
                if (hits.Count == 1)
                {
                    var v = RetortRules.Judge(hits[0]);
                    _judge.Text = hits[0].No + "호기 " + (v.Label == "보류" ? "보류" : word);
                    _judge.SubText = Detail(hits[0], v);
                    return;
                }
                _judge.Text = word + " " + hits.Count + "건";
                var parts = new List<string>();
                for (int i = 0; i < hits.Count && i < 2; i++) parts.Add(hits[i].No + "호기 " + RetortRules.Judge(hits[i]).Reason);
                _judge.SubText = string.Join(" · ", parts.ToArray());
                return;
            }
            int running = 0, idle = 0;
            foreach (var r in _retorts) { if (r.Step == RetortStep.Idle) idle++; else running++; }
            _judge.Text = running == 0 ? "전체 대기" : "정상 가동";
            _judge.SubText = running == 0 ? "카트를 스캔해 배치를 시작하세요" : running + "대 가동 · " + idle + "대 대기";
        }

        /// <summary>판정판 한 줄: 사유 + 값(한 곳에서만 말한다).</summary>
        private static string Detail(RetortSnapshot r, RetortVerdict v)
        {
            if (v.Reason == "냉각 압력 하한 미만")
                return v.Reason + " " + Num(r.Pressure, "0.00") + " kgf/cm² (하한 " + RetortRules.CoolPressureMin.ToString("0.00") + ")";
            if (v.Reason == "온도 편차")
                return "온도 편차 하한 미만 " + Num(r.Pv1, "0.0") + " ℃ (살균 " + r.Condition.TempC.ToString("0.0") + ")";
            if (v.Reason == "F0 목표 미달")
                return "F0 " + Num(r.F0, "0.00") + " 분 (목표 " + r.Condition.TargetF0.ToString("0.0") + ")";
            if (v.Reason == "F0 최소 미달")
                return "F0 " + Num(r.F0, "0.00") + " 분 (최소 " + r.Condition.MinF0.ToString("0.0") + ")";
            return v.Reason;
        }

        private void SelectRetort(int index)
        {
            _selected = index;
            _loading = true;
            _retortGrid.ClearSelection();
            _retortGrid.CurrentCell = _retortGrid.Rows[index].Cells[1];
            _retortGrid.Rows[index].Selected = true;
            _target.SelectedIndex = index;
            _loading = false;
            ShowSelected();
        }

        /// <summary>선택 호기: 배치 줄, 카드, 추이, 카트 목록, 버튼과 막힌 이유.</summary>
        private void ShowSelected()
        {
            var r = _retorts[_selected];
            var pending = Pending();
            bool idle = r.Step == RetortStep.Idle;
            var cond = r.Condition;
            var shown = cond ?? (pending.Count > 0 ? pending[0].Condition : null);

            _strip.SetValue("호기", r.No + "호기");
            _strip.SetValue("배치 번호", r.BatchNo);
            _strip.SetValue("제품", shown == null ? "" : shown.Product);
            _strip.SetValue("살균 조건", shown == null ? "" : shown.Summary);
            _strip.Width = Math.Max(_strip.PreferredWidth, S(1000));

            ShowCards(r, cond);
            ShowTrends(r, cond);

            _cartGrid.Rows.Clear();
            var carts = idle ? (IList<CartInfo>)pending : r.Carts;
            foreach (var c in carts) _cartGrid.Rows.Add(c.CartNo, c.Lot, c.Product, c.FilledAt.ToString("HH:mm:ss"), c.Condition.Code);
            _cartCell.Text = idle ? "투입 카트 · " + r.No + "호기 (" + pending.Count + "/" + RetortRules.MaxCarts + ")"
                                  : "카트 목록 · " + r.No + "호기 (" + carts.Count + "대)";
            _clearButton.Enabled = idle && pending.Count > 0;
            _clearReason.Text = !idle ? "배치 진행 중" : pending.Count == 0 ? "스캔한 카트 없음" : "";

            _qaButton.Enabled = r.Step == RetortStep.Done && r.Judgement == null;
            _qaReason.Text = r.Step == RetortStep.Done ? (r.Judgement == null ? "" : "QA 판정 완료 · " + r.Judgement)
                           : idle ? "진행 중인 배치 없음" : r.Step + " 중 · 완료 후 판정 가능";

            _startReason.Text = StartBlockedReason(r, pending);
            _start.Enabled = _startReason.Text.Length == 0;
        }

        private void ShowCards(RetortSnapshot r, SterilCondition cond)
        {
            _pv1.Value = Num(r.Pv1, "0.0");
            _pv1.Status = RetortRules.Pv1Status(r);
            _pv1.Footer = cond == null ? "" : "살균 " + cond.TempC.ToString("0.0");
            _pv2.Value = Num(r.Pv2, "0.0");
            _pv2.Status = r.Pv2 == null ? StatusKind.Stop : StatusKind.Run;
            _pressure.Value = Num(r.Pressure, "0.00");
            _pressure.Status = RetortRules.PressureStatus(r);
            _f0.Value = Num(r.F0, "0.0");
            _f0.Status = RetortRules.F0Status(r);
            _f0.Footer = cond == null ? "" : "최소 " + cond.MinF0.ToString("0.0") + " · 목표 " + cond.TargetF0.ToString("0.0");

            int setSec = cond == null ? 0 : cond.HoldMinutes * 60;
            bool holdShown = cond != null && r.Step != RetortStep.Ramp;
            _hold.Value = holdShown ? Mmss(r.HoldElapsedSec) : "";
            _hold.Footer = cond == null ? "" : r.Step == RetortStep.Ramp ? "설정 " + Mmss(setSec) : "남은 " + Mmss(setSec - r.HoldElapsedSec) + " · 설정 " + Mmss(setSec);
            _hold.Status = r.Step == RetortStep.Idle ? StatusKind.Stop : StatusKind.Run;
            _deviation.Value = r.Step == RetortStep.Idle ? "" : r.DeviationSec.ToString();
            _deviation.Status = RetortRules.DeviationStatus(r);
            _deviation.Footer = r.Step == RetortStep.Idle ? "" : "자동 보류 " + RetortRules.DeviationHoldSec + "초 이상";
        }

        private void ShowTrends(RetortSnapshot r, SterilCondition cond)
        {
            _tempChart.SetValues(r.Pv2Trend);
            _tempChart.Reference = cond == null ? (double?)null : cond.TempC;
            _f0Chart.SetValues(r.F0Trend);
            _f0Chart.Reference = cond == null ? (double?)null : cond.TargetF0;
            _f0Chart.LowerLimit = cond == null ? (double?)null : cond.MinF0;
            string[] labels = new string[0];
            if (r.StartedAt != null)
            {
                var from = r.StartedAt.Value;
                var to = from.AddSeconds(r.ElapsedSec);
                labels = new[] { from.ToString("HH:mm"), from.AddSeconds(r.ElapsedSec / 2).ToString("HH:mm"), to.ToString("HH:mm") };
            }
            _tempChart.XLabels = labels;
            _f0Chart.XLabels = labels;
            _tempCell.Text = cond == null ? "PV 2 온도 추이" : "PV 2 온도 추이 (회색 점선 = 살균 온도)";
            _f0Cell.Text = cond == null ? "F0 누적 추이" : "F0 누적 추이 (회색 점선 = 목표, 빨간 점선 = 최소)";
        }

        // ── 투입·시작·판정 ─────────────────────────────────────────

        /// <summary>배치 시작이 막힌 이유(막히지 않았으면 ""). 클릭 시점에도 다시 확인한다.</summary>
        private static string StartBlockedReason(RetortSnapshot r, List<CartInfo> pending)
        {
            if (r.Step == RetortStep.Done) return r.No + "호기 완료 · 반출 전 투입 불가";
            if (r.Step != RetortStep.Idle) return r.No + "호기 " + r.Step + " 중 · 투입 불가";
            if (pending.Count == 0) return "카트를 스캔하세요";
            return "";
        }

        private bool OnCartScanned(string code)
        {
            var r = _retorts[_selected];
            var pending = Pending();
            string problem = CheckCart(code, r, pending);
            if (problem != null)
            {
                BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), problem)));   // 스캔 이벤트 처리가 끝난 뒤에 띄운다
                return false;
            }
            pending.Add(_source.FindCart(code));
            ShowSelected();
            return true;
        }

        private string CheckCart(string code, RetortSnapshot r, List<CartInfo> pending)
        {
            if (r.Step != RetortStep.Idle) return r.No + "호기는 " + (r.Step == RetortStep.Done ? "완료 · 반출 전이라" : r.Step + " 중이라") + " 투입할 수 없습니다. 대기 중인 호기를 고르세요.";
            if (!CartCode.IsMatch(code)) return "카트 바코드가 아닙니다 · " + code;
            var cart = _source.FindCart(code);
            if (cart == null) return "등록되지 않은 카트입니다 · " + code;
            foreach (var p in pending) if (p.CartNo == code) return "이미 스캔한 카트입니다 · " + code;
            if (pending.Count >= RetortRules.MaxCarts) return "한 배치는 카트 " + RetortRules.MaxCarts + "대까지입니다.";
            if (cart.SterilizedBatchNo != null) return "이미 살균한 카트입니다 · " + code + " (" + cart.SterilizedBatchNo + ")";
            double age = (_source.Now - cart.FilledAt).TotalMinutes;
            if (age > RetortRules.MaxFillToStartMinutes) return "충전 완료 후 " + RetortRules.MaxFillToStartMinutes + "분 초과 카트입니다 · " + code + " (" + (int)age + "분 경과)";
            if (pending.Count > 0 && pending[0].Condition != cart.Condition)
                return "살균 조건이 다릅니다 · " + cart.Condition.Code + " ≠ " + pending[0].Condition.Code;
            return null;
        }

        private void StartBatch()
        {
            var r = _retorts[_selected];
            var pending = Pending();
            string blocked = StartBlockedReason(r, pending);
            if (blocked.Length > 0) { ApcDialog.Warn(FindForm(), blocked); return; }
            string msg = r.No + "호기에서 " + pending[0].Product + " 카트 " + pending.Count + "대 배치를 시작할까요?";
            if (!ApcDialog.Confirm(FindForm(), msg, "시작", ApcButtonVariant.Primary)) return;
            _source.StartBatch(r.No, pending.ToArray());
            pending.Clear();
            Reload();
        }

        private void OpenJudgement()
        {
            var r = _retorts[_selected];
            if (r.Step != RetortStep.Done || r.Judgement != null) return;
            var batch = _source.GetCompletedBatch(r.No);
            if (batch == null) return;
            using (var dlg = new QaJudgeDialog(batch, _source.GetBatchEvents(batch.BatchNo), _source.IsQaBadge))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SaveJudgement(batch.BatchNo, dlg.Verdict, dlg.Note, dlg.QaId);
            }
            Reload();
        }

        // ── 표시 형식 ──────────────────────────────────────────────

        private static string Num(double? v, string format)
        {
            return v == null ? "" : v.Value.ToString(format);
        }

        private static string Mmss(int sec)
        {
            return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00");
        }
    }
}
