using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 메인 화면: 판정판(살균기 4대 중 가장 급한 것) + 선택 살균기 카드 → 배치 투입(스캔 + 배치 시작) → 살균기 타일 4 → 선택 배치 줄 →
    /// 투입 카트 표 / 냉점 온도 추이 / 누적 F0 추이. 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const string Title = "레토르트 살균 배치 기록";
        private const int RowHeightJudge = 220;

        private readonly IMainViewSource _source;
        private readonly List<CartInfo> _carts = new List<CartInfo>();
        private RetortStatus[] _retorts;
        private int _selected;   // 0..3 = 상세로 보는 호기

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _f0 = Card("누적 F0", "분");
        private readonly ApcValueCard _cold = Card("냉점 온도", "℃");
        private readonly ApcValueCard _pressure = Card("압력", "kgf/cm²");
        private readonly ApcValueCard _deviation = Card("온도 편차 누적", "초");
        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[4];

        private readonly ApcComboBox _target = new ApcComboBox();
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _start = Button("배치 시작", ApcButtonVariant.Primary, 130);
        private readonly Label _startReason = Caption("");
        private readonly ApcGrid _cartGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcButton _history = Button("배치 기록 조회", ApcButtonVariant.Normal, 140);
        private readonly ApcButton _qa = Button("QA 출고 판정", ApcButtonVariant.Normal, 140);
        private readonly Label _qaReason = Caption("");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly Timer _tick = new Timer { Interval = 1000 };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base(Title)
        {
            _source = source;
            _retorts = source.GetRetorts();
            _selected = Array.IndexOf(_retorts, _retorts.OrderBy(r => Severity(Verdict(r).Status)).First());

            for (int i = 0; i < _tiles.Length; i++) _tiles[i] = new ApcStatusTile { Dock = DockStyle.Fill };
            _target.Width = S(120);
            _scan.Width = S(280);
            _strip.SetItems("배치", "제품", "카트", "단계");

            _cartGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _cartGrid.Columns.Add("cart", "카트");
            _cartGrid.Columns.Add("lot", "생산 Lot");
            _cartGrid.Columns.Add("product", "제품");
            _cartGrid.Columns.Add("qty", "수량");
            _cartGrid.Columns.Add("ago", "충전 후 경과");
            FixedWidth("cart", 90); FixedWidth("lot", 140); FixedWidth("qty", 90); FixedWidth("ago", 130);
            _cartGrid.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _cartGrid.Columns["product"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            var remove = Button("선택 제거", ApcButtonVariant.Normal, 110);
            var clear = Button("전체 비우기", ApcButtonVariant.Normal, 110);

            // 샘플: 4호기에 카트 4대를 스캔한 상태(마지막은 살균 조건이 달라 시작이 막힌 모습)
            foreach (string code in new[] { "CT-0312", "CT-0315", "CT-0321", "CT-0331" }) _carts.Add(source.LookupCart(code));

            // Top 도킹은 나중에 Add한 것이 위 → 아래 Fill 줄 먼저, 위로 올라가며 Add
            // 투입 카트 표(4행 고정 높이)와 살균기 타일 4개(2x2)를 한 줄에: 타일 두 줄 높이 = 표 높이
            int gridHeight = ApcGrid.HeightForRows(BatchRules.MaxCartsPerBatch);
            int tileHeight = (gridHeight - 2 * S(12)) / 2;
            var tilePanel = new Panel { Dock = DockStyle.Fill };
            tilePanel.Controls.Add(Columns(tileHeight, new Control[] { _tiles[2], _tiles[3] }));
            tilePanel.Controls.Add(Columns(tileHeight, new Control[] { _tiles[0], _tiles[1] }));
            _cartGrid.Dock = DockStyle.Fill;

            Body.Controls.Add(FillColumns(new Control[] { Titled("냉점 온도 (℃) · 회색 점선 = 살균 온도", _tempChart), Titled("누적 F0 (분) · 회색 점선 = 목표, 빨간 점선 = 최소", _f0Chart) }));
            _strip.Dock = DockStyle.None;
            Body.Controls.Add(Row(_strip, _history, _qa, _qaReason));
            Body.Controls.Add(Columns(TitledHeight(gridHeight, true), new Control[] { Titled("투입 카트", _cartGrid, remove, clear), Titled("살균기 현황", tilePanel) }, new[] { 50f, 50f }));
            Body.Controls.Add(Row(Caption("투입 호기"), _target, Caption("카트 스캔"), _scan, _start, _startReason));
            Body.Controls.Add(Columns(S(RowHeightJudge), new Control[] { _judge, _f0, _cold, _pressure, _deviation }, new[] { 32f, 17f, 17f, 17f, 17f }));

            ShowRetorts();
            ShowIdleTargets();
            ShowCarts();

            // 이벤트는 마지막에(Clear·Rows.Add·SelectedIndex 대입이 생성 중 이벤트를 일으킨다)
            for (int i = 0; i < _tiles.Length; i++)
            {
                int index = i;
                _tiles[i].Click += (s, e) => { _selected = index; ShowRetorts(); };
            }
            _scan.Scanned += (s, e) => e.Accepted = OnCartScanned(e.Code);
            _target.SelectedIndexChanged += (s, e) => ShowCarts();
            _start.Click += (s, e) => StartBatch();
            remove.Click += (s, e) => RemoveSelectedCart();
            clear.Click += (s, e) => { _carts.Clear(); ShowCarts(); };
            _history.Click += (s, e) => OpenHistory();
            _qa.Click += (s, e) => OpenQaJudge();
            _tick.Tick += (s, e) => { _retorts = _source.GetRetorts(); ShowRetorts(); };
            _tick.Start();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tick.Dispose();
            base.Dispose(disposing);
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }

        private void FixedWidth(string column, int px)
        {
            _cartGrid.Columns[column].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            _cartGrid.Columns[column].Width = S(px);
        }

        private RetortVerdict Verdict(RetortStatus r)
        {
            return BatchRules.Judge(r, _source.GetCondition(r.ConditionCode ?? "S121-30"));
        }

        private static int Severity(StatusKind k) { return k == StatusKind.Alarm ? 0 : k == StatusKind.Warn ? 1 : k == StatusKind.Run ? 2 : 3; }

        // ---- 살균기 현황(타일·판정판·카드·선택 배치 줄·추이) ----

        private void ShowRetorts()
        {
            for (int i = 0; i < _retorts.Length; i++)
            {
                RetortStatus r = _retorts[i];
                _tiles[i].Text = r.Number + "호기  " + BatchRules.StageText(r.EmergencyStop ? RetortStage.Done : r.Stage);
                _tiles[i].Status = Verdict(r).Status;
                _tiles[i].Selected = i == _selected;
            }
            ShowJudge();
            ShowSelected();
        }

        /// <summary>판정판은 살균기 전체에서 가장 급한 호기를 말하고, 호기 선택에 따라 바뀌지 않는다.</summary>
        private void ShowJudge()
        {
            var verdicts = _retorts.Select(r => Verdict(r)).ToArray();
            var worst = verdicts.Min(x => Severity(x.Status));
            var hits = _retorts.Where((r, i) => Severity(verdicts[i].Status) == worst && worst <= 1).ToList();
            if (hits.Count == 0)
            {
                int running = _retorts.Count(r => r.Stage != RetortStage.Standby);
                _judge.Status = running == 0 ? StatusKind.Stop : StatusKind.Run;
                _judge.Text = running == 0 ? "대기" : "정상 가동";
                _judge.SubText = running == 0 ? "살균 중인 호기 없음" : "살균 중 " + running + "대";
                return;
            }
            _judge.Status = worst == 0 ? StatusKind.Alarm : StatusKind.Warn;
            if (hits.Count > 1)
            {
                _judge.Text = (worst == 0 ? "알람 " : "주의 ") + hits.Count + "건";
                _judge.SubText = string.Join(" · ", hits.Take(2).Select(r => r.Number + "호기")) + (hits.Count > 2 ? " 외 " + (hits.Count - 2) + "건" : "");
                return;
            }
            RetortStatus h = hits[0];
            RetortVerdict v = Verdict(h);
            _judge.Text = h.Number + "호기 " + v.Title;
            _judge.SubText = h.Finished && v.Reason.IndexOf(" · ", StringComparison.Ordinal) < 0 ? v.Reason + " · QA 판정 필요" : v.Reason;
        }

        private void ShowSelected()
        {
            RetortStatus r = _retorts[_selected];
            bool idle = r.Stage == RetortStage.Standby && !r.EmergencyStop;
            SterCondition c = _source.GetCondition(r.ConditionCode ?? "S121-30");
            _f0.Title = r.Finished ? "최종 F0" : "누적 F0";
            _f0.Value = idle ? "" : BatchRules.F0(r.F0);
            _f0.Footer = idle ? "" : "목표 " + BatchRules.F0(c.TargetF0);
            BatchState f0State = BatchRules.FinalState(r.F0, c);
            _f0.Status = idle ? StatusKind.Stop : r.Finished ? BatchRules.StateKind(f0State) : StatusKind.Run;

            bool coldWarn = r.Stage == RetortStage.Hold && r.RefTemp.HasValue && BatchRules.IsBelowSetpoint(r.RefTemp.Value, c.Temperature);
            _cold.Value = r.ColdTemp.HasValue ? BatchRules.Temp(r.ColdTemp.Value) : "";
            _cold.Footer = r.RefTemp.HasValue ? "기준 온도계 " + BatchRules.Temp(r.RefTemp.Value) : "";
            _cold.Status = idle ? StatusKind.Stop : coldWarn ? StatusKind.Warn : StatusKind.Run;
            _cold.ValueStatus = coldWarn ? StatusKind.Run : (StatusKind?)null;
            _cold.FooterStatus = coldWarn ? StatusKind.Warn : (StatusKind?)null;

            bool lowPressure = r.Stage == RetortStage.Cool && r.Pressure.HasValue && BatchRules.IsLowCoolPressure(r.Pressure.Value);
            _pressure.Value = r.Pressure.HasValue ? BatchRules.Pressure(r.Pressure.Value) : "";
            _pressure.Status = idle ? StatusKind.Stop : lowPressure ? StatusKind.Alarm : StatusKind.Run;

            _deviation.Value = idle ? "" : r.DeviationSec.ToString();
            _deviation.Footer = idle ? "" : "보류 기준 " + BatchRules.DeviationHoldSec + " 이상";
            _deviation.Status = idle ? StatusKind.Stop : r.DeviationSec >= BatchRules.DeviationHoldSec ? StatusKind.Alarm : r.DeviationSec > 0 ? StatusKind.Warn : StatusKind.Run;

            _strip.SetValue("배치", idle ? r.Number + "호기" : r.Number + "호기 · " + r.BatchNo);
            _strip.SetValue("제품", r.ProductName ?? "");
            _strip.SetValue("카트", idle ? "" : r.CartCount + "대 · 파우치 " + BatchRules.Count(r.Quantity));
            _strip.SetValue("단계", idle ? "대기" : StageWithRemain(r, c));
            _strip.Width = _strip.PreferredWidth;

            _qa.Enabled = r.Finished;
            _qaReason.Text = idle || r.Finished ? "" : "살균 완료 후 판정 가능";

            ShowTrend(r, c);
        }

        private static string StageWithRemain(RetortStatus r, SterCondition c)
        {
            string stage = r.EmergencyStop ? "이상 정지" : BatchRules.StageText(r.Stage);
            return r.Stage == RetortStage.Hold ? stage + " · 남은 " + BatchRules.Mmss(c.HoldMinutes * 60 - r.HoldElapsedSec) : stage;
        }

        private void ShowTrend(RetortStatus r, SterCondition c)
        {
            if (r.BatchNo == null)
            {
                _tempChart.SetValues(new double[0]); _f0Chart.SetValues(new double[0]);
                _tempChart.Reference = null; _f0Chart.Reference = null; _f0Chart.LowerLimit = null;
                return;
            }
            BatchTrend t = _source.GetBatchTrend(r.BatchNo);
            _tempChart.Reference = t.Setpoint;
            _tempChart.XLabels = t.XLabels;
            _tempChart.SetValues(t.ColdTemp);
            _f0Chart.Reference = t.TargetF0;
            _f0Chart.LowerLimit = t.MinF0;
            _f0Chart.XLabels = t.XLabels;
            _f0Chart.SetValues(t.F0);
        }

        // ---- 배치 투입 ----

        private int TargetRetort()
        {
            var text = _target.SelectedItem as string;
            return text == null ? 0 : int.Parse(text.Substring(0, text.IndexOf('호')));
        }

        private void ShowIdleTargets()
        {
            int keep = TargetRetort();
            _target.Items.Clear();
            foreach (RetortStatus r in _retorts.Where(x => x.Stage == RetortStage.Standby && !x.EmergencyStop)) _target.Items.Add(r.Number + "호기");
            int at = keep == 0 ? -1 : _target.Items.IndexOf(keep + "호기");
            _target.SelectedIndex = _target.Items.Count == 0 ? -1 : Math.Max(at, 0);
        }

        private void ShowCarts()
        {
            _cartGrid.Rows.Clear();
            string first = _carts.Count == 0 ? null : _carts[0].ConditionCode;
            foreach (CartInfo c in _carts)
            {
                bool ok = c.ConditionCode == first;
                _cartGrid.Rows.Add(new ApcLampValue(ok ? StatusKind.Run : StatusKind.Alarm, ok ? "정상" : "조건 불일치"), c.Barcode, c.LotNo, c.ProductName,
                    BatchRules.Count(c.Quantity), BatchRules.Mmss((int)(_source.Now - c.FillEnd).TotalSeconds));
            }
            _scan.Enabled = _target.Items.Count > 0;

            string reason = "";
            CartInfo bad = _carts.FirstOrDefault(c => c.ConditionCode != first);
            if (_target.Items.Count == 0) reason = "빈 살균기 없음 · 투입 불가";
            else if (!_source.HasColdProbe(TargetRetort())) reason = "냉점 프로브 미장착 · " + TargetRetort() + "호기";
            else if (_carts.Count == 0) reason = "카트 스캔 필요";
            else if (bad != null) reason = "살균 조건 불일치 · " + bad.Barcode + " (" + bad.ConditionCode + " ≠ " + first + ")";
            _start.Enabled = reason.Length == 0;
            _startReason.Text = reason;
        }

        private void RemoveSelectedCart()
        {
            if (_cartGrid.CurrentRow == null) return;
            _carts.RemoveAt(_cartGrid.CurrentRow.Index);
            ShowCarts();
        }

        /// <summary>스캔한 카트를 받을지 정한다. 거부 이유는 경고창으로(스캔 이벤트가 끝난 뒤).</summary>
        private bool OnCartScanned(string code)
        {
            string reason = RejectReason(code.Trim());
            if (reason != null)
            {
                BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), reason)));
                return false;
            }
            _carts.Add(_source.LookupCart(code.Trim()));
            ShowCarts();
            return true;
        }

        private string RejectReason(string code)
        {
            if (_target.Items.Count == 0) return "투입 가능한 살균기가 없습니다.";
            if (!(code.Length == 7 && code.StartsWith("CT-", StringComparison.Ordinal) && code.Substring(3).All(char.IsDigit))) return "카트 바코드(CT-0000)가 아닙니다 · " + code;
            if (_carts.Any(c => c.Barcode == code)) return "이미 스캔한 카트입니다 · " + code;
            if (_carts.Count >= BatchRules.MaxCartsPerBatch) return "살균기 1대에 카트는 최대 " + BatchRules.MaxCartsPerBatch + "대입니다.";
            CartInfo cart = _source.LookupCart(code);
            if (cart == null) return "충전 공정에서 Lot이 연결되지 않은 카트입니다 · " + code;
            if (cart.UsedBatchNo != null) return "이미 살균한 카트입니다 · " + code + " (배치 " + cart.UsedBatchNo + ")";
            int elapsed = (int)(_source.Now - cart.FillEnd).TotalSeconds;
            if (elapsed > BatchRules.FillToStartLimitMinutes * 60)
                return "충전 완료 후 " + BatchRules.FillToStartLimitMinutes + "분을 넘었습니다 · " + code + " (경과 " + BatchRules.Mmss(elapsed) + ")";
            return null;
        }

        private void StartBatch()
        {
            int retort = TargetRetort();
            if (retort == 0 || _carts.Count == 0) return;
            _source.StartBatch(retort, _carts.ToArray());
            _carts.Clear();
            _retorts = _source.GetRetorts();
            _selected = retort - 1;
            ShowIdleTargets();
            ShowCarts();
            ShowRetorts();
        }

        // ---- 다른 화면 ----

        private void OpenHistory()
        {
            using (var form = new BatchHistoryForm(_source)) form.ShowDialog(FindForm());
        }

        private void OpenQaJudge()
        {
            RetortStatus r = _retorts[_selected];
            BatchRecord record = r.BatchNo == null ? null : _source.GetBatch(r.BatchNo);
            if (record == null) return;
            using (var dlg = new QaJudgeDialog(record, _source.IsQaBadge))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SubmitJudgement(record.BatchNo, dlg.Verdict, dlg.Remark, dlg.QaId);
            }
            _retorts = _source.GetRetorts();
            ShowIdleTargets();
            ShowCarts();
            ShowRetorts();
        }
    }
}
