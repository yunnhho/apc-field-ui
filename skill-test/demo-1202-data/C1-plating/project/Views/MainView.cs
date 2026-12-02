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
    /// 동도금 라인 Lot 투입·도금 시간 관리 메인 화면.
    /// 위에서부터: 라인 판정판(+가동 현황·SAP 미전송 카드) → 투입 처리(스캔·[투입 확인]) → 도금조 8개 표 + 선택 도금조 상세 → 알람 이력 · SAP 미전송 목록.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed partial class MainView : ApcTemplateView
    {
        private const int TankCount = 8;
        private const int DetailCardHeight = 120;

        private readonly IMainViewSource _source;
        private IList<TankInfo> _tanks;
        private CommState _comm;
        private int _selected;          // 선택 도금조(1~8), 0 = 아직 없음
        private bool _syncing;          // 표 ↔ 콤보 선택 동기화 중
        private string _rackCode = "";
        private readonly List<LotInfo> _lots = new List<LotInfo>();

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _runCard = Card("가동 중 도금조", "개조");
        private readonly ApcValueCard _unsentCard = Card("SAP 미전송", "건");

        private readonly ApcComboBox _tankCombo = new ApcComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ApcScanBox _rackBox = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox[] _lotBoxes = { new ApcScanBox { ScanOnly = true }, new ApcScanBox { ScanOnly = true }, new ApcScanBox { ScanOnly = true } };
        private readonly ApcInfoStrip _planStrip = new ApcInfoStrip();
        private readonly Panel _planHolder = new Panel();   // 스캔 전에는 띠를 숨기고 자리만 비워 둔다(버튼이 밀리지 않게)
        private readonly ApcButton _clearButton = Button("초기화", ApcButtonVariant.Normal, 80);
        private readonly ApcButton _startButton = Button("투입 확인", ApcButtonVariant.Primary, 120);
        private readonly Label _startReason = Caption("");

        private readonly ApcGrid _tankGrid = new ApcGrid { ReadOnly = true, ClearInitialSelection = false, FillRows = true, Dock = DockStyle.Fill };
        private readonly ApcValueCard _currentCard = Card("전류", "A"), _voltCard = Card("전압", "V"), _tempCard = Card("온도", "℃");
        private readonly ApcInfoStrip _rackStrip = new ApcInfoStrip(), _condStrip = new ApcInfoStrip();
        private readonly ApcGrid _lotGrid = new ApcGrid { ReadOnly = true };
        private readonly ApcButton _forceButton = Button("강제 종료", ApcButtonVariant.Danger, 120);
        private readonly Label _forceReason = Caption("");
        private readonly Panel _detailPanel;

        private readonly ApcGrid _alarmGrid = new ApcGrid { ReadOnly = true, Dock = DockStyle.Fill };
        private readonly ApcGrid _unsentGrid = new ApcGrid { ReadOnly = true, Dock = DockStyle.Fill };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("도금 Lot 투입 관리")
        {
            _source = source;
            _judge.Margin = new Padding(0, 0, S(12), 0);

            BuildGrids();
            BuildInputControls();

            var history = Button("도금 실적 조회", ApcButtonVariant.Normal, 150);
            var alarmCell = Titled("최근 알람 이력", _alarmGrid, history);
            var unsentCell = Titled("SAP 미전송", _unsentGrid);

            int detailContentHeight = S(DetailCardHeight) + S(12) + 2 * (_rackStrip.Height + S(12)) + ApcGrid.HeightForRows(3) + S(12);
            int midHeight = Math.Max(TitledHeight(ApcGrid.HeightForRows(TankCount)), TitledHeight(detailContentHeight, true));
            var tankCell = Titled("도금조 현황", _tankGrid);
            _detailPanel = Titled("상세", BuildDetailContent(), _forceReason, _forceButton);

            // Top 도킹은 나중에 Add한 것이 위 → 알람·미전송(Fill) 먼저, 그다음 아래 줄부터
            Body.Controls.Add(FillColumns(new Control[] { alarmCell, unsentCell }, new[] { 62f, 38f }));
            Body.Controls.Add(Columns(midHeight, new Control[] { tankCell, _detailPanel }, new[] { 58f, 42f }));
            Body.Controls.Add(BuildInputRow());
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _runCard, _unsentCard }, new[] { 56f, 22f, 22f }));

            ReloadData();

            // 이벤트는 모든 컨트롤을 만든 뒤 마지막에 연결(생성 중 Clear·Rows.Add가 이벤트를 일으킨다)
            _tankGrid.SelectionChanged += (s, e) => OnTankGridSelection();
            _tankCombo.SelectedIndexChanged += (s, e) => { if (!_syncing && _tankCombo.SelectedIndex >= 0) SelectTank(_tankCombo.SelectedIndex + 1); };
            _rackBox.Scanned += OnRackScanned;
            foreach (var box in _lotBoxes) box.Scanned += OnLotScanned;
            _clearButton.Click += (s, e) => ClearInput();
            _startButton.Click += (s, e) => StartPlating();
            _forceButton.Click += (s, e) => ForceEnd();
            history.Click += (s, e) => OpenHistory();
            _unsentGrid.CellClick += OnUnsentCellClick;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();   // 생성자 시점엔 폼이 없다
            if (form == null) return;
            _rackBox.Attach(form);
            foreach (var box in _lotBoxes) box.Attach(form);
        }

        // ---- 구성 ----
        private void BuildGrids()
        {
            _tankGrid.Columns.Add(new ApcLampColumn { Name = "state", HeaderText = "상태" });
            _tankGrid.Columns.Add("tank", "도금조");
            _tankGrid.Columns.Add("lot", "Lot No.");
            _tankGrid.Columns.Add("sv", "전류 SV(A)");
            _tankGrid.Columns.Add("pv", "전류 PV(A)");
            _tankGrid.Columns.Add("temp", "온도(℃)");
            _tankGrid.Columns.Add("remain", "남은 시간");
            FillAllExceptLamp(_tankGrid);
            _tankGrid.Columns["lot"].FillWeight = 160;   // "P26110004142 외 1"이 잘리지 않게

            _lotGrid.Columns.Add("lot", "Lot No.");
            _lotGrid.Columns.Add("name", "제품명");
            _lotGrid.Columns.Add("panels", "판넬 수(장)");
            _lotGrid.Columns.Add("area", "면적(dm²)");
            _lotGrid.Columns["lot"].Width = S(150);
            _lotGrid.Columns["panels"].Width = S(110);
            _lotGrid.Columns["area"].Width = S(110);
            _lotGrid.Columns["name"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _lotGrid.Columns["name"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _lotGrid.Height = ApcGrid.HeightForRows(3);

            _alarmGrid.Columns.Add(new ApcLampColumn { Name = "level", HeaderText = "구분" });
            _alarmGrid.Columns.Add("time", "시각");
            _alarmGrid.Columns.Add("tank", "도금조");
            _alarmGrid.Columns.Add("text", "내용");
            _alarmGrid.Columns["time"].Width = S(110);
            _alarmGrid.Columns["tank"].Width = S(90);
            _alarmGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _alarmGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            _unsentGrid.Columns.Add("lot", "Lot No.");
            _unsentGrid.Columns.Add("tank", "도금조");
            _unsentGrid.Columns.Add("done", "완료");
            _unsentGrid.Columns.Add("reason", "사유");
            _unsentGrid.Columns.Add(new ApcIconColumn { Name = "resend", HeaderText = "재전송", IconName = "icon_reset" });
            _unsentGrid.Columns["lot"].Width = S(150);
            _unsentGrid.Columns["tank"].Width = S(90);
            _unsentGrid.Columns["done"].Width = S(110);
            _unsentGrid.Columns["resend"].Width = S(90);
            _unsentGrid.Columns["reason"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _unsentGrid.Columns["reason"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private static void FillAllExceptLamp(ApcGrid grid)
        {
            foreach (DataGridViewColumn c in grid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void BuildInputControls()
        {
            for (int i = 1; i <= TankCount; i++) _tankCombo.Items.Add(i + "조");
            _tankCombo.Width = S(90);
            _rackBox.Width = S(120);
            _rackBox.Accepts = c => PlatingRules.IsRackCode(c);
            for (int i = 0; i < _lotBoxes.Length; i++)
            {
                int index = i;
                _lotBoxes[i].Width = S(132);
                // 형식이 맞는 Lot 코드는 비어 있는 첫 칸으로 간다. 3칸이 다 찼으면 받는 칸이 없어 아래 처리에서 거부한다.
                _lotBoxes[i].Accepts = c => PlatingRules.IsLotCode(c) && _lots.Count == index;
            }

            _planStrip.SetItems("동두께 사양", "전류 SV (A)", "도금 시간 (분)");
            _planStrip.SetValue("동두께 사양", "C35");
            _planStrip.SetValue("전류 SV (A)", "1000");
            _planStrip.SetValue("도금 시간 (분)", "63");
            _planStrip.Dock = DockStyle.None;
            _planHolder.Size = new Size(_planStrip.PreferredWidth, _planStrip.Height);
            _planStrip.Dock = DockStyle.Fill;
            _planHolder.Controls.Add(_planStrip);
            ShowPlan(null);
        }

        private Control BuildInputRow()
        {
            return Row(Caption("도금조"), _tankCombo, Caption("랙"), _rackBox, Caption("Lot"), _lotBoxes[0], _lotBoxes[1], _lotBoxes[2],
                _planHolder, _clearButton, _startButton, _startReason);
        }

        private Control BuildDetailContent()
        {
            _rackStrip.SetItems("랙", "동두께 사양", "판넬 수 (장)");
            _condStrip.SetItems("전류 밀도 (ASD)", "도금 시간 (분)", "면적 (dm²)");
            var panel = new Panel { Dock = DockStyle.Fill };
            // Top 도킹: 아래 줄부터 Add
            panel.Controls.Add(Columns(ApcGrid.HeightForRows(3), new Control[] { _lotGrid }));
            panel.Controls.Add(Columns(_condStrip.Height, new Control[] { _condStrip }));
            panel.Controls.Add(Columns(_rackStrip.Height, new Control[] { _rackStrip }));
            panel.Controls.Add(Columns(S(DetailCardHeight), new Control[] { _currentCard, _voltCard, _tempCard }));
            return panel;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        // ---- 데이터 읽기 → 화면 ----
        private void ReloadData()
        {
            _tanks = _source.GetTanks();
            _comm = _source.GetComm();
            DateTime now = _source.Now;

            if (_selected == 0) _selected = FirstWorstTank(now);
            ShowJudge(now);
            ShowTankGrid(now);
            ShowAlarms();
            ShowUnsent();
            ShowDetail(now);
            UpdateStartState();
        }

        private int FirstWorstTank(DateTime now)
        {
            foreach (var kind in new[] { StatusKind.Alarm, StatusKind.Warn })
                foreach (var t in _tanks)
                    if (PlatingRules.JudgeTank(t, now).Kind == kind) return t.No;
            return 1;
        }

        private bool NoValueYet()
        {
            if (!_comm.PlcOnline) return true;
            foreach (var t in _tanks) if (t.TempC.HasValue) return false;
            return true;
        }

        private void ShowJudge(DateTime now)
        {
            var line = PlatingRules.JudgeLine(_tanks, _comm, now);
            _judge.Status = line.Kind;
            _judge.Text = line.Text;
            _judge.SubText = line.SubText;

            int running = 0, idle = 0, done = 0;
            foreach (var t in _tanks)
            {
                if (t.Phase == TankPhase.Plating) running++;
                else if (t.Phase == TankPhase.Idle) idle++;
                else done++;
            }
            bool noValue = NoValueYet();
            _runCard.Value = noValue ? "" : running.ToString();
            _runCard.Status = noValue ? StatusKind.Stop : StatusKind.Run;
            _runCard.Footer = noValue ? "" : "대기 " + idle + " · 꺼냄 대기 " + done;
        }

        private void ShowTankGrid(DateTime now)
        {
            _syncing = true;
            _tankGrid.Rows.Clear();
            foreach (var t in _tanks)
            {
                var verdict = PlatingRules.JudgeTank(t, now);
                int row = _tankGrid.Rows.Add(new ApcLampValue(verdict.Kind, verdict.Word), t.No + "조", LotText(t),
                    t.SvA.HasValue ? t.SvA.Value.ToString() : "", t.PvA.HasValue ? t.PvA.Value.ToString() : "",
                    t.TempC.HasValue ? PlatingRules.Fmt(t.TempC.Value, "0.0") : "", PlatingRules.RemainText(t.RemainSec));
                if (PlatingRules.CurrentKind(t) == StatusKind.Alarm) Emphasize(_tankGrid.Rows[row].Cells["pv"], StatusKind.Alarm);
                if (t.Online && t.TempC.HasValue && PlatingRules.TempOutOfWarnBand(t.TempC.Value)) Emphasize(_tankGrid.Rows[row].Cells["temp"], StatusKind.Warn);
            }
            SelectGridRow(_selected);
            _syncing = false;
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private static string LotText(TankInfo t)
        {
            if (t.Lots.Length == 0) return "";
            return t.Lots.Length == 1 ? t.Lots[0].LotNo : t.Lots[0].LotNo + " 외 " + (t.Lots.Length - 1);
        }

        private void SelectGridRow(int tankNo)
        {
            if (tankNo < 1 || tankNo > _tankGrid.Rows.Count) return;
            _tankGrid.ClearSelection();
            var row = _tankGrid.Rows[tankNo - 1];
            row.Selected = true;
            _tankGrid.CurrentCell = row.Cells["tank"];
            _tankCombo.SelectedIndex = tankNo - 1;
        }

        private void ShowAlarms()
        {
            _alarmGrid.Rows.Clear();
            foreach (var a in _source.GetAlarms())
                _alarmGrid.Rows.Add(new ApcLampValue(a.Kind, KindWord(a.Kind)), a.At.ToString("HH:mm:ss"),
                    a.TankNo == 0 ? "전체" : a.TankNo + "조", a.Text);
        }

        private static string KindWord(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Alarm: return "알람";
                case StatusKind.Warn: return "경고";
                case StatusKind.Run: return "복귀";
                default: return "기록";
            }
        }

        private void ShowUnsent()
        {
            var unsent = _source.GetUnsent();
            _unsentGrid.Rows.Clear();
            DateTime oldest = DateTime.MaxValue;
            foreach (var u in unsent.Records)
            {
                _unsentGrid.Rows.Add(u.LotNo, u.TankNo + "조", u.CompletedAt.ToString("HH:mm:ss"), u.Reason, _comm.SapOnline);
                if (u.CompletedAt < oldest) oldest = u.CompletedAt;
            }
            _unsentCard.Value = unsent.Total.ToString("#,0");
            _unsentCard.Status = unsent.Total > 0 || !_comm.SapOnline ? StatusKind.Warn : StatusKind.Run;
            if (!_comm.SapOnline) _unsentCard.Footer = _comm.SapLastOkAt == "" ? "SAP 응답 없음" : "SAP 응답 없음 · 최근 " + _comm.SapLastOkAt;
            else _unsentCard.Footer = unsent.Total > 0 && oldest != DateTime.MaxValue ? "가장 오래된 건 " + oldest.ToString("HH:mm:ss") : "";
        }

        private void ShowDetail(DateTime now)
        {
            var t = _tanks[_selected - 1];
            _detailPanel.Text = t.No + "조 상세";

            _currentCard.Value = t.PvA.HasValue ? t.PvA.Value.ToString() : "";
            _currentCard.Footer = t.SvA.HasValue ? "SV " + t.SvA.Value : "";
            _currentCard.Status = PlatingRules.CurrentKind(t);

            _voltCard.Value = t.VoltV.HasValue ? PlatingRules.Fmt(t.VoltV.Value, "0.00") : "";
            _voltCard.Status = t.Online && t.Phase == TankPhase.Plating ? StatusKind.Run : StatusKind.Stop;

            _tempCard.Value = t.TempC.HasValue ? PlatingRules.Fmt(t.TempC.Value, "0.0") : "";
            _tempCard.Footer = !t.TempC.HasValue ? "" : "허용 " + PlatingRules.Fmt(PlatingRules.TempWarnLow, "0.0") + " ~ " + PlatingRules.Fmt(PlatingRules.TempWarnHigh, "0.0");
            _tempCard.Status = PlatingRules.TempKind(t);
            // 대기 중인 조는 판정하지 않지만(Stop) 투입을 막는 온도는 숫자 색으로 알린다
            _tempCard.ValueStatus = t.Online && t.TempC.HasValue && PlatingRules.TempOutOfWarnBand(t.TempC.Value) ? StatusKind.Warn : (StatusKind?)null;

            ShowTankInfo(t);
            ShowForceState(t);
        }

        private void ShowTankInfo(TankInfo t)
        {
            var plan = PlatingRules.Plan(t.Lots);
            _rackStrip.SetValue("랙", t.Rack);
            _rackStrip.SetValue("동두께 사양", t.Spec);
            _rackStrip.SetValue("판넬 수 (장)", t.Lots.Length > 0 ? t.Panels.ToString() : "");
            _condStrip.SetValue("전류 밀도 (ASD)", plan == null ? "" : PlatingRules.Fmt(plan.Spec.DensityAsd, "0.0"));
            _condStrip.SetValue("도금 시간 (분)", plan == null ? "" : plan.Spec.Minutes.ToString());
            _condStrip.SetValue("면적 (dm²)", plan == null ? "" : PlatingRules.Fmt(plan.AreaDm2, "0.00"));
            _lotGrid.Rows.Clear();
            foreach (var l in t.Lots)
                _lotGrid.Rows.Add(l.LotNo, l.ProductName, l.Panels.ToString(), PlatingRules.Fmt(l.AreaDm2, "0.00"));
        }

        private void ShowForceState(TankInfo t)
        {
            bool can = t.Online && t.Phase == TankPhase.Plating;
            _forceButton.Enabled = can;
            _forceReason.Text = can ? "" : !t.Online ? "통신 끊김" : t.Phase == TankPhase.Done ? "도금 완료 · 랙 꺼냄 대기" : "도금 중인 랙 없음";
        }

        // ---- 선택 ----
        private void OnTankGridSelection()
        {
            if (_syncing || _tankGrid.CurrentRow == null) return;
            SelectTank(_tankGrid.CurrentRow.Index + 1);
        }

        private void SelectTank(int tankNo)
        {
            _selected = tankNo;
            _syncing = true;
            SelectGridRow(tankNo);
            _syncing = false;
            ShowDetail(_source.Now);
            UpdateStartState();
        }

        // ---- 조회 · 재전송 · 강제 종료 ----
        private void OpenHistory()
        {
            using (var form = new ResultHistoryForm(_source)) form.ShowDialog(FindForm());
        }

        private void OnUnsentCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || !(_unsentGrid.Columns[e.ColumnIndex] is ApcIconColumn)) return;
            var cell = _unsentGrid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            if (!ApcIconColumn.IsEnabled(cell)) return;   // 회색 아이콘은 눌러도 아무 일 없음
            string lotNo = (string)_unsentGrid.Rows[e.RowIndex].Cells["lot"].Value;
            if (!_source.Resend(lotNo)) { ApcDialog.Warn(FindForm(), "SAP 응답 없음 · " + lotNo + " 전송 실패"); return; }
            ReloadData();
        }

        private void ForceEnd()
        {
            var t = _tanks[_selected - 1];
            if (!t.Online || t.Phase != TankPhase.Plating) return;
            using (var dlg = new ForceEndDialog(t.No, t.Rack, LotText(t), PlatingRules.RemainText(t.RemainSec), _source.IsForeman))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ForceEnd(t.No, dlg.Badge, dlg.Reason, dlg.Detail);
            }
            ReloadData();
        }
    }
}
