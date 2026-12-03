using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 레토르트 살균기 배치 기록 메인 화면.
    /// 판정판(전 호기 중 가장 나쁜 것) → 배치 투입 줄(살균기·카트 스캔·[배치 시작]) → 투입 카트 표 → 살균기 타일 4 → 선택 호기 현재 배치 | 최근 이벤트.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int UnitCount = 4;

        private readonly IMainViewSource _source;
        private readonly List<CartInfo> _carts = new List<CartInfo>();
        private IList<SterilizerState> _states;
        private int _selectedUnit = 2;
        private string _rejectText = "";

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[UnitCount];
        private readonly ApcComboBox _unit = new ApcComboBox();
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _start;
        private readonly Label _note = Caption("");
        private readonly ApcGrid _cartGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly Panel _cartCell;

        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcValueCard _pv2 = Card("냉점 온도", "℃"), _pv1 = Card("기준 온도", "℃"), _pressure = Card("압력", "kgf/cm²"),
            _f0 = Card("F0 누적", "분"), _deviation = Card("온도 편차 누적", "초"), _remain = Card("유지 남은 시간", "");
        private readonly ApcTrendChart _chart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly Panel _detailCell;
        private readonly ApcButton _qa;
        private readonly Label _qaReason = Caption("");
        private readonly ApcGrid _eventGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("레토르트 살균 배치 기록")
        {
            _source = source;
            _states = source.GetSterilizers();

            _strip.SetItems("배치 번호", "제품", "살균 조건", "단계");
            _scan.Width = S(300);
            _unit.Width = S(130);
            _start = Button("배치 시작", ApcButtonVariant.Primary, 130);
            _qa = Button("QA 출고 판정", ApcButtonVariant.Normal, 150);
            var history = Button("배치 기록 조회", ApcButtonVariant.Normal, 150);
            var clear = Button("카트 비우기", ApcButtonVariant.Normal, 130);

            BuildCartGrid();
            BuildEventGrid();
            var tileCells = new Control[UnitCount];
            for (int i = 0; i < UnitCount; i++)
            {
                int unit = i + 1;
                _tiles[i] = new ApcStatusTile { Dock = DockStyle.Fill };
                _tiles[i].Click += (s, e) => SelectUnit(unit);
                _tiles[i].DoubleClick += (s, e) => { SelectUnit(unit); if (_qa.Enabled) OpenQa(); };
                tileCells[i] = _tiles[i];
            }

            _cartCell = Titled("투입 카트", _cartGrid, clear);
            _detailCell = Titled("현재 배치", BuildDetail(), _qaReason, _qa);
            var eventCell = Titled("최근 이벤트", _eventGrid, history);

            // Top 도킹은 나중에 Add한 것이 위 → Fill(상세 | 이벤트) 먼저, 그다음 아래 줄부터
            Body.Controls.Add(FillColumns(new Control[] { _detailCell, eventCell }, new[] { 62f, 38f }));
            Body.Controls.Add(Columns(S(96), tileCells));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(Rules.MaxCarts), true), new Control[] { _cartCell }));
            Body.Controls.Add(Row(Caption("살균기"), _unit, Caption("카트 스캔"), _scan, _start, _note));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            Reload();
            // 샘플: 2호기 투입 전 카트 2대 스캔된 상태(실제는 스캔으로 채워진다)
            if (source is SampleMainViewSource)
            {
                _carts.Add(source.FindCart("CT-0312"));
                _carts.Add(source.FindCart("CT-0315"));
                ShowCarts();
            }
            // 이벤트 구독은 마지막(Reload·Rows.Add가 일으키는 이벤트를 피한다)
            _scan.Scanned += OnScanned;
            _unit.SelectedIndexChanged += (s, e) => UpdateStart();
            _start.Click += (s, e) => StartBatch();
            _qa.Click += (s, e) => OpenQa();
            history.Click += (s, e) => { using (var f = new BatchHistoryForm(_source)) f.ShowDialog(FindForm()); };
            clear.Click += (s, e) => ClearCarts();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }

        private Control BuildDetail()
        {
            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Controls.Add(_chart);
            var chartTitle = SectionTitle("냉점 온도 추이 (점선 = 살균 온도)");
            chartTitle.Dock = DockStyle.Top;
            panel.Controls.Add(chartTitle);
            panel.Controls.Add(Columns(S(110), new Control[] { _pv2, _pv1, _pressure, _f0, _deviation, _remain }));
            panel.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));
            return panel;
        }

        private void BuildCartGrid()
        {
            _cartGrid.Columns.Add("cart", "카트");
            _cartGrid.Columns.Add("lot", "생산 Lot");
            _cartGrid.Columns.Add("product", "제품");
            _cartGrid.Columns.Add("qty", "수량");
            _cartGrid.Columns.Add("fill", "충전 완료");
            _cartGrid.Columns.Add("elapsed", "충전 후 경과");
            _cartGrid.Columns.Add("cond", "살균 조건");
            _cartGrid.Columns["product"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _cartGrid.Columns["product"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (string c in new[] { "cart", "lot", "qty", "fill", "elapsed", "cond" }) _cartGrid.Columns[c].Width = S(150);
        }

        private void BuildEventGrid()
        {
            _eventGrid.Columns.Add(new ApcLampColumn());
            _eventGrid.Columns.Add("start", "시작");
            _eventGrid.Columns.Add("unit", "호기");
            _eventGrid.Columns.Add("item", "항목");
            _eventGrid.Columns.Add("detail", "내용");
            _eventGrid.Columns["detail"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _eventGrid.Columns["detail"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _eventGrid.Columns["start"].Width = S(110);
            _eventGrid.Columns["unit"].Width = S(80);
            _eventGrid.Columns["item"].Width = S(150);
        }

        // ---- 상태 판정 (항목별 판정은 Rules, 호기 전체는 여기서 가장 나쁜 것) ----
        private StatusKind UnitStatus(SterilizerState s, out string reason)
        {
            reason = "";
            if (s.Stage == SterStage.Idle) return StatusKind.Stop;
            if (s.Stopped) { reason = "이상 정지 · 즉시 보류"; return StatusKind.Alarm; }
            if (Rules.PressureStatus(s.Pressure, s.Stage) == StatusKind.Alarm)
            {
                reason = "냉각 압력 미달 " + Rules.Pressure(s.Pressure) + " kgf/cm² (하한 " + Rules.Pressure(Rules.MinCoolPressure) + ") · 파우치 팽창 위험";
                return StatusKind.Alarm;
            }
            StatusKind dev = Rules.DeviationStatus(s.DeviationSec);
            if (dev == StatusKind.Alarm) { reason = "온도 편차 누적 " + s.DeviationSec + "초 (" + Rules.DeviationHoldSeconds + "초 이상) · 자동 보류"; return dev; }
            SterCondition c = _source.GetCondition(s.SterCode);
            StatusKind f0 = s.Stage == SterStage.Done ? Rules.F0Status(s.F0, c.MinF0, c.TargetF0) : StatusKind.Run;
            if (f0 == StatusKind.Alarm) { reason = "F0 " + Rules.F0(s.F0) + " (최소 " + Rules.F0(c.MinF0) + ") · 자동 보류"; return f0; }
            if (f0 == StatusKind.Warn) { reason = "F0 " + Rules.F0(s.F0) + " (목표 " + Rules.F0(c.TargetF0) + ") · QA 판정 대기"; return f0; }
            if (dev == StatusKind.Warn) { reason = "온도 편차 누적 " + s.DeviationSec + "초 (" + Rules.DeviationHoldSeconds + "초 이상 보류)"; return dev; }
            return StatusKind.Run;
        }

        private static int Severity(StatusKind k) { return k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : k == StatusKind.Run ? 1 : 0; }

        private void Reload()
        {
            _states = _source.GetSterilizers();
            var statuses = new StatusKind[UnitCount];
            var reasons = new string[UnitCount];
            for (int i = 0; i < UnitCount; i++)
            {
                statuses[i] = UnitStatus(_states[i], out reasons[i]);
                _tiles[i].Text = _states[i].Unit + "호기  " + Rules.StageWord(_states[i].Stage);
                _tiles[i].Status = statuses[i];
            }
            ShowJudge(statuses, reasons);
            ReloadUnitCombo();
            ReloadEvents();
            SelectUnit(_selectedUnit);
            UpdateStart();
        }

        private void ShowJudge(StatusKind[] statuses, string[] reasons)
        {
            int worst = 0;
            foreach (StatusKind k in statuses) worst = Math.Max(worst, Severity(k));
            var at = new List<int>();
            for (int i = 0; i < UnitCount; i++) if (Severity(statuses[i]) == worst) at.Add(i);
            string[] words = { "대기", "정상 가동", "주의", "알람" };
            StatusKind[] kinds = { StatusKind.Stop, StatusKind.Run, StatusKind.Warn, StatusKind.Alarm };
            _judge.Status = kinds[worst];
            if (worst <= 1) { _judge.Text = words[worst]; _judge.SubText = worst == 1 ? "이상 없음" : "가동 중인 살균기 없음"; return; }
            if (at.Count == 1) { _judge.Text = (at[0] + 1) + "호기 " + words[worst]; _judge.SubText = reasons[at[0]]; return; }
            var names = new List<string>();
            foreach (int i in at) names.Add((i + 1) + "호기");
            _judge.Text = words[worst] + " " + at.Count + "건";
            _judge.SubText = string.Join(" · ", names.ToArray());   // 사유는 호기를 눌러 확인
        }

        private void ReloadUnitCombo()
        {
            string keep = _unit.SelectedItem as string;
            _unit.Items.Clear();
            foreach (SterilizerState s in _states) if (s.Stage == SterStage.Idle) _unit.Items.Add(s.Unit + "호기");
            if (_unit.Items.Count > 0) _unit.SelectedIndex = keep == null ? 0 : Math.Max(0, _unit.Items.IndexOf(keep));
        }

        private void ReloadEvents()
        {
            _eventGrid.Rows.Clear();
            foreach (BatchEvent e in _source.GetRecentEvents())
                _eventGrid.Rows.Add(e.Kind, e.Start.ToString("HH:mm:ss"), e.Unit + "호기", e.Item, e.Detail);
        }

        // ---- 선택 호기 상세 ----
        private void SelectUnit(int unit)
        {
            _selectedUnit = unit;
            for (int i = 0; i < UnitCount; i++) _tiles[i].Selected = i + 1 == unit;
            SterilizerState s = _states[unit - 1];
            bool idle = s.Stage == SterStage.Idle;
            _detailCell.Text = unit + "호기 현재 배치";
            ShowCards(s, idle);
            ShowStrip(s, idle);
            ShowChart(s, idle);
            ShowQaButton(s);
        }

        private void ShowCards(SterilizerState s, bool idle)
        {
            StatusKind live = idle ? StatusKind.Stop : StatusKind.Run;
            _pv2.Value = Rules.Temp(s.Pv2); _pv2.Status = live;
            _pv1.Value = Rules.Temp(s.Pv1); _pv1.Status = live;
            _pressure.Value = Rules.Pressure(s.Pressure); _pressure.Status = Rules.PressureStatus(s.Pressure, s.Stage); _pressure.ShowLamp = !idle;
            _deviation.Value = idle ? "" : s.DeviationSec.ToString(); _deviation.Status = idle ? StatusKind.Stop : Rules.DeviationStatus(s.DeviationSec); _deviation.ShowLamp = !idle;
            _remain.Value = s.Stage == SterStage.Hold ? Rules.MmSs(s.HoldRemainSec) : ""; _remain.Status = s.Stage == SterStage.Hold ? StatusKind.Run : StatusKind.Stop;
            _f0.Value = Rules.F0(s.F0);
            _f0.Title = s.Stage == SterStage.Done ? "최종 F0" : "F0 누적";
            _f0.Footer = "";
            _f0.Status = live;
            _f0.ShowLamp = false;
            if (idle) return;
            SterCondition c = _source.GetCondition(s.SterCode);
            if (s.Stage != SterStage.Done) { _f0.Footer = "목표 " + Rules.F0(c.TargetF0) + " · 최소 " + Rules.F0(c.MinF0); return; }
            StatusKind f = Rules.F0Status(s.F0, c.MinF0, c.TargetF0);
            _f0.Status = f;
            _f0.ShowLamp = true;
            _f0.Footer = f == StatusKind.Alarm ? "보류 · 최소 " + Rules.F0(c.MinF0)
                       : f == StatusKind.Warn ? "주의 · 목표 " + Rules.F0(c.TargetF0)
                       : "정상 · 목표 " + Rules.F0(c.TargetF0);
        }

        private void ShowStrip(SterilizerState s, bool idle)
        {
            string cond = "";
            if (!idle)
            {
                SterCondition c = _source.GetCondition(s.SterCode);
                cond = c.Code + " (" + Rules.Temp(c.TempC) + " ℃ · " + c.HoldMinutes + "분)";
            }
            _strip.SetValue("배치 번호", s.BatchNo);
            _strip.SetValue("제품", s.ProductName);
            _strip.SetValue("살균 조건", cond);
            _strip.SetValue("단계", idle ? Rules.StageWord(s.Stage) : Rules.StageWord(s.Stage) + " · 카트 " + s.CartCount + "대");
        }

        private void ShowChart(SterilizerState s, bool idle)
        {
            _chart.Reference = idle ? (double?)null : _source.GetCondition(s.SterCode).TempC;
            _chart.SetValues(idle ? new double[0] : _source.GetTemperatureTrend(s.BatchNo));
            _chart.XLabels = new[] { "시작", "", "현재" };
        }

        private void ShowQaButton(SterilizerState s)
        {
            bool ready = false;
            string reason;
            if (s.Stage == SterStage.Idle) reason = "배치 없음";
            else if (s.Stage != SterStage.Done) reason = Rules.StageWord(s.Stage) + " 중 · 완료 후 판정";
            else
            {
                BatchRecord b = _source.GetBatch(s.BatchNo);
                ready = b != null && b.Judgement == "미판정";
                reason = ready ? "" : "판정 완료";
            }
            _qa.Enabled = ready;
            _qaReason.Text = reason;
        }

        private void OpenQa()
        {
            SterilizerState s = _states[_selectedUnit - 1];
            BatchRecord batch = _source.GetBatch(s.BatchNo);
            if (batch == null) return;
            using (var dlg = new QaJudgeDialog(batch, _source.GetCondition(batch.SterCode), _source.GetBatchEvents(batch.BatchNo), _source.IsQaBadge))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SubmitJudgement(batch.BatchNo, dlg.Judgement, dlg.Remark, dlg.QaBadge);
                Reload();
                ApcDialog.Alert(FindForm(), batch.BatchNo + " 판정 '" + dlg.Judgement + "' 을(를) ERP로 전송했습니다.");
            }
        }

        // ---- 배치 투입 ----
        private void OnScanned(object sender, ScanEventArgs e)
        {
            string reason = CheckCart(e.Code);
            e.Accepted = reason == null;
            if (reason != null)
            {
                _rejectText = e.Code + " 거부 · " + reason;
                UpdateStart();
                string text = _rejectText;
                BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), text)));   // 스캔 처리 뒤에 경고창
                return;
            }
            CartInfo cart = _source.FindCart(e.Code);
            _carts.Add(cart);
            _rejectText = "";
            _scan.Clear();
            ShowCarts();
        }

        /// <summary>스캔한 카트를 받을 수 있는지. 받을 수 없으면 이유, 받으면 null.</summary>
        private string CheckCart(string code)
        {
            if (!code.StartsWith(Rules.CartPrefix, StringComparison.Ordinal)) return "카트 바코드가 아닙니다";
            if (_unit.SelectedItem == null) return "투입할 살균기가 없습니다";
            if (_carts.Count >= Rules.MaxCarts) return "카트는 한 배치에 최대 " + Rules.MaxCarts + "대";
            if (_carts.Exists(c => c.Cart == code)) return "이미 스캔한 카트";
            CartInfo cart = _source.FindCart(code);
            if (cart == null) return "등록되지 않은 카트";
            if (_source.IsCartUsed(code)) return "이미 살균된 카트 (다른 배치에 들어감)";
            TimeSpan since = _source.Now - cart.FillEnd;
            if (since > TimeSpan.FromMinutes(Rules.FillToStartMinutes))
                return "충전 완료 후 " + (int)since.TotalMinutes + "분 경과 (" + Rules.FillToStartMinutes + "분 이내 필요)";
            if (_carts.Count > 0 && _carts[0].ProductCode != cart.ProductCode)
                return "제품 불일치 · " + cart.ProductCode + " ≠ " + _carts[0].ProductCode;
            return null;
        }

        private void ShowCarts()
        {
            _cartGrid.Rows.Clear();
            foreach (CartInfo c in _carts)
                _cartGrid.Rows.Add(c.Cart, c.Lot, c.ProductName, Rules.Qty(c.Qty), c.FillEnd.ToString("HH:mm:ss"),
                    Rules.MmSs((int)(_source.Now - c.FillEnd).TotalSeconds), c.SterCode);
            _cartCell.Text = "투입 카트 (" + _carts.Count + "/" + Rules.MaxCarts + ")";
            UpdateStart();
        }

        private void UpdateStart()
        {
            bool hasUnit = _unit.SelectedItem != null;
            _scan.Enabled = hasUnit;
            _start.Enabled = hasUnit && _carts.Count > 0;
            string reason = !hasUnit ? "대기 중인 살균기 없음" : _carts.Count == 0 ? "카트 스캔 필요" : "";
            _note.ForeColor = _rejectText.Length > 0 ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
            _note.Text = _rejectText.Length > 0 ? _rejectText : reason;
        }

        private void ClearCarts()
        {
            if (_carts.Count == 0) return;
            if (!ApcDialog.Confirm(FindForm(), "스캔한 카트 " + _carts.Count + "대를 비울까요?")) return;
            _carts.Clear();
            _rejectText = "";
            ShowCarts();
        }

        private void StartBatch()
        {
            int unit = int.Parse(((string)_unit.SelectedItem).Replace("호기", ""));
            if (!ApcDialog.Confirm(FindForm(), unit + "호기에서 카트 " + _carts.Count + "대로 배치를 시작할까요?", "배치 시작", ApcButtonVariant.Primary)) return;
            string batchNo = _source.StartBatch(unit, _carts);
            _carts.Clear();
            _rejectText = "";
            _selectedUnit = unit;
            ShowCarts();
            Reload();
            ApcDialog.Alert(FindForm(), batchNo + " 배치를 시작했습니다.");
        }
    }
}
