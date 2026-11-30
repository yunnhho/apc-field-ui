using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 동도금 Lot 투입 화면. 위: 라인 전체 판정판(가장 나쁜 도금조) → 투입 줄(조·랙·Lot 스캔 + [투입 확인]) →
    /// 아래: 도금조 8개 표(고르면 그 조가 투입 대상) | 선택 조 PV 카드 + 투입 Lot 표 + 도금 조건 카드.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const string LotFormatHint = "Lot 바코드 형식이 아닙니다. 예: P26110004127";
        private const int SlotCount = PlatingRules.MaxLots;

        private readonly IMainViewSource _source;
        private IList<TankInfo> _tanks;
        private TankStatus[] _status;
        private bool _loading;

        // 투입 입력 상태: 스캔한 Lot(앞에서부터), 각 Lot의 거부 이유(null = 받아들임)
        private readonly List<LotInfo> _scanned = new List<LotInfo>();
        private readonly List<string> _rejects = new List<string>();
        private readonly List<LotInfo> _accepted = new List<LotInfo>();
        private string _rack = "", _operator = "";   // 작업자 사번은 다른 사원증을 스캔할 때까지 유지

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcTextBox _tankBox = new ApcTextBox { ReadOnly = true };
        private readonly ApcScanBox _empScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _rackScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _lotScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _start = Button("투입 확인", ApcButtonVariant.Primary, 150);
        private readonly ApcButton _reset = Button("입력 지우기", ApcButtonVariant.Normal, 130);
        private readonly Label _startReason = Caption("");
        private readonly ApcGrid _tankGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false, FillRows = true };
        private readonly ApcGrid _lotGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
        private readonly ApcButton _extract = Button("랙 꺼냄 확인", ApcButtonVariant.Normal, 140);
        private readonly ApcButton _force = Button("강제 종료", ApcButtonVariant.Danger, 120);
        private readonly ApcButton _history = Button("실적 조회", ApcButtonVariant.Normal, 120);
        private readonly Label _toolReason = Caption("");
        private readonly ApcValueCard _curPv = Card("전류 PV", "A"), _voltPv = Card("전압 PV", "V"), _tempPv = Card("도금액 온도", "℃"), _left = Card("남은 시간", "");
        private readonly ApcValueCard _panels = Card("판넬 합계", "장"), _area = Card("도금 면적", "dm²"), _sv = Card("전류 SV", "A"), _minutes = Card("도금 시간", "분");
        private Panel _rightCell;

        // 샘플 입력 상태(render용): 4조 · RK-017 · 정상 Lot 1개 + 동두께가 달라 거부된 Lot 1개
        public MainView() : this(new SampleMainViewSource())
        {
            _operator = "EMP-20418"; _empScan.Text = _operator;
            _rack = "RK-017"; _rackScan.Text = _rack;
            AddLot("P26110004127", false);
            AddLot("P26110004133", false);
            ShowSelected();
        }

        public MainView(IMainViewSource source) : base("동도금 Lot 투입 관리")
        {
            _source = source;
            _tanks = source.GetTanks();

            _tankBox.Width = S(90);
            _empScan.Width = S(150);
            _rackScan.Width = S(170);
            _lotScan.Width = S(240);
            _empScan.Accepts = c => c.StartsWith("EMP-");
            _rackScan.Accepts = c => c.StartsWith("RK-");
            _lotScan.Accepts = c => c.StartsWith("P");

            BuildTankGrid();
            BuildLotGrid();
            var detail = Columns(S(120), new Control[] { _curPv, _voltPv, _tempPv, _left });
            var plan = Columns(S(120), new Control[] { _panels, _area, _sv, _minutes });
            plan.Dock = DockStyle.Bottom;
            var gap = new Panel { Dock = DockStyle.Bottom, Height = S(12) };
            var right = new Panel { Dock = DockStyle.Fill };
            right.Controls.Add(_lotGrid);   // Fill 먼저
            right.Controls.Add(gap);
            right.Controls.Add(plan);
            right.Controls.Add(detail);
            _rightCell = Titled("선택 도금조", right);

            var left = Titled("도금조 현황", _tankGrid, _toolReason, _extract, _force, _history);
            // 위 칸 높이 = 오른쪽 내용(상세 카드 줄 + 투입 표 + 간격 + 조건 카드 줄). 남는 높이는 알람 이력이 받는다.
            int cardRow = S(120) + S(12);
            int topHeight = TitledHeight(cardRow * 2 + ApcGrid.HeightForRows(SlotCount) + S(12), true);
            Body.Controls.Add(Titled("최근 알람 이력", BuildAlarmGrid(source.GetAlarms())));
            Body.Controls.Add(Columns(topHeight, new Control[] { left, _rightCell }, new[] { 50f, 50f }));
            if (source.UnsentCount > 0)
            {
                var bar = new ApcNoticeBar { Status = StatusKind.Warn, Text = "SAP 미전송 " + source.UnsentCount + "건", Detail = source.UnsentDetail };
                Body.Controls.Add(Columns(bar.Height, new Control[] { bar }));
            }
            Body.Controls.Add(Row(Caption("작업자"), _empScan, Caption("투입 조"), _tankBox, Caption("랙"), _rackScan, Caption("Lot"), _lotScan, _reset, _start, _startReason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));

            ReloadTanks(firstIdleSelected: true);

            // 이벤트는 마지막에 연결(위에서 Rows.Add·Clear가 이벤트를 일으키지 않게)
            _tankGrid.SelectionChanged += (s, e) => { if (!_loading) ShowSelected(); };
            _lotGrid.CellClick += OnLotCellClick;
            _empScan.Scanned += OnEmpScanned;
            _rackScan.Scanned += OnRackScanned;
            _lotScan.Scanned += OnLotScanned;
            _start.Click += (s, e) => StartPlating();
            _reset.Click += (s, e) => ResetInput();
            _extract.Click += (s, e) => CompleteRack();
            _force.Click += (s, e) => ForceStop();
            _history.Click += (s, e) => { using (var f = new PlatingHistoryForm(_source)) f.ShowDialog(FindForm()); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) { _empScan.Attach(form); _rackScan.Attach(form); _lotScan.Attach(form); }   // 생성자 시점엔 폼이 없다
        }

        // ---------- 표 구성 ----------

        private void BuildTankGrid()
        {
            _tankGrid.Columns.Add(new ApcLampColumn());
            _tankGrid.Columns.Add("tank", "도금조");
            _tankGrid.Columns.Add("text", "내용");
            _tankGrid.Columns.Add("rack", "랙");
            _tankGrid.Columns.Add("sv", "전류 SV(A)");
            _tankGrid.Columns.Add("pv", "전류 PV(A)");
            _tankGrid.Columns.Add("temp", "온도(℃)");
            _tankGrid.Columns.Add("left", "남은 시간");
            _tankGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _tankGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _tankGrid.Columns["tank"].Width = S(80);
            _tankGrid.Columns["rack"].Width = S(90);
            foreach (string name in new[] { "sv", "pv", "temp", "left" }) _tankGrid.Columns[name].Width = S(110);
        }

        private void BuildLotGrid()
        {
            _lotGrid.Columns.Add(new ApcLampColumn());
            _lotGrid.Columns.Add("lot", "Lot No.");
            _lotGrid.Columns.Add("qty", "판넬 수");
            _lotGrid.Columns.Add("cu", "동두께");
            _lotGrid.Columns.Add("area", "면적(dm²)");
            _lotGrid.Columns.Add("text", "내용");
            _lotGrid.Columns.Add(new ApcIconColumn { Name = "clear", HeaderText = "지우기", IconName = "icon_reset" });
            _lotGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _lotGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _lotGrid.Columns["lot"].Width = S(140);
            _lotGrid.Columns["qty"].Width = S(90);
            _lotGrid.Columns["cu"].Width = S(90);
            _lotGrid.Columns["area"].Width = S(110);
        }

        private static ApcGrid BuildAlarmGrid(IList<AlarmRecord> alarms)
        {
            var grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
            grid.Columns.Add(new ApcLampColumn());
            grid.Columns.Add("start", "발생 시각");
            grid.Columns.Add("end", "해제 시각");
            grid.Columns.Add("tank", "도금조");
            grid.Columns.Add("item", "항목");
            grid.Columns.Add("max", "최대 편차");
            foreach (DataGridViewColumn c in grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            const string timeFormat = "yyyy-MM-dd HH:mm:ss";
            foreach (var a in alarms)
            {
                var state = a.End == null ? new ApcLampValue(a.IsAlarm ? StatusKind.Alarm : StatusKind.Warn, "진행 중") : new ApcLampValue(StatusKind.Run, "해제");
                grid.Rows.Add(state, a.Start.ToString(timeFormat), a.End == null ? "" : a.End.Value.ToString(timeFormat), a.TankNo + "조", a.Item, a.MaxDeviation);
            }
            return grid;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Status = StatusKind.Stop };
        }

        // ---------- 도금조 표·판정판 ----------

        private TankInfo SelectedTank
        {
            get { return _tankGrid.CurrentRow == null ? null : _tanks[_tankGrid.CurrentRow.Index]; }
        }

        private void ReloadTanks(bool firstIdleSelected)
        {
            int keep = SelectedTank == null ? 0 : SelectedTank.TankNo;
            _tanks = _source.GetTanks();
            _status = _tanks.Select(PlatingRules.Judge).ToArray();
            _loading = true;
            _tankGrid.Rows.Clear();
            for (int i = 0; i < _tanks.Count; i++)
            {
                var t = _tanks[i];
                int row = _tankGrid.Rows.Add(_status[i].Kind, t.TankNo + "조", _status[i].Text, t.Rack, IntText(t.CurrentSv), IntText(t.CurrentPv),
                    t.TempPv.ToString("0.0", CultureInfo.InvariantCulture), LeftText(t));
                var cells = _tankGrid.Rows[row].Cells;
                if (_status[i].Reason == PlatingRules.ReasonCurrent) Emphasize(cells["pv"], StatusKind.Alarm);
                if (PlatingRules.TempReason(t.TempPv) != null) Emphasize(cells["temp"], StatusKind.Warn);
                if (_status[i].Reason == PlatingRules.ReasonOverPlate) Emphasize(cells["left"], StatusKind.Warn);
            }
            int select = keep > 0 ? keep - 1 : firstIdleSelected ? Math.Max(0, _tanks.ToList().FindIndex(t => t.Idle)) : 0;
            _tankGrid.CurrentCell = _tankGrid.Rows[select].Cells["tank"];
            _loading = false;
            ShowLine();
            ShowSelected();
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private static string IntText(double v)
        {
            return double.IsNaN(v) ? "" : Math.Round(v, MidpointRounding.AwayFromZero).ToString("#,0", CultureInfo.InvariantCulture);
        }

        private static string Mmss(int sec) { return (sec / 60).ToString("00") + ":" + (sec % 60).ToString("00"); }

        private static string LeftText(TankInfo t)
        {
            return t.Idle ? "" : t.TimerDone ? "00:00" : Mmss(Math.Max(0, t.TimerSec - t.ElapsedSec));
        }

        // 라인 전체에서 가장 나쁜 도금조(알람 > 경고). 선택과 무관.
        private void ShowLine()
        {
            var worst = _status.Any(s => s.Kind == StatusKind.Alarm) ? StatusKind.Alarm : _status.Any(s => s.Kind == StatusKind.Warn) ? StatusKind.Warn : StatusKind.Run;
            if (worst == StatusKind.Run)
            {
                _judge.Status = StatusKind.Run; _judge.Text = "정상"; _judge.SubText = _tanks.Count + "개 도금조 이상 없음";
                return;
            }
            var hit = _tanks.Where((t, i) => _status[i].Kind == worst).ToList();
            string word = worst == StatusKind.Alarm ? "알람" : "경고";
            _judge.Status = worst;
            if (hit.Count == 1)
            {
                var t = hit[0];
                _judge.Text = t.TankNo + "조 " + word;
                _judge.SubText = Detail(t, _status[t.TankNo - 1]);
            }
            else
            {
                _judge.Text = word + " " + hit.Count + "건";
                _judge.SubText = string.Join(" · ", hit.Take(3).Select(t => t.TankNo + "조").ToArray()) + (hit.Count > 3 ? " 외" : "");
            }
        }

        private static string Detail(TankInfo t, TankStatus s)
        {
            if (s.Reason == PlatingRules.ReasonCurrent)
                return "전류 편차 " + PlatingRules.DeviationPct(t.CurrentSv, t.CurrentPv).ToString("+0.0;-0.0", CultureInfo.InvariantCulture) + " % · " + t.DeviationSeconds + "초 지속";
            if (s.Reason == PlatingRules.ReasonOverPlate) return "완료 후 " + t.MinutesSinceDone + "분 경과 · 랙 꺼냄 필요";
            double limit = t.TempPv > PlatingRules.TempWarnHigh ? PlatingRules.TempWarnHigh : PlatingRules.TempWarnLow;
            return s.Reason + " · " + t.TempPv.ToString("0.0", CultureInfo.InvariantCulture) + " ℃ (" + (t.TempPv > PlatingRules.TempWarnHigh ? "상한 " : "하한 ")
                + limit.ToString("0.0", CultureInfo.InvariantCulture) + ")";
        }

        // ---------- 선택 조: 상세 카드 · 투입 표 · 도금 조건 · 버튼 ----------

        private void ShowSelected()
        {
            var t = SelectedTank;
            if (t == null) return;
            var st = _status[t.TankNo - 1];
            _rightCell.Text = t.TankNo + "조 상세 · 투입";
            _tankBox.Text = t.TankNo + "조";
            ShowDetail(t, st);
            Evaluate(t.TankNo);
            ShowLots();
            ShowPlan(t.TankNo);
            ShowButtons(t);
        }

        private void ShowDetail(TankInfo t, TankStatus st)
        {
            bool live = !t.Idle && !t.TimerDone;
            _curPv.Value = live ? IntText(t.CurrentPv) : "";
            _curPv.Footer = t.Idle ? "" : "SV " + IntText(t.CurrentSv) + " A";
            _curPv.Status = !live ? StatusKind.Stop : st.Reason == PlatingRules.ReasonCurrent ? StatusKind.Alarm : StatusKind.Run;
            _voltPv.Value = live ? t.VoltagePv.ToString("0.00", CultureInfo.InvariantCulture) : "";
            _voltPv.Status = live ? StatusKind.Run : StatusKind.Stop;
            _tempPv.Value = t.TempPv.ToString("0.0", CultureInfo.InvariantCulture);
            _tempPv.Footer = "기준 " + PlatingRules.TempWarnLow.ToString("0.0", CultureInfo.InvariantCulture) + " ~ " + PlatingRules.TempWarnHigh.ToString("0.0", CultureInfo.InvariantCulture);
            _tempPv.Status = PlatingRules.TempReason(t.TempPv) != null ? StatusKind.Warn : live || t.TimerDone ? StatusKind.Run : StatusKind.Stop;
            _left.Value = LeftText(t);
            _left.Footer = t.TimerDone ? "완료 후 " + t.MinutesSinceDone + "분 경과" : "";
            _left.Status = st.Reason == PlatingRules.ReasonOverPlate ? StatusKind.Warn : t.Idle ? StatusKind.Stop : StatusKind.Run;
        }

        // 스캔한 Lot을 앞에서부터 다시 판정한다(조를 바꾸면 C35 가능 여부 등이 달라진다).
        private void Evaluate(int tankNo)
        {
            _accepted.Clear();
            _rejects.Clear();
            foreach (var lot in _scanned)
            {
                string reason = PlatingRules.CheckLot(lot, _accepted, tankNo, _source.FindRunningTank(lot.LotNo), _source.GetSpec(lot.CuSpec));
                _rejects.Add(reason);
                if (reason == null) _accepted.Add(lot);
            }
        }

        private void ShowLots()
        {
            _lotGrid.Rows.Clear();
            for (int i = 0; i < SlotCount; i++)
            {
                if (i >= _scanned.Count) { _lotGrid.Rows.Add(null, "", "", "", "", "", null); continue; }
                var lot = _scanned[i];
                bool ok = _rejects[i] == null;
                _lotGrid.Rows.Add(ok ? StatusKind.Run : StatusKind.Alarm, lot.LotNo, lot.PanelQty, lot.CuSpec,
                    PlatingRules.Area(lot).ToString("0.00", CultureInfo.InvariantCulture),
                    ok ? lot.Matnr + " · 투입 가능" : "투입 불가 · " + _rejects[i], true);
            }
            _lotGrid.ClearSelection();
        }

        private void ShowPlan(int tankNo)
        {
            bool any = _accepted.Count > 0;
            var spec = any ? _source.GetSpec(_accepted[0].CuSpec) : null;
            double area = _accepted.Sum(l => PlatingRules.Area(l));
            _panels.Value = any ? _accepted.Sum(l => l.PanelQty).ToString() : "";
            _panels.Footer = "최대 " + PlatingRules.MaxPanels + "장";
            _area.Value = any ? area.ToString("0.00", CultureInfo.InvariantCulture) : "";
            _sv.Value = any ? PlatingRules.CurrentSv(spec, area).ToString("#,0") : "";
            _sv.Footer = "정격 " + PlatingRules.RatedCurrent(tankNo).ToString("#,0") + " A";
            _minutes.Value = any ? spec.Minutes.ToString() : "";
            _minutes.Footer = any ? "목표 " + spec.TargetUm + " µm · " + spec.CuSpec : "";
            foreach (var c in new[] { _panels, _area, _sv, _minutes }) c.Status = any ? StatusKind.Run : StatusKind.Stop;
        }

        private string InputBlock(TankInfo t)
        {
            if (!t.Idle) return t.TankNo + "조는 작업 중 · 투입 불가";
            string temp = PlatingRules.TempBlockReason(t.TempPv);
            if (temp != null) return temp + " · 투입 불가";
            if (_operator.Length == 0) return "작업자 사원증 스캔 필요";
            if (_rack.Length == 0) return "랙 스캔 필요";
            if (_scanned.Count == 0) return "Lot 스캔 필요";
            if (_rejects.Any(r => r != null)) return "투입 불가 Lot 있음 · 지운 뒤 투입";
            return "";
        }

        private void ShowButtons(TankInfo t)
        {
            string block = InputBlock(t);
            _start.Enabled = block.Length == 0;
            _startReason.Text = block;
            bool running = !t.Idle && !t.TimerDone;
            _extract.Enabled = t.TimerDone;
            _force.Enabled = running;
            _toolReason.Text = t.Idle ? t.TankNo + "조 작업 없음 · 꺼냄·강제 종료 불가"
                : running ? "꺼냄 확인은 타이머 완료 후" : "도금 완료 · 강제 종료 불가";
        }

        // ---------- 스캔 ----------

        private void WarnAfterScan(string message)
        {
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void OnEmpScanned(object sender, ScanEventArgs e)
        {
            if (!PlatingRules.IsBadge(e.Code))
            {
                e.Accepted = false;
                WarnAfterScan("사원증 바코드가 아닙니다. 예: EMP-20418");
                return;
            }
            _operator = e.Code;
            _rackScan.Focus();
            ShowSelected();
        }

        private void OnRackScanned(object sender, ScanEventArgs e)
        {
            if (!PlatingRules.IsRackBarcode(e.Code))
            {
                e.Accepted = false;
                WarnAfterScan("랙 바코드가 아닙니다. 예: RK-017");
                return;
            }
            _rack = e.Code;
            _lotScan.Focus();
            ShowSelected();
        }

        private void OnLotScanned(object sender, ScanEventArgs e)
        {
            string hard = AddLot(e.Code, true);
            if (hard != null) e.Accepted = false;
        }

        /// <summary>Lot 스캔 한 건 처리. 목록에 넣지 못하면(형식·중복·칸 초과·SAP 없음) 이유를, 넣었으면 null. 투입 불가 Lot은 표에 남기고 경고창을 띄운다.</summary>
        private string AddLot(string code, bool warn)
        {
            string fail = null;
            LotInfo lot = null;
            if (!PlatingRules.IsLotBarcode(code)) fail = LotFormatHint;
            else if (_scanned.Any(l => l.LotNo == code)) fail = "이미 스캔한 Lot입니다.";
            else if (_scanned.Count >= SlotCount) fail = "한 랙에는 최대 " + SlotCount + " Lot까지 걸 수 있습니다. 지운 뒤 다시 스캔하세요.";
            else if ((lot = _source.FindLot(code)) == null) fail = "SAP에서 " + code + " Lot 정보를 찾지 못했습니다.";
            if (fail != null)
            {
                if (warn) WarnAfterScan(fail);
                return fail;
            }
            _scanned.Add(lot);
            _lotScan.Text = code;
            ShowSelected();
            string reject = _rejects[_scanned.Count - 1];
            if (reject != null && warn)
                WarnAfterScan(code + " 투입 불가: " + reject + (reject.StartsWith("정격") || reject.StartsWith("판넬") ? ". 랙을 나눠 걸어 주세요." : "."));
            return null;
        }

        // ---------- 동작 ----------

        private void OnLotCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || !(_lotGrid.Columns[e.ColumnIndex] is ApcIconColumn)) return;
            if (!ApcIconColumn.IsEnabled(_lotGrid.Rows[e.RowIndex].Cells[e.ColumnIndex]) || e.RowIndex >= _scanned.Count) return;
            _scanned.RemoveAt(e.RowIndex);
            _lotScan.Text = _scanned.Count > 0 ? _scanned[_scanned.Count - 1].LotNo : "";
            ShowSelected();
        }

        private void ResetInput()
        {
            _scanned.Clear();
            _rack = "";
            _rackScan.Text = "";
            _lotScan.Text = "";
            ShowSelected();
            _rackScan.Focus();
        }

        private void StartPlating()
        {
            var t = SelectedTank;
            if (t == null || InputBlock(t).Length > 0) return;   // 단추가 꺼져 있어야 하지만 한 번 더 막는다
            var spec = _source.GetSpec(_accepted[0].CuSpec);
            int sv = PlatingRules.CurrentSv(spec, _accepted.Sum(l => PlatingRules.Area(l)));
            _source.StartPlating(t.TankNo, _rack, _accepted.ToArray(), sv, spec.Minutes * 60, _operator);
            _scanned.Clear();
            _rack = ""; _rackScan.Text = ""; _lotScan.Text = "";
            ReloadTanks(firstIdleSelected: false);
            _rackScan.Focus();
        }

        private void CompleteRack()
        {
            var t = SelectedTank;
            if (t == null || !t.TimerDone) return;
            _source.CompleteRack(t.TankNo);
            ReloadTanks(firstIdleSelected: false);
        }

        private void ForceStop()
        {
            var t = SelectedTank;
            if (t == null || t.Idle || t.TimerDone) return;
            string lots = t.Lots.Length == 0 ? "" : t.Lots[0].LotNo + (t.Lots.Length > 1 ? " 외 " + (t.Lots.Length - 1) + "건" : "");
            using (var dlg = new ForceStopDialog(t.TankNo, t.Rack, lots, t.ElapsedSec, t.TimerSec, _source.HasForemanAuthority))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ForceStop(t.TankNo, dlg.ForemanEmpNo, dlg.Reason);
            }
            ReloadTanks(firstIdleSelected: false);
        }
    }
}
