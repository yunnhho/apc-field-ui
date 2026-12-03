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
    /// 메인 화면: 판정판(4대 중 가장 나쁜 살균기) → 카트 스캔 + [배치 시작] → 살균기 타일 4 → 선택 살균기 배치 정보·값 카드 →
    /// 온도 추이 · 카트 · 최근 이벤트. 타일을 누르면 그 살균기가 선택되어 아래와 스캔 대상이 바뀐다(판정판은 안 바뀐다).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int EventRows = 5;   // 입력 줄 옆 고정 5행 — 최신 5건
        private static readonly Regex CartFormat = new Regex(@"^CT-\d{4}$");

        private readonly IMainViewSource _source;
        private readonly RetortState[] _retorts;
        private readonly List<CartInfo> _pending = new List<CartInfo>();
        private int _selected;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[4];
        private readonly Label _target = Caption("");
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _start = Button("배치 시작", ApcButtonVariant.Primary, 130);
        private readonly ApcButton _remove = Button("선택 카트 빼기", ApcButtonVariant.Normal, 150);
        private readonly Label _inputReason = Caption("");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcValueCard _pv2 = Card("냉점 온도 (PV2)", "℃"), _pv1 = Card("기준 온도 (PV1)", "℃"), _pressure = Card("압력", "kgf/cm²"),
            _f0 = Card("F0 누적", "분"), _hold = Card("유지 경과", ""), _deviation = Card("온도 편차 누적", "초");
        private readonly ApcTrendChart _chart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcGrid _cartGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };   // 선택 호기의 현재 배치 카트(읽기 전용)
        private readonly ApcGrid _pendingGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };   // 새 배치에 넣을 카트(스캔 줄 옆)
        private readonly ApcGrid _eventGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly Label _qaReason = Caption("");
        private readonly ApcButton _qa = Button("QA 판정", ApcButtonVariant.Normal, 120);

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("레토르트 살균 배치 기록")
        {
            _source = source;
            _retorts = source.GetRetorts();
            _selected = 2;   // 샘플: 3호기(알람) 선택

            _scan.Width = S(300);
            _strip.SetItems("살균기", "배치", "제품", "살균 조건");
            _chart.XLabels = new[] { "시작", "현재" };
            _remove.Enabled = false;
            _qa.Enabled = false;
            var history = Button("배치 기록 조회", ApcButtonVariant.Normal, 150);

            var tiles = new Control[_tiles.Length];
            for (int i = 0; i < _tiles.Length; i++)
            {
                int index = i;
                _tiles[i] = new ApcStatusTile { Dock = DockStyle.Fill };
                _tiles[i].Click += (s, e) => ChooseRetort(index);
                _tiles[i].DoubleClick += (s, e) => OpenQa(index);
                tiles[i] = _tiles[i];
            }

            ConfigureCartGrid();
            ConfigureEventGrid();
            FillEvents();

            var cards = new Control[] { _pv2, _pv1, _pressure, _f0, _hold, _deviation };
            var detail = new Control[] { Titled("냉점 온도 추이 (점선 = 살균 온도)", _chart), Titled("현재 배치 카트 (선택 호기)", _cartGrid) };
            var input = new Control[] { Titled("투입할 카트 (새 배치 · 대기 호기)", _pendingGrid), Titled("최근 이벤트 (최신 5건)", _eventGrid, _qaReason, _qa, history) };

            // Fill 먼저, 그다음 Top 줄을 아래쪽 것부터. 카트는 최대 4대라 고정 높이 줄에 둔다.
            Body.Controls.Add(FillColumns(detail, new[] { 55f, 45f }));
            Body.Controls.Add(Columns(S(120), cards));
            Body.Controls.Add(Row(_strip));
            Body.Controls.Add(Columns(S(90), tiles));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(Limits.CartsMax + 1), true), input, new[] { 45f, 55f }));
            Body.Controls.Add(Row(_target, _scan, _start, _remove, _inputReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            ChooseRetort(_selected);   // 이벤트 구독은 마지막에
            _scan.Scanned += (s, e) => e.Accepted = OnScan(e.Code);
            _start.Click += (s, e) => StartBatch();
            _remove.Click += (s, e) => RemoveSelectedCart();
            _pendingGrid.SelectionChanged += (s, e) => UpdateInput();
            _qa.Click += (s, e) => OpenQa(_selected);
            history.Click += (s, e) => { using (var f = new BatchHistoryForm(_source)) f.ShowDialog(FindForm()); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ---- 표시 ------------------------------------------------------------------------------------------------------

        private RetortState Current { get { return _retorts[_selected]; } }

        private void ChooseRetort(int index)
        {
            _selected = index;
            _pending.Clear();
            for (int i = 0; i < _tiles.Length; i++)
            {
                var r = _retorts[i];
                _tiles[i].Text = r.Name + "  " + RetortJudge.StageWord(r.Stage);
                _tiles[i].Status = RetortJudge.Evaluate(r).Kind;
                _tiles[i].Selected = i == index;
            }
            ShowJudge();
            ShowDetail();
            ShowCarts();
            UpdateInput();
        }

        private void ShowJudge()
        {
            var worst = StatusKind.Stop; int count = 0; string names = ""; string firstReason = "";
            foreach (var r in _retorts)
            {
                var v = RetortJudge.Evaluate(r);
                if (v.Kind != StatusKind.Alarm && v.Kind != StatusKind.Warn) continue;
                if (worst == StatusKind.Stop || (v.Kind == StatusKind.Alarm && worst == StatusKind.Warn)) { worst = v.Kind; count = 0; names = ""; firstReason = v.Reason; }
                if (v.Kind != worst) continue;
                count++; names += (names.Length > 0 ? ", " : "") + r.Name;
            }
            if (count == 0)
            {
                int running = 0;
                foreach (var r in _retorts) if (r.Stage != Stage.Idle) running++;
                _judge.Status = StatusKind.Run; _judge.Text = "정상";
                _judge.SubText = "살균 중 " + running + "대 · 대기 " + (_retorts.Length - running) + "대";
                return;
            }
            string word = worst == StatusKind.Alarm ? "알람" : "주의";
            _judge.Status = worst;
            _judge.Text = count == 1 ? names + " " + word : word + " " + count + "건";
            _judge.SubText = count == 1 ? firstReason : names;
        }

        private void ShowDetail()
        {
            var r = Current;
            var c = r.Condition;
            bool idle = r.Stage == Stage.Idle;
            _strip.SetValue("살균기", r.Name);
            _strip.SetValue("배치", r.BatchNo ?? "");
            _strip.SetValue("제품", r.ProductName ?? "");
            _strip.SetValue("살균 조건", c == null ? "" : c.Code + " (" + Limits.Temp(c.Temperature) + " ℃ / " + c.HoldMinutes + "분)");
            _strip.Width = _strip.PreferredWidth;

            var stop = StatusKind.Stop; var run = StatusKind.Run;
            _pv2.Value = idle ? "" : Limits.Temp(r.TempPv2); _pv2.Footer = c == null ? "" : "살균 " + Limits.Temp(c.Temperature); _pv2.Status = idle ? stop : run;
            bool below = r.Stage == Stage.Hold && c != null && r.TempPv1 < c.Temperature;   // 같으면 정상
            _pv1.Value = idle ? "" : Limits.Temp(r.TempPv1); _pv1.Footer = c == null ? "" : "살균 " + Limits.Temp(c.Temperature); _pv1.Status = idle ? stop : below ? StatusKind.Warn : run;
            bool lowPressure = r.Stage == Stage.Cooling && r.Pressure < Limits.CoolingPressureMin;
            _pressure.Value = idle ? "" : Limits.Pressure(r.Pressure); _pressure.Status = idle ? stop : lowPressure ? StatusKind.Alarm : run;
            _f0.Value = idle ? "" : Limits.F0(r.F0); _f0.Status = idle ? stop : run;
            _f0.Footer = c == null ? "" : "목표 " + Limits.F0(c.TargetF0) + " · 최소 " + Limits.F0(c.MinF0);
            _hold.Value = idle ? "" : Limits.Mmss(r.HoldElapsedSec); _hold.Status = idle ? stop : run;
            _hold.Footer = c == null ? "" : "유지 " + Limits.Mmss(c.HoldMinutes * 60);
            _deviation.Value = idle ? "" : r.DeviationSec.ToString();
            _deviation.Status = idle ? stop : r.DeviationSec >= Limits.AutoHoldDeviationSec ? StatusKind.Alarm : r.DeviationSec > 0 ? StatusKind.Warn : run;
            _deviation.Footer = idle ? "" : "자동 보류 " + Limits.AutoHoldDeviationSec;

            _chart.Reference = c == null ? (double?)null : c.Temperature;
            _chart.SetValues(r.TempTrend);
        }

        private void ShowCarts()
        {
            _cartGrid.Rows.Clear();
            _pendingGrid.Rows.Clear();
            var r = Current;
            if (r.Stage != Stage.Idle)
            {
                foreach (var c in _source.GetBatchCarts(r.BatchNo)) AddCartRow(_cartGrid, c, false);
                return;
            }
            foreach (var c in _pending) AddCartRow(_pendingGrid, c, !SameCondition(c));
            if (_pendingGrid.Rows.Count > 0) _pendingGrid.CurrentCell = _pendingGrid.Rows[_pendingGrid.Rows.Count - 1].Cells[0];
        }

        private void AddCartRow(ApcGrid grid, CartInfo c, bool mismatch)
        {
            int minutes = (int)(_source.Now - c.FillEnd).TotalMinutes;
            int i = grid.Rows.Add(c.Cart, c.Lot, c.ProductName, c.Quantity.ToString("#,0"), minutes);
            if (!mismatch) return;
            var style = grid.Rows[i].Cells["product"].Style;
            style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }

        private void FillEvents()
        {
            _eventGrid.Rows.Clear();
            foreach (var e in _source.GetRecentEvents(EventRows))
            {
                string item = e.ExtremeValue.Length == 0 ? e.Item : e.Item + " · " + e.ExtremeValue;
                _eventGrid.Rows.Add(e.Kind, e.Start.ToString("HH:mm:ss"), e.End.HasValue ? e.End.Value.ToString("HH:mm:ss") : "진행 중", e.RetortNo + "호기", item);
            }
        }

        private void ConfigureCartGrid()
        {
            foreach (var g in new[] { _cartGrid, _pendingGrid })
            {
                g.Columns.Add("cart", "카트"); g.Columns.Add("lot", "생산 Lot"); g.Columns.Add("product", "제품"); g.Columns.Add("qty", "수량"); g.Columns.Add("age", "충전 후(분)");
                g.Columns["cart"].Width = S(90); g.Columns["lot"].Width = S(120); g.Columns["qty"].Width = S(80); g.Columns["age"].Width = S(110);
                g.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                g.Columns["product"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            }
        }

        private void ConfigureEventGrid()
        {
            _eventGrid.Columns.Add(new ApcLampColumn());
            _eventGrid.Columns.Add("start", "시작"); _eventGrid.Columns.Add("end", "종료"); _eventGrid.Columns.Add("unit", "호기"); _eventGrid.Columns.Add("text", "내용");
            _eventGrid.Columns["start"].Width = S(90); _eventGrid.Columns["end"].Width = S(90); _eventGrid.Columns["unit"].Width = S(70);
            _eventGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _eventGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        // ---- 투입(스캔 → 배치 시작) ---------------------------------------------------------------------------------------

        private bool SameCondition(CartInfo c) { return _pending.Count == 0 || c.SterCode == _pending[0].SterCode; }

        private bool OnScan(string code)
        {
            string problem = CheckScan(code);
            if (problem != null)
            {
                BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), problem)));   // 스캔 이벤트 처리가 끝난 뒤 경고
                return false;
            }
            var cart = _source.FindCart(code);
            _pending.Add(cart);
            ShowCarts();
            UpdateInput();
            return true;
        }

        /// <summary>스캔 거부 사유(받을 수 있으면 null). 경계: 충전 후 90분 "이내" = 90분까지 허용.</summary>
        private string CheckScan(string code)
        {
            if (Current.Stage != Stage.Idle) return Current.Name + "는 살균 중이라 카트를 넣을 수 없습니다.";
            if (!CartFormat.IsMatch(code)) return "카트 바코드가 아닙니다 · " + code;
            foreach (var p in _pending) if (p.Cart == code) return "이미 스캔한 카트입니다 · " + code;
            if (_pending.Count >= Limits.CartsMax) return "한 배치는 카트 " + Limits.CartsMax + "대까지입니다.";
            var cart = _source.FindCart(code);
            if (cart == null) return "등록되지 않은 카트입니다 · " + code;
            if (cart.UsedBatchNo != null) return "이미 살균된 카트입니다 · " + code + " (" + cart.UsedBatchNo + ")";
            int minutes = (int)(_source.Now - cart.FillEnd).TotalMinutes;
            if (minutes > Limits.FillToStartMinutes) return "충전 완료 후 " + Limits.FillToStartMinutes + "분을 넘었습니다 · " + code + " (" + minutes + "분)";
            return null;
        }

        private void UpdateInput()
        {
            var r = Current;
            _target.Text = r.Name + " 카트 스캔";
            bool idle = r.Stage == Stage.Idle;
            _scan.Enabled = idle;
            if (idle && _pending.Count < Limits.CartsMax) _scan.Focus();

            string reason = "";
            CartInfo mismatch = null;
            if (!idle) reason = r.Name + " " + RetortJudge.StageWord(r.Stage) + " 중 · 끝난 뒤 투입";
            else if (_pending.Count == 0) reason = "카트를 스캔하세요";
            else foreach (var c in _pending) if (mismatch == null && c.SterCode != _pending[0].SterCode) mismatch = c;
            if (mismatch != null) reason = "제품 불일치 · " + mismatch.Cart + " 빼기";
            _inputReason.Text = reason;
            _start.Enabled = idle && _pending.Count > 0 && mismatch == null;
            _remove.Enabled = idle && _pendingGrid.CurrentRow != null && _pendingGrid.CurrentRow.Selected;

            bool done = r.Stage == Stage.Done;
            _qa.Enabled = done;
            _qaReason.Text = done ? "" : r.Name + " " + RetortJudge.StageWord(r.Stage) + " · 완료 후 판정";
        }

        private void RemoveSelectedCart()
        {
            if (_pendingGrid.CurrentRow == null) return;
            _pending.RemoveAt(_pendingGrid.CurrentRow.Index);
            ShowCarts();
            UpdateInput();
        }

        private void StartBatch()
        {
            string list = _pending.Count + "대 (" + _pending[0].ProductName + ")";
            if (!ApcDialog.Confirm(FindForm(), Current.Name + "에서 " + list + " 배치를 시작할까요?", "배치 시작", ApcButtonVariant.Primary)) return;
            string batchNo = _source.StartBatch(Current.No, _pending.ToArray());
            _pending.Clear();
            ShowCarts();
            UpdateInput();
            ApcDialog.Alert(FindForm(), batchNo + " 배치를 시작했습니다.");
        }

        // ---- QA 판정 ---------------------------------------------------------------------------------------------------

        private void OpenQa(int index)
        {
            var r = _retorts[index];
            if (r.Stage != Stage.Done) { ApcDialog.Warn(FindForm(), r.Name + "는 아직 살균이 끝나지 않았습니다."); return; }
            var batch = _source.GetBatch(r.BatchNo);
            if (batch == null) return;
            using (var dlg = new QaJudgeDialog(batch, _source.FindQaName))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SendJudgement(dlg.Result);
            }
        }
    }
}
