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
    /// 도금조 8개 현황 + 선택 조 상세 + Lot 투입 처리 + SAP 미전송 + 최근 알람 이력.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터). 투입 처리 로직은 MainView.Input.cs.
    /// </summary>
    internal sealed partial class MainView : ApcTemplateView
    {
        private const int ColState = 0, ColNo = 1, ColRack = 2, ColLot = 3, ColSv = 4, ColPv = 5, ColTemp = 6, ColRemain = 7;

        private readonly IMainViewSource _source;
        private IList<TankState> _tanks;
        private int _selected;
        private bool _syncing;
        private int _alarmCount = -1;
        private readonly Timer _timer = new Timer { Interval = 1000 };

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false, FillRows = true };
        private readonly ApcGrid _alarmGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcNoticeBar _sapBar = new ApcNoticeBar();
        private TableLayoutPanel _sapRow;

        private readonly ApcValueCard _cur = Card("전류 PV", "A");
        private readonly ApcValueCard _volt = Card("전압 PV", "V");
        private readonly ApcValueCard _temp = Card("온도 PV", "℃");
        private readonly ApcValueCard _remain = Card("남은 시간", "");
        private readonly ApcInfoStrip _detailStrip = new ApcInfoStrip();
        private readonly ApcGrid _detailLots = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
        private readonly ApcButton _forceBtn = Button("강제 종료", ApcButtonVariant.Danger, 120);
        private readonly ApcButton _rackOutBtn = Button("인출 확인", ApcButtonVariant.Normal, 120);
        private readonly Label _forceReason = Caption("");
        private Panel _detailPanel;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("도금 Lot 투입 관리")
        {
            _source = source;
            _tanks = source.GetTanks();
            BuildTankGrid();
            BuildAlarmGrid();
            BuildInputControls();
            _detailStrip.SetItems("랙", "사양", "면적 (dm²)", "시간 (분)");
            _detailLots.Columns.Add("lot", "투입 Lot No.");
            _detailLots.Columns.Add("code", "제품 코드");
            _detailLots.Columns.Add("name", "제품명");
            _detailLots.Columns.Add("panels", "판넬 수");
            foreach (DataGridViewColumn c in _detailLots.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            var lookup = Button("실적 조회", ApcButtonVariant.Normal, 120);
            lookup.Click += (s, e) => OpenLookup();
            var tanksCell = Titled("도금조 현황", _grid, lookup);

            var inputGroup = BuildInputGroup();
            int bandHeight = TitledHeight(ApcGrid.HeightForRows(PlatingRules.TankCount), true);

            _sapBar.Height = S(ApcLayout.FieldHeight);
            _sapRow = Columns(_sapBar.Height, new Control[] { _sapBar });

            var detailContent = new Panel { Dock = DockStyle.Fill };
            detailContent.Controls.Add(_detailLots);
            detailContent.Controls.Add(Row(_detailStrip));
            detailContent.Controls.Add(Columns(S(130), new Control[] { _cur, _volt, _temp, _remain }));
            // Row는 Dock=Top이라 나중에 Add한 카드 줄이 위
            _detailPanel = Titled("선택 조 상세", detailContent, _forceReason, _rackOutBtn, _forceBtn);
            var alarmCell = Titled("최근 알람 이력", _alarmGrid);

            // Fill 먼저, Top 줄은 화면 아래쪽 것부터
            Body.Controls.Add(FillColumns(new Control[] { _detailPanel, alarmCell }, new[] { 62f, 38f }));
            Body.Controls.Add(_sapRow);
            Body.Controls.Add(Columns(bandHeight, new Control[] { tanksCell, inputGroup }, new[] { 62f, 38f }));
            Body.Controls.Add(BuildInputRow());
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));

            Reload();
            SelectTank(WorstTankIndex(), true);

            // 이벤트 구독은 마지막(생성 중 Rows.Add·Clear가 이벤트를 일으킨다)
            _grid.SelectionChanged += (s, e) => { if (!_syncing && _grid.CurrentRow != null) SelectTank(_grid.CurrentRow.Index, false); };
            _tankCombo.SelectedIndexChanged += (s, e) => { if (!_syncing && _tankCombo.SelectedIndex >= 0) SelectTank(_tankCombo.SelectedIndex, false); };
            _forceBtn.Click += (s, e) => ForceStop();
            _rackOutBtn.Click += (s, e) => { _source.ConfirmRackOut(_tanks[_selected].No); Reload(); };
            _timer.Tick += (s, e) => Reload();
            WireInputEvents();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) { _rack.Attach(form); _lot.Attach(form); }   // 생성자 시점엔 폼이 없다
            _timer.Start();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            _timer.Stop();
            base.OnHandleDestroyed(e);
        }

        // ── 구성 ────────────────────────────────────────────────────
        private void BuildTankGrid()
        {
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("no", "도금조");
            _grid.Columns.Add("rack", "랙");
            _grid.Columns.Add("lot", "Lot");
            _grid.Columns.Add("sv", "전류 SV(A)");
            _grid.Columns.Add("pv", "전류 PV(A)");
            _grid.Columns.Add("temp", "온도(℃)");
            _grid.Columns.Add("remain", "남은 시간");
            foreach (DataGridViewColumn c in _grid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns[ColLot].FillWeight = 190;
            for (int i = 0; i < PlatingRules.TankCount; i++) _grid.Rows.Add();
        }

        private void BuildAlarmGrid()
        {
            _alarmGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _alarmGrid.Columns.Add("time", "시각");
            _alarmGrid.Columns.Add("tank", "도금조");
            _alarmGrid.Columns.Add("text", "내용");
            _alarmGrid.Columns[1].Width = S(110);
            _alarmGrid.Columns[2].Width = S(90);
            _alarmGrid.Columns[3].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _alarmGrid.Columns[3].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }

        // ── 갱신 ────────────────────────────────────────────────────
        private void Reload()
        {
            _tanks = _source.GetTanks();
            DateTime now = _source.Now;
            var judged = new TankJudgement[_tanks.Count];
            for (int i = 0; i < judged.Length; i++) judged[i] = PlatingRules.Judge(_tanks[i], now);
            ShowLineVerdict(judged);
            ShowTankRows(judged, now);
            ShowDetail(judged, now);
            ShowSap();
            ShowAlarms(now);
            ShowInsertState();
        }

        private void ShowTankRows(TankJudgement[] judged, DateTime now)
        {
            for (int i = 0; i < _tanks.Count; i++)
            {
                TankState t = _tanks[i];
                var cells = _grid.Rows[i].Cells;
                cells[ColState].Value = new ApcLampValue(judged[i].Kind, judged[i].Text);
                cells[ColNo].Value = t.No + "조";
                cells[ColRack].Value = t.Occupied ? t.Rack : "";
                cells[ColLot].Value = LotSummary(t);
                cells[ColSv].Value = t.Occupied ? t.SvA.ToString("#,0") : "";
                cells[ColPv].Value = t.Occupied ? t.PvA.ToString("#,0") : "";
                cells[ColTemp].Value = PlatingRules.TempText(t.TempC);
                cells[ColRemain].Value = t.Occupied ? PlatingRules.RemainingText(t.EndsAt - now) : "";
                Mark(cells[ColPv], judged[i].Reason == "전류 이탈" ? (StatusKind?)StatusKind.Alarm : null);
                Mark(cells[ColTemp], PlatingRules.TempWarnDetail(t.TempC) != null ? (StatusKind?)StatusKind.Warn : null);
            }
        }

        private static void Mark(DataGridViewCell cell, StatusKind? kind)
        {
            if (kind == null) { cell.Style.ForeColor = Color.Empty; cell.Style.Font = null; return; }
            cell.Style.ForeColor = ApcTheme.StatusText(kind.Value);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private static string LotSummary(TankState t)
        {
            if (t.Lots.Length == 0) return "";
            return t.Lots.Length == 1 ? t.Lots[0].LotNo : t.Lots[0].LotNo + " 외 " + (t.Lots.Length - 1);
        }

        /// <summary>판정판은 라인 전체의 가장 나쁜 조를 말한다(선택 조와 무관).</summary>
        private void ShowLineVerdict(TankJudgement[] judged)
        {
            var alarms = TanksOfKind(judged, StatusKind.Alarm);
            var warns = TanksOfKind(judged, StatusKind.Warn);
            var worst = alarms.Count > 0 ? alarms : warns;
            if (worst.Count > 0)
            {
                _judge.Status = alarms.Count > 0 ? StatusKind.Alarm : StatusKind.Warn;
                string kindWord = alarms.Count > 0 ? "알람" : "경고";
                int first = worst[0];
                _judge.Text = worst.Count == 1 ? _tanks[first].No + "조 " + judged[first].Reason : kindWord + " " + worst.Count + "건";
                _judge.SubText = worst.Count == 1 ? judged[first].Detail : NameList(worst, judged);
                return;
            }
            var waiting = new List<int>();
            int plating = 0, idle = 0;
            for (int i = 0; i < judged.Length; i++)
            {
                if (!_tanks[i].Occupied) idle++;
                else if (judged[i].Process == "인출 대기") waiting.Add(i);
                else plating++;
            }
            _judge.Status = StatusKind.Run;
            _judge.Text = waiting.Count == 0 ? "정상 가동" : waiting.Count == 1 ? _tanks[waiting[0]].No + "조 인출 대기" : "인출 대기 " + waiting.Count + "건";
            _judge.SubText = "도금 중 " + plating + "조 · 대기 " + idle + "조";
        }

        private static List<int> TanksOfKind(TankJudgement[] judged, StatusKind kind)
        {
            var list = new List<int>();
            for (int i = 0; i < judged.Length; i++) if (judged[i].Kind == kind) list.Add(i);
            return list;
        }

        private string NameList(List<int> idx, TankJudgement[] judged)
        {
            string text = _tanks[idx[0]].No + "조 " + judged[idx[0]].Reason + " · " + _tanks[idx[1]].No + "조 " + judged[idx[1]].Reason;
            return idx.Count > 2 ? text + " 외 " + (idx.Count - 2) + "건" : text;
        }

        private int WorstTankIndex()
        {
            int best = 0, bestRank = -1;
            for (int i = 0; i < _tanks.Count; i++)
            {
                int rank = Rank(PlatingRules.Judge(_tanks[i], _source.Now).Kind);
                if (rank > bestRank) { best = i; bestRank = rank; }
            }
            return best;
        }

        private static int Rank(StatusKind k)
        {
            return k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : k == StatusKind.Run ? 1 : 0;
        }

        private void ShowDetail(TankJudgement[] judged, DateTime now)
        {
            TankState t = _tanks[_selected];
            TankJudgement j = judged[_selected];
            _detailPanel.Text = t.No + "조 상세";
            double asd = 0; int minutes;
            if (t.Occupied) PlatingRules.TryCondition(t.Spec, out asd, out minutes);

            _cur.Value = t.Occupied ? t.PvA.ToString("#,0") : "";
            _cur.Footer = t.Occupied ? "SV " + t.SvA.ToString("#,0") + " A · " + PlatingRules.F1(asd) + " ASD" : "";
            _cur.Status = !t.Occupied ? StatusKind.Stop : j.Reason == "전류 이탈" ? StatusKind.Alarm : StatusKind.Run;
            _volt.Value = t.Occupied ? t.VoltageV.ToString("0.00") : "";
            _volt.Status = t.Occupied ? StatusKind.Run : StatusKind.Stop;
            _temp.Value = PlatingRules.TempText(t.TempC);
            _temp.Footer = "기준 " + PlatingRules.F1(PlatingRules.TempWarnLow) + " ~ " + PlatingRules.F1(PlatingRules.TempWarnHigh) + " ℃";
            _temp.Status = PlatingRules.TempWarnDetail(t.TempC) != null ? StatusKind.Warn : StatusKind.Run;
            _remain.Value = t.Occupied ? PlatingRules.RemainingText(t.EndsAt - now) : "";
            _remain.Footer = t.Occupied ? "완료 " + t.EndsAt.ToString("HH:mm:ss") : "";
            _remain.Status = !t.Occupied ? StatusKind.Stop : j.Reason == "과도금 경고" ? StatusKind.Warn : StatusKind.Run;

            _detailStrip.SetValue("랙", t.Occupied ? t.Rack : "");
            ShowDetailLots(t);
            _detailStrip.SetValue("사양", t.Spec);
            _detailStrip.SetValue("면적 (dm²)", t.Occupied ? PlatingRules.AreaDm2(t.Lots).ToString("0.00") : "");
            _detailStrip.SetValue("시간 (분)", t.Occupied ? t.DurationMin.ToString() : "");
            _detailStrip.Width = Math.Max(_detailStrip.PreferredWidth, 1);

            bool plating = t.Occupied && now < t.EndsAt;
            bool waiting = t.Occupied && !plating;
            _forceBtn.Enabled = plating;
            _rackOutBtn.Enabled = waiting;
            _forceReason.Text = !t.Occupied ? "빈 조 · 인출할 랙 없음" : plating ? "도금 중 · 인출 확인은 완료 후" : "도금 완료 · 강제 종료 불가";
        }

        private void ShowDetailLots(TankState t)
        {
            _detailLots.Rows.Clear();
            foreach (var l in t.Lots) _detailLots.Rows.Add(l.LotNo, l.ProductCode, l.ProductName, l.Panels);
        }

        private static string LotList(TankState t)
        {
            var parts = new string[t.Lots.Length];
            for (int i = 0; i < parts.Length; i++) parts[i] = t.Lots[i].LotNo;
            return string.Join(" · ", parts);
        }

        private void ShowSap()
        {
            var unsent = _source.GetUnsent();
            _sapRow.Visible = unsent.Count > 0;
            if (unsent.Count == 0) return;
            UnsentRecord u = unsent[0];
            _sapBar.Status = StatusKind.Warn;
            _sapBar.Text = "SAP 미전송 " + unsent.Count + "건";
            _sapBar.Detail = u.LotNo + " (" + u.TankNo + "조 완료 " + u.DoneAt.ToString("HH:mm:ss") + ")" + (unsent.Count > 1 ? " 외 " + (unsent.Count - 1) + "건" : "");
        }

        private void ShowAlarms(DateTime now)
        {
            var alarms = _source.GetAlarms();
            if (alarms.Count == _alarmCount) return;
            _alarmCount = alarms.Count;
            _alarmGrid.Rows.Clear();
            foreach (var a in alarms)
            {
                string time = a.Time.Date == now.Date ? a.Time.ToString("HH:mm:ss") : a.Time.ToString("yyyy-MM-dd HH:mm:ss");
                _alarmGrid.Rows.Add(new ApcLampValue(a.Kind, a.Word), time, a.TankNo + "조", a.Text);
            }
        }

        private void SelectTank(int index, bool force)
        {
            if (index < 0 || index >= _tanks.Count || (index == _selected && !force)) return;
            _selected = index;
            _syncing = true;
            _tankCombo.SelectedIndex = index;
            _grid.ClearSelection();
            _grid.Rows[index].Selected = true;
            _grid.CurrentCell = _grid.Rows[index].Cells[ColNo];
            _syncing = false;
            Reload();
        }

        private void OpenLookup()
        {
            using (var form = new ResultLookupForm(_source)) form.ShowDialog(FindForm());
        }

        private void ForceStop()
        {
            TankState t = _tanks[_selected];
            using (var dlg = new ForceStopDialog(t.No, t.Rack, LotList(t), PlatingRules.RemainingText(t.EndsAt - _source.Now), _source.IsForeman))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ForceStop(t.No, dlg.Badge, dlg.Reason, dlg.Note);
            }
            Reload();
        }
    }
}
