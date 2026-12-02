using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 동도금 Lot 투입 관리 메인 화면: 라인 전체 판정판 → 투입 처리 줄(조 선택·랙·Lot 스캔·[투입 확인]) → 도금 계산 미리보기
    /// → 왼쪽 도금조 8개 표(+SAP 미전송) / 오른쪽 선택 조 상세 + 최근 알람 이력.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly Regex RackPattern = new Regex(@"^RK-\d{3}$");
        private static readonly Regex LotPattern = new Regex(@"^P\d{11}$");
        private const int DefaultTank = 3;

        private readonly IMainViewSource _source;
        private readonly List<LotInfo> _lots = new List<LotInfo>();
        private IList<TankInfo> _tanks;
        private string _rackCode = "";
        private int _selected = DefaultTank;
        private bool _syncing;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcComboBox _tankCombo = new ApcComboBox();
        private readonly ApcScanBox _rack = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox[] _lotBoxes = { new ApcScanBox { ScanOnly = true }, new ApcScanBox { ScanOnly = true }, new ApcScanBox { ScanOnly = true } };
        private readonly ApcButton _confirm = Button("투입 확인", ApcButtonVariant.Primary, 120);
        private readonly Label _inputReason = Caption("");
        private readonly ApcInfoStrip _calc = new ApcInfoStrip();

        private readonly ApcGrid _tankGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false, FillRows = true, MultiSelect = false };
        private readonly ApcNoticeBar _unsentBar = new ApcNoticeBar();
        private readonly ApcButton _forceButton = Button("강제 종료", ApcButtonVariant.Danger, 110);
        private readonly Label _forceReason = Caption("");
        private readonly ApcButton _historyButton = Button("도금 실적 조회", ApcButtonVariant.Normal, 140);

        private readonly Label _detailTitle = SectionTitle("");
        private readonly ApcValueCard _currentCard = Card("전류 PV", "A");
        private readonly ApcValueCard _voltageCard = Card("전압 PV", "V");
        private readonly ApcValueCard _tempCard = Card("온도 PV", "℃");
        private readonly ApcValueCard _remainCard = Card("남은 시간", "");
        private readonly ApcInfoStrip _detailStrip = new ApcInfoStrip();
        private readonly ApcNoticeBar _idleBar = new ApcNoticeBar();
        private Control _cardsRow, _stripRow, _idleRow;
        private readonly ApcGrid _alarmGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("동도금 Lot 투입 관리")
        {
            _source = source;
            BuildInputControls();
            BuildTankGrid();
            BuildAlarmGrid();
            _detailStrip.SetItems("랙", "Lot", "도금 조건");
            _detailStrip.Height = _calc.Height;
            _unsentBar.Height = S(40);
            _idleBar.Height = S(40);

            // 오른쪽: 선택 조 상세 위, 알람 이력이 남은 높이(Fill). Top 도킹은 나중에 Add한 것이 위.
            var right = new Panel { Dock = DockStyle.Fill };
            _detailTitle.Dock = DockStyle.Top;
            right.Controls.Add(Titled("최근 알람 이력", _alarmGrid));
            _stripRow = Columns(_detailStrip.Height, new Control[] { _detailStrip });
            _cardsRow = Columns(S(110), new Control[] { _currentCard, _voltageCard, _tempCard, _remainCard });
            _idleRow = Columns(_idleBar.Height, new Control[] { _idleBar });
            right.Controls.Add(_stripRow);
            right.Controls.Add(_cardsRow);
            right.Controls.Add(_idleRow);
            right.Controls.Add(_detailTitle);

            // 왼쪽: SAP 미전송 줄 위, 도금조 표가 남은 높이(Fill)
            var left = new Panel { Dock = DockStyle.Fill };
            left.Controls.Add(Titled("도금조 현황", _tankGrid, _forceReason, _forceButton, _historyButton));
            left.Controls.Add(Columns(_unsentBar.Height, new Control[] { _unsentBar }));

            Body.Controls.Add(FillColumns(new Control[] { left, right }, new[] { 56f, 44f }));
            Body.Controls.Add(Row(_calc, ClearButton()));
            Body.Controls.Add(Row(Caption("투입 조"), _tankCombo, Caption("랙"), _rack, Caption("Lot"),
                _lotBoxes[0], _lotBoxes[1], _lotBoxes[2], _confirm, _inputReason));
            Body.Controls.Add(Columns(S(130), new Control[] { _judge }));

            Reload();

            // 이벤트는 모두 만든 뒤 마지막에 연결(Clear·Rows.Add가 이벤트를 일으킨다)
            _tankCombo.SelectedIndexChanged += (s, e) => { if (!_syncing && _tankCombo.SelectedIndex >= 0) SelectTank(_tankCombo.SelectedIndex + 1); };
            _tankGrid.SelectionChanged += (s, e) => { if (!_syncing && _tankGrid.CurrentRow != null) SelectTank(_tankGrid.CurrentRow.Index + 1); };
            _rack.Scanned += (s, e) => e.Accepted = AcceptRack(e.Code);
            foreach (var box in _lotBoxes) box.Scanned += (s, e) => e.Accepted = AcceptLot(e.Code);
            _confirm.Click += (s, e) => StartPlating();
            _forceButton.Click += (s, e) => ForceStop();
            _historyButton.Click += (s, e) => OpenHistory();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            // 받는 칸마다 Accepts를 주고 모두 Attach: 스캔은 알맞은 칸으로 간다
            _rack.Attach(form);
            foreach (var box in _lotBoxes) box.Attach(form);
        }

        // ---- 구성 ----

        private void BuildInputControls()
        {
            for (int i = 1; i <= PlatingRules.TankCount; i++) _tankCombo.Items.Add(i + "조");
            _tankCombo.Width = S(90);
            _rack.Width = S(130);
            _rack.Accepts = c => RackPattern.IsMatch(c);
            for (int i = 0; i < _lotBoxes.Length; i++)
            {
                int index = i;
                _lotBoxes[i].Width = S(140);
                // 첫 빈 칸만 Lot을 받는다: 같은 Lot 칸이 여러 개여도 스캔이 갈 곳이 하나로 정해진다
                _lotBoxes[i].Accepts = c => LotPattern.IsMatch(c) && _lots.Count < PlatingRules.MaxLotsPerRack && index == _lots.Count;
            }
            _calc.SetItems("동두께 사양", "판넬 (장)", "면적 (dm²)", "전류 SV (A)", "도금 시간 (분)");
            _calc.Width = S(800);
        }

        private ApcButton ClearButton()
        {
            var b = Button("스캔 비우기", ApcButtonVariant.Normal, 120);
            b.Click += (s, e) => { ClearInput(); };
            return b;
        }

        private void BuildTankGrid()
        {
            _tankGrid.Columns.Add("tank", "도금조");
            _tankGrid.Columns.Add(new ApcLampColumn { Name = "state", HeaderText = "상태" });
            _tankGrid.Columns.Add("lot", "Lot");
            _tankGrid.Columns.Add("sv", "전류 SV(A)");
            _tankGrid.Columns.Add("pv", "전류 PV(A)");
            _tankGrid.Columns.Add("temp", "온도(℃)");
            _tankGrid.Columns.Add("remain", "남은 시간");
            _tankGrid.Columns["tank"].Width = S(60);
            _tankGrid.Columns["lot"].Width = S(136);
            _tankGrid.Columns["sv"].Width = S(92);
            _tankGrid.Columns["pv"].Width = S(92);
            foreach (string name in new[] { "temp", "remain" }) _tankGrid.Columns[name].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void BuildAlarmGrid()
        {
            _alarmGrid.Columns.Add(new ApcLampColumn());
            _alarmGrid.Columns.Add("time", "시각");
            _alarmGrid.Columns.Add("tank", "도금조");
            _alarmGrid.Columns.Add("text", "내용");
            _alarmGrid.Columns["time"].Width = S(90);
            _alarmGrid.Columns["tank"].Width = S(80);
            _alarmGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _alarmGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }

        // ---- 데이터 → 화면 ----

        private void Reload()
        {
            _tanks = _source.GetTanks();
            DateTime now = _source.Now;
            _syncing = true;
            _tankGrid.Rows.Clear();
            foreach (var t in _tanks) AddTankRow(t, now);
            _alarmGrid.Rows.Clear();
            foreach (var a in _source.GetRecentAlarms())
                _alarmGrid.Rows.Add(a.Kind, a.Time.ToString("HH:mm:ss"), a.Tank + "조", a.Text);
            _syncing = false;
            ShowJudge(now);
            ShowUnsent();
            SelectTank(_selected);
        }

        private void AddTankRow(TankInfo t, DateTime now)
        {
            var v = TankVerdict.Judge(t, now);
            int row = _tankGrid.Rows.Add(t.Number + "조", new ApcLampValue(v.Kind, v.Word), LotText(t),
                t.CurrentSv > 0 ? t.CurrentSv.ToString("#,0", CultureInfo.InvariantCulture) : "",
                double.IsNaN(t.CurrentPv) ? "" : t.CurrentPv.ToString("#,0", CultureInfo.InvariantCulture),
                double.IsNaN(t.Temperature) ? "" : t.Temperature.ToString("0.0", CultureInfo.InvariantCulture),
                RemainText(t, now));
            if (t.State == TankState.Plating && PlatingRules.CurrentStatus(t.CurrentSv, t.CurrentPv, t.DeviationSeconds) == StatusKind.Alarm)
                Emphasize(_tankGrid.Rows[row].Cells["pv"], StatusKind.Alarm);
            if (PlatingRules.TempStatus(t.Temperature) == StatusKind.Warn)
                Emphasize(_tankGrid.Rows[row].Cells["temp"], StatusKind.Warn);
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private static string LotText(TankInfo t)
        {
            if (t.Lots.Count == 0) return "";
            return t.Lots[0].Code + (t.Lots.Count > 1 ? " 외 " + (t.Lots.Count - 1) : "");
        }

        private static string RemainText(TankInfo t, DateTime now)
        {
            if (t.State == TankState.Idle || !t.StartTime.HasValue) return "";
            if (t.State == TankState.Done) return "00:00";
            TimeSpan left = t.StartTime.Value.AddMinutes(t.PlatingMinutes) - now;
            if (left < TimeSpan.Zero) left = TimeSpan.Zero;
            return ((int)left.TotalMinutes).ToString("00") + ":" + left.Seconds.ToString("00");
        }

        // 라인 전체 판정: 가장 나쁜 조(같으면 앞 조). 조 선택과 무관.
        private void ShowJudge(DateTime now)
        {
            TankInfo worst = null; TankVerdict worstVerdict = null;
            int plating = 0, idle = 0;
            foreach (var t in _tanks)
            {
                var v = TankVerdict.Judge(t, now);
                if (t.State == TankState.Plating) plating++;
                if (t.State == TankState.Idle) idle++;
                if (worstVerdict == null || TankVerdict.Severity(v.Kind) > TankVerdict.Severity(worstVerdict.Kind)) { worst = t; worstVerdict = v; }
            }
            if (worstVerdict != null && TankVerdict.Severity(worstVerdict.Kind) >= TankVerdict.Severity(StatusKind.Warn))
            {
                _judge.Status = worstVerdict.Kind;
                _judge.Text = worst.Number + "조 " + worstVerdict.Reason;
                _judge.SubText = worstVerdict.Detail;
            }
            else
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "이상 없음";
                _judge.SubText = "도금 중 " + plating + "개 조 · 대기 " + idle + "개 조";
            }
        }

        private void ShowUnsent()
        {
            var list = _source.GetUnsent();
            if (list.Count == 0)
            {
                _unsentBar.Status = StatusKind.Run;
                _unsentBar.Text = "SAP 전송 정상";
                _unsentBar.Detail = "";
                return;
            }
            var parts = new List<string>();
            foreach (var u in list) parts.Add(u.LotCode + " (" + u.Tank + "조)");
            _unsentBar.Status = StatusKind.Warn;
            _unsentBar.Text = "SAP 미전송 " + list.Count + "건";
            _unsentBar.Detail = string.Join(" · ", parts.ToArray());
        }

        // ---- 조 선택 ----

        private void SelectTank(int number)
        {
            _selected = number;
            _syncing = true;
            _tankCombo.SelectedIndex = number - 1;
            _tankGrid.ClearSelection();
            var row = _tankGrid.Rows[number - 1];
            row.Selected = true;
            _tankGrid.CurrentCell = row.Cells[0];
            _syncing = false;
            ShowDetail();
            UpdateInput();
        }

        private TankInfo SelectedTank { get { return _tanks[_selected - 1]; } }

        private void ShowDetail()
        {
            var t = SelectedTank;
            DateTime now = _source.Now;
            var v = TankVerdict.Judge(t, now);
            bool idle = t.State == TankState.Idle;
            _detailTitle.Text = t.Number + "조 상세";
            // 대기 조는 값이 없으니 빈 카드·빈 띠 대신 한 줄 알림만 보인다
            _cardsRow.Visible = _stripRow.Visible = !idle;
            _idleRow.Visible = idle;
            if (idle)
            {
                bool tempWarn = v.Kind == StatusKind.Warn;
                _idleBar.Status = tempWarn ? StatusKind.Warn : StatusKind.Stop;
                _idleBar.Text = t.Number + "조 대기 중";
                _idleBar.Detail = tempWarn ? TankVerdict.TempDetail(t) : "온도 " + t.Temperature.ToString("0.0", CultureInfo.InvariantCulture) + " ℃ · 랙과 Lot을 스캔해 투입";
                return;
            }

            _currentCard.Value = double.IsNaN(t.CurrentPv) ? "" : t.CurrentPv.ToString("#,0", CultureInfo.InvariantCulture);
            _currentCard.Status = t.State == TankState.Plating ? PlatingRules.CurrentStatus(t.CurrentSv, t.CurrentPv, t.DeviationSeconds)
                : idle ? StatusKind.Stop : StatusKind.Run;
            _currentCard.Footer = idle ? "" : "SV " + t.CurrentSv.ToString("#,0", CultureInfo.InvariantCulture);
            _currentCard.ShowLamp = true;

            _voltageCard.Value = double.IsNaN(t.Voltage) ? "" : t.Voltage.ToString("0.00", CultureInfo.InvariantCulture);
            _voltageCard.Status = idle ? StatusKind.Stop : StatusKind.Run;

            _tempCard.Value = double.IsNaN(t.Temperature) ? "" : t.Temperature.ToString("0.0", CultureInfo.InvariantCulture);
            _tempCard.Status = PlatingRules.TempStatus(t.Temperature);
            _tempCard.Footer = PlatingRules.TempWarnLow.ToString("0.0", CultureInfo.InvariantCulture) + " ~ "
                + PlatingRules.TempWarnHigh.ToString("0.0", CultureInfo.InvariantCulture);
            _tempCard.ShowLamp = true;

            _remainCard.Value = RemainText(t, now);
            _remainCard.Status = idle ? StatusKind.Stop : (v.Reason == "과도금" ? StatusKind.Warn : StatusKind.Run);
            DateTime? end = t.State == TankState.Done ? t.DoneTime : t.StartTime.HasValue ? t.StartTime.Value.AddMinutes(t.PlatingMinutes) : (DateTime?)null;
            _remainCard.Footer = end.HasValue ? "완료 " + end.Value.ToString("HH:mm:ss") : "";

            _detailStrip.SetValue("랙", t.RackCode);
            _detailStrip.SetValue("Lot", LotText(t));
            if (t.Lots.Count == 0) { _detailStrip.SetValue("도금 조건", ""); return; }
            var c = PlatingRules.ConditionFor(t.Lots[0].CopperSpec);
            _detailStrip.SetValue("도금 조건", t.Lots[0].CopperSpec + " · " + c.Asd.ToString("0.0", CultureInfo.InvariantCulture) + " ASD · " + c.Minutes + "분");
        }

        // ---- 투입 처리 ----

        private void UpdateInput()
        {
            string reason = PlatingRules.BlockReason(SelectedTank, _rackCode, _lots, l => _source.FindTankOfLot(l.Code));
            _confirm.Enabled = reason == null;
            _inputReason.Text = reason ?? "";
            _forceButton.Enabled = SelectedTank.State == TankState.Plating;
            _forceReason.Text = _forceButton.Enabled ? "" : "도금 중인 조를 선택하세요";
            ShowCalc();
        }

        private void ShowCalc()
        {
            string[] names = { "동두께 사양", "판넬 (장)", "면적 (dm²)", "전류 SV (A)", "도금 시간 (분)" };
            bool sameSpec = _lots.Count > 0;
            foreach (var l in _lots) if (l.CopperSpec != _lots[0].CopperSpec) sameSpec = false;
            _calc.Visible = sameSpec;   // 스캔 전에는 빈 값 칸을 보이지 않는다
            if (!sameSpec) return;

            int panels = 0;
            foreach (var l in _lots) panels += l.Panels;
            double area = PlatingRules.AreaDm2(_lots);
            string spec = _lots[0].CopperSpec;
            _calc.SetValue(names[0], spec);
            _calc.SetValue(names[1], panels.ToString());
            _calc.SetValue(names[2], area.ToString("0.00", CultureInfo.InvariantCulture));
            _calc.SetValue(names[3], PlatingRules.CurrentSv(spec, area).ToString("#,0", CultureInfo.InvariantCulture));
            _calc.SetValue(names[4], PlatingRules.ConditionFor(spec).Minutes.ToString());
        }

        private bool AcceptRack(string code)
        {
            if (LotPattern.IsMatch(code) && _lots.Count >= PlatingRules.MaxLotsPerRack) return Reject("Lot은 랙 1개에 최대 " + PlatingRules.MaxLotsPerRack + "개입니다 · " + code);
            if (!RackPattern.IsMatch(code)) return Reject("랙 바코드(RK-nnn)가 아닙니다 · " + code);
            foreach (var t in _tanks)
                if (t.State != TankState.Idle && t.RackCode == code) return Reject(code + " 랙은 " + t.Number + "조에서 사용 중입니다.");
            _rackCode = code;
            AfterScan();
            return true;
        }

        private bool AcceptLot(string code)
        {
            if (!LotPattern.IsMatch(code)) return Reject("Lot 바코드가 아닙니다 · " + code);
            if (_lots.Count >= PlatingRules.MaxLotsPerRack) return Reject("Lot은 랙 1개에 최대 " + PlatingRules.MaxLotsPerRack + "개입니다 · " + code);
            foreach (var l in _lots) if (l.Code == code) return Reject("이미 스캔한 Lot입니다 · " + code);
            var lot = _source.FindLot(code);
            if (lot == null) return Reject("SAP에 없는 Lot입니다 · " + code);
            _lots.Add(lot);
            AfterScan();
            return true;
        }

        // 거부: 입력 모델은 그대로 두고 칸 글자를 모델에 맞춘 뒤 경고창(스캔 처리가 끝난 다음)
        private bool Reject(string message)
        {
            BeginInvoke((Action)(() => { SyncBoxes(); ApcDialog.Warn(FindForm(), message); }));
            return false;
        }

        private void AfterScan()
        {
            BeginInvoke((Action)(() => { SyncBoxes(); UpdateInput(); }));
        }

        private void SyncBoxes()
        {
            _rack.Text = _rackCode;
            for (int i = 0; i < _lotBoxes.Length; i++) _lotBoxes[i].Text = i < _lots.Count ? _lots[i].Code : "";
        }

        private void ClearInput()
        {
            _lots.Clear();
            _rackCode = "";
            SyncBoxes();
            UpdateInput();
        }

        private void StartPlating()
        {
            if (PlatingRules.BlockReason(SelectedTank, _rackCode, _lots, l => _source.FindTankOfLot(l.Code)) != null) return;
            _source.StartPlating(_selected, _rackCode, new List<LotInfo>(_lots));
            ClearInput();
            Reload();
        }

        private void ForceStop()
        {
            var tank = SelectedTank;
            if (tank.State != TankState.Plating) return;
            using (var dlg = new ForceStopDialog(tank, _source.IsForeman))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ForceStop(tank.Number, dlg.BadgeCode, dlg.Reason, dlg.Detail);
            }
            Reload();
        }

        private void OpenHistory()
        {
            using (var form = new PlatingHistoryForm(_source)) form.ShowDialog(FindForm());
        }
    }
}
