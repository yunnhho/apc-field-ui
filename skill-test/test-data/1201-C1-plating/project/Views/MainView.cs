using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;
using PlatingLotTracker.Domain;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 동도금 라인 Lot 투입 관리 메인 화면.
    /// 위에서 아래로: 판정판(라인 전체에서 가장 나쁜 도금조) → 투입 줄(도금조·랙·Lot 스캔 + [투입 확인] + 막힘 이유)
    /// → 왼쪽 도금조 8곳 현황 표 · SAP 미전송 띠 · 알람 이력 / 오른쪽 투입 대기 Lot 표 · 계산값 · 선택한 도금조 상세.
    /// 도금조는 현황 표 행을 눌러 고른다(상세와 투입 대상이 같은 조). 새 값은 1초마다 읽는다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int LotSlots = PlatingRules.MaxLotsPerRack;
        private static readonly Regex RackCode = new Regex(@"^RK-\d{3}$");
        private static readonly Regex LotCode = new Regex(@"^P\d{11}$");   // P + yyMM + 7자리

        private readonly IMainViewSource _source;
        private readonly Timer _tick = new Timer { Interval = 1000 };
        private readonly List<SapLot> _lots = new List<SapLot>();
        private IList<TankSnapshot> _tanks;
        private int _selected = 3;           // 처음엔 알람이 난 3조
        private string _alarmSignature = "";

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcTextBox _target = new ApcTextBox { ReadOnly = true, Width = S(80) };
        private readonly ApcScanBox _rack = new ApcScanBox { ScanOnly = true, Width = S(170), Accepts = c => c.StartsWith("RK-") };
        private readonly ApcScanBox _lot = new ApcScanBox { ScanOnly = true, Width = S(220), Accepts = c => c.StartsWith("P") };
        private readonly Label _lotCaption = Caption("Lot");
        private readonly ApcButton _confirm = Button("투입 확인", ApcButtonVariant.Primary, 130);
        private readonly Label _reason = Caption("");

        private readonly ApcGrid _tankGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false, MultiSelect = false };
        private readonly ApcGrid _lotGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcInfoStrip _chargeStrip = new ApcInfoStrip();
        private readonly ApcNoticeBar _sap = new ApcNoticeBar { Status = StatusKind.Warn };
        private Control _sapRow;
        private readonly ApcGrid _alarmGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        private readonly ApcValueCard _cCurrent = Card("전류 PV", "A");
        private readonly ApcValueCard _cVoltage = Card("전압 PV", "V");
        private readonly ApcValueCard _cTemp = Card("온도 PV", "℃");
        private readonly ApcValueCard _cTime = Card("남은 시간", "");
        private readonly ApcInfoStrip _stripLot = new ApcInfoStrip();
        private readonly ApcInfoStrip _stripCond = new ApcInfoStrip();
        private readonly ApcTrendChart _chart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly Label _toolReason = Caption("");
        private readonly ApcButton _remove = Button("랙 꺼냄", ApcButtonVariant.Normal, 110);
        private readonly ApcButton _force = Button("강제 종료", ApcButtonVariant.Danger, 130);
        private Panel _detail;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("동도금 라인 Lot 투입 관리")
        {
            _source = source;
            _tanks = _source.GetTanks();

            BuildTankGrid();
            BuildLotGrid();
            BuildAlarmGrid();
            _chargeStrip.SetItems("판넬 합계(장)", "면적(dm²)", "전류 SV(A)", "도금 시간(분)");
            _stripLot.SetItems("랙", "Lot");
            _stripCond.SetItems("동두께 사양", "도금 조건", "시작");

            var results = Button("실적 조회", ApcButtonVariant.Normal, 130);
            var clear = Button("스캔 지우기", ApcButtonVariant.Normal, 130);
            _sap.Height = S(ApcLayout.FieldHeight);
            _sapRow = Columns(_sap.Height, new Control[] { _sap });

            var left = new Panel { BackColor = Color.Transparent };
            left.Controls.Add(Titled("최근 알람 이력", _alarmGrid));
            left.Controls.Add(_sapRow);
            left.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(PlatingRules.TankCount), true),
                new Control[] { Titled("도금조 현황", _tankGrid, results) }));

            _detail = Titled("3조 상세", BuildDetail(), _toolReason, _remove, _force);
            var right = new Panel { BackColor = Color.Transparent };
            right.Controls.Add(_detail);
            right.Controls.Add(Columns(S(ApcLayout.FieldHeight), new Control[] { _chargeStrip }));
            right.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(LotSlots), true), new Control[] { Titled("투입 대기 Lot", _lotGrid, clear) }));

            // Top 도킹은 나중에 Add한 것이 위 → 왼쪽·오른쪽(Fill) 먼저, 그다음 아래 줄부터
            Body.Controls.Add(FillColumns(new Control[] { left, right }, new[] { 58f, 42f }));
            Body.Controls.Add(Row(Caption("투입 도금조"), _target, Caption("랙"), _rack, _lotCaption, _lot, _confirm, _reason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));

            _tankGrid.CurrentCell = _tankGrid.Rows[_selected - 1].Cells[0];
            Reload();

            // 이벤트는 값이 다 채워진 뒤 마지막에 연결한다
            _tankGrid.SelectionChanged += (s, e) => OnTankSelected();
            _rack.Scanned += OnRackScanned;
            _lot.Scanned += OnLotScanned;
            _confirm.Click += (s, e) => StartPlating();
            clear.Click += (s, e) => ClearScans();
            results.Click += (s, e) => { using (var form = new ResultForm(_source)) form.ShowDialog(FindForm()); };
            _remove.Click += (s, e) => RemoveRack();
            _force.Click += (s, e) => ForceEnd();
            _tick.Tick += (s, e) => Reload();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) { _rack.Attach(form); _lot.Attach(form); }   // 생성자 시점엔 폼이 없다
            _tick.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _tick.Dispose();
            base.Dispose(disposing);
        }

        // ---- 만들기 ----

        private void BuildTankGrid()
        {
            _tankGrid.Columns.Add("tank", "도금조");
            _tankGrid.Columns.Add(new ApcLampColumn { Name = "state", HeaderText = "상태" });
            _tankGrid.Columns.Add("rack", "랙");
            _tankGrid.Columns.Add("lot", "Lot No.");
            _tankGrid.Columns.Add("sv", "전류 SV(A)");
            _tankGrid.Columns.Add("pv", "전류 PV(A)");
            _tankGrid.Columns.Add("temp", "온도(℃)");
            _tankGrid.Columns.Add("remain", "남은 시간");
            foreach (DataGridViewColumn c in _tankGrid.Columns)
            {
                c.SortMode = DataGridViewColumnSortMode.NotSortable;   // 행 번호 = 도금조 번호
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
            for (int i = 0; i < PlatingRules.TankCount; i++) _tankGrid.Rows.Add();
        }

        private void BuildLotGrid()
        {
            _lotGrid.Columns.Add(new ApcLampColumn { Name = "state", HeaderText = "판정" });
            _lotGrid.Columns.Add("lot", "Lot No.");
            _lotGrid.Columns.Add("product", "제품 코드");
            _lotGrid.Columns.Add("panels", "판넬 수");
            _lotGrid.Columns.Add("spec", "동두께 사양");
            _lotGrid.Columns.Add("area", "면적(dm²)");
            foreach (DataGridViewColumn c in _lotGrid.Columns)
            {
                c.SortMode = DataGridViewColumnSortMode.NotSortable;
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            }
            for (int i = 0; i < LotSlots; i++) _lotGrid.Rows.Add();
        }

        private void BuildAlarmGrid()
        {
            _alarmGrid.Columns.Add(new ApcLampColumn { Name = "kind", HeaderText = "상태" });
            _alarmGrid.Columns.Add("time", "시각");
            _alarmGrid.Columns.Add("tank", "도금조");
            _alarmGrid.Columns.Add("text", "내용");
            _alarmGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _alarmGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;   // 긴 글만 왼쪽
        }

        private Control BuildDetail()
        {
            var panel = new Panel { BackColor = Color.Transparent };
            panel.Controls.Add(_chart);
            panel.Controls.Add(Columns(S(ApcLayout.FieldHeight), new Control[] { _stripCond }));
            panel.Controls.Add(Columns(S(ApcLayout.FieldHeight), new Control[] { _stripLot }));
            panel.Controls.Add(Columns(S(120), new Control[] { _cCurrent, _cVoltage, _cTemp, _cTime }));
            return panel;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit };
        }

        // ---- 값 읽어 화면에 ----

        private void Reload()
        {
            _tanks = _source.GetTanks();
            ShowTanks();
            ShowJudge();
            ShowDetail();
            ShowCharge();
            ShowAlarms();
            ShowUnsent();
        }

        private static string LotText(TankSnapshot t)
        {
            return t.LotNos.Length == 0 ? "" : t.LotNos.Length == 1 ? t.LotNos[0] : t.LotNos[0] + " 외 " + (t.LotNos.Length - 1) + "건";
        }

        private static void Verdict(DataGridViewCell cell, StatusKind kind)
        {
            bool bad = kind == StatusKind.Warn || kind == StatusKind.Alarm;
            cell.Style.ForeColor = bad ? ApcTheme.StatusText(kind) : Color.Empty;
            cell.Style.Font = bad ? ApcTheme.GetFont(FontStyle.Bold) : null;
        }

        private void ShowTanks()
        {
            var now = _source.Now;
            foreach (var t in _tanks)
            {
                var v = PlatingRules.Judge(t, now);
                var cells = _tankGrid.Rows[t.Number - 1].Cells;
                bool plating = t.Phase == TankPhase.Plating;
                cells[0].Value = t.Number + "조";
                cells[1].Value = new ApcLampValue(v.Status, v.Word);
                cells[2].Value = t.Rack;
                cells[3].Value = LotText(t);
                cells[4].Value = plating ? t.Sv.ToString(CultureInfo.InvariantCulture) : "";
                cells[5].Value = plating && t.Pv.HasValue ? t.Pv.Value.ToString(CultureInfo.InvariantCulture) : "";
                cells[6].Value = t.Temp.HasValue ? t.Temp.Value.ToString("0.0", CultureInfo.InvariantCulture) : "";
                cells[7].Value = plating ? PlatingRules.Mmss(t.ScheduledEnd.Value - now) : t.Phase == TankPhase.Done ? "00:00" : "";
                Verdict(cells[5], v.CurrentStatus);
                Verdict(cells[6], v.TempStatus);
            }
        }

        private static string ShortReason(string word) { return word.Substring(word.IndexOf(" · ", StringComparison.Ordinal) + 3); }

        // 라인 전체에서 가장 나쁜 도금조(선택과 무관)
        private void ShowJudge()
        {
            var now = _source.Now;
            var all = _tanks.Select(t => new { Tank = t, Verdict = PlatingRules.Judge(t, now) }).ToList();
            StatusKind worst = all.Select(a => a.Verdict.Status).Aggregate(StatusKind.Stop, PlatingRules.Worse);
            var hit = all.Where(a => a.Verdict.Status == worst).ToList();
            if (worst == StatusKind.Alarm || worst == StatusKind.Warn)
            {
                string level = worst == StatusKind.Alarm ? "알람" : "경고";
                _judge.Status = worst;
                _judge.Text = hit.Count == 1 ? hit[0].Tank.Number + "조 " + level : level + " " + hit.Count + "건";
                _judge.SubText = hit.Count == 1 ? hit[0].Verdict.Reason
                    : string.Join(" · ", hit.Take(2).Select(a => a.Tank.Number + "조 " + ShortReason(a.Verdict.Word)));
                return;
            }
            int plating = all.Count(a => a.Tank.Phase == TankPhase.Plating);
            _judge.Status = plating > 0 ? StatusKind.Run : StatusKind.Stop;
            _judge.Text = plating > 0 ? "이상 없음" : "대기";
            _judge.SubText = plating > 0 ? "도금 중 " + plating + "개 조 정상" : "도금 중인 조 없음";
        }

        private void ShowDetail()
        {
            var now = _source.Now;
            var t = _tanks[_selected - 1];
            var v = PlatingRules.Judge(t, now);
            bool plating = t.Phase == TankPhase.Plating, idle = t.Phase == TankPhase.Idle;
            _detail.Text = t.Number + "조 상세";

            _cCurrent.Value = plating && t.Pv.HasValue ? t.Pv.Value.ToString(CultureInfo.InvariantCulture) : "";
            _cCurrent.Footer = plating ? "SV " + t.Sv + " A" : "";
            _cCurrent.Status = plating ? v.CurrentStatus : StatusKind.Stop;
            _cCurrent.ShowLamp = plating;

            _cVoltage.Value = plating && t.Voltage.HasValue ? t.Voltage.Value.ToString("0.00", CultureInfo.InvariantCulture) : "";
            _cVoltage.Status = plating ? StatusKind.Run : StatusKind.Stop;

            _cTemp.Value = t.Temp.HasValue ? t.Temp.Value.ToString("0.0", CultureInfo.InvariantCulture) : "";
            _cTemp.Footer = "관리 " + PlatingRules.TempWarnLow.ToString("0.0", CultureInfo.InvariantCulture) + " ~ " + PlatingRules.TempWarnHigh.ToString("0.0", CultureInfo.InvariantCulture);
            _cTemp.Status = plating ? v.TempStatus : StatusKind.Stop;
            _cTemp.ShowLamp = plating;

            bool done = t.Phase == TankPhase.Done;
            _cTime.Title = done ? "완료 후 경과" : "남은 시간";
            _cTime.Value = plating ? PlatingRules.Mmss(t.ScheduledEnd.Value - now) : done ? PlatingRules.Mmss(PlatingRules.SinceCompleted(t, now)) : "";
            _cTime.Footer = plating ? "완료 예정 " + t.ScheduledEnd.Value.ToString("HH:mm:ss") : done ? "완료 " + t.CompletedAt.Value.ToString("HH:mm:ss") : "";
            _cTime.Status = idle ? StatusKind.Stop : v.TimeStatus;
            _cTime.ShowLamp = done;

            _stripLot.SetValue("랙", t.Rack);
            _stripLot.SetValue("Lot", string.Join(" · ", t.LotNos));
            var spec = PlatingRules.FindSpec(t.Spec);
            _stripCond.SetValue("동두께 사양", t.Spec);
            _stripCond.SetValue("도금 조건", spec == null ? "" : PlatingRules.Num(spec.DensityAsd, "0.0") + " ASD · " + spec.Minutes + "분");
            _stripCond.SetValue("시작", t.StartedAt.HasValue ? t.StartedAt.Value.ToString("HH:mm:ss") : "");

            _chart.Reference = idle ? (double?)null : t.Sv;
            _chart.UpperLimit = idle ? (double?)null : t.Sv * (1 + PlatingRules.CurrentTolerancePercent / 100.0);
            _chart.LowerLimit = idle ? (double?)null : t.Sv * (1 - PlatingRules.CurrentTolerancePercent / 100.0);
            _chart.XLabels = t.TrendLabels;
            _chart.SetValues(t.CurrentTrend);

            _remove.Enabled = done;
            _force.Enabled = plating;
            _toolReason.Text = idle ? "랙 없음" : plating ? "랙 꺼냄은 완료 후" : "완료됨 · 강제 종료 불가";
        }

        private void ShowCharge()
        {
            var tank = _tanks[_selected - 1];
            var check = PlatingRules.Check(tank, _rack.Text, _lots, _tanks);
            _target.Text = tank.Number + "조";
            _lotCaption.Text = "Lot (" + _lots.Count + "/" + LotSlots + ")";
            _confirm.Enabled = check.CanCharge;
            _reason.Text = check.BlockReason;

            for (int i = 0; i < LotSlots; i++)
            {
                var cells = _lotGrid.Rows[i].Cells;
                if (i >= _lots.Count)
                {
                    cells[0].Value = null;
                    for (int c = 1; c < cells.Count; c++) cells[c].Value = "";
                    continue;
                }
                var lot = _lots[i];
                string word = check.LotWords[i];
                cells[0].Value = new ApcLampValue(word.Length == 0 ? StatusKind.Run : StatusKind.Alarm, word.Length == 0 ? "가능" : word);
                cells[1].Value = lot.LotNo;
                cells[2].Value = lot.ProductCode;
                cells[3].Value = lot.Panels.ToString(CultureInfo.InvariantCulture);
                cells[4].Value = lot.Spec;
                cells[5].Value = PlatingRules.Num(lot.AreaDm2, "0.00");
            }

            bool any = _lots.Count > 0;
            _chargeStrip.SetValue("판넬 합계(장)", any ? check.Panels.ToString(CultureInfo.InvariantCulture) : "");
            _chargeStrip.SetValue("면적(dm²)", any ? PlatingRules.Num(check.AreaDm2, "0.00") : "");
            _chargeStrip.SetValue("전류 SV(A)", any ? check.Sv.ToString(CultureInfo.InvariantCulture) : "");
            _chargeStrip.SetValue("도금 시간(분)", any ? check.Minutes.ToString(CultureInfo.InvariantCulture) : "");
        }

        private void ShowAlarms()
        {
            var alarms = _source.GetAlarms();
            string signature = alarms.Count + "|" + (alarms.Count > 0 ? alarms[0].At.Ticks.ToString(CultureInfo.InvariantCulture) : "");
            if (signature == _alarmSignature) return;
            _alarmSignature = signature;
            _alarmGrid.Rows.Clear();
            foreach (var a in alarms) _alarmGrid.Rows.Add(a.Kind, a.At.ToString("HH:mm:ss"), a.Tank + "조", a.Text);
        }

        private void ShowUnsent()
        {
            var unsent = _source.GetUnsent();
            _sapRow.Visible = unsent.Count > 0;
            if (unsent.Count == 0) return;
            var last = unsent.OrderByDescending(u => u.FailedAt).First();
            _sap.Text = "SAP 미전송 " + unsent.Count + "건";
            _sap.Detail = last.LotNo + (unsent.Count > 1 ? " 외 " + (unsent.Count - 1) + "건" : "") + " · 마지막 실패 " + last.FailedAt.ToString("HH:mm:ss");
        }

        // ---- 조작 ----

        private void OnTankSelected()
        {
            if (_tankGrid.CurrentRow == null) return;
            _selected = _tankGrid.CurrentRow.Index + 1;
            ShowDetail();
            ShowCharge();
        }

        private void OnRackScanned(object sender, ScanEventArgs e)
        {
            if (!RackCode.IsMatch(e.Code)) { e.Accepted = false; WarnAfterScan("랙 바코드(RK-nnn) 형식이 아닙니다: " + e.Code); return; }
            ShowCharge();
        }

        private void OnLotScanned(object sender, ScanEventArgs e)
        {
            string problem = null;
            SapLot lot = null;
            if (!LotCode.IsMatch(e.Code)) problem = "Lot 바코드(P + yyMM + 7자리) 형식이 아닙니다: " + e.Code;
            else if (_lots.Any(l => l.LotNo == e.Code)) problem = "이미 스캔한 Lot입니다: " + e.Code;
            else if (_lots.Count >= LotSlots) problem = "한 랙에는 Lot " + LotSlots + "개까지 투입할 수 있습니다.";
            else if ((lot = _source.FindLot(e.Code)) == null) problem = "SAP에 없는 Lot입니다: " + e.Code;
            if (problem != null) { e.Accepted = false; WarnAfterScan(problem); return; }
            _lots.Add(lot);
            ShowCharge();
        }

        // 스캔 이벤트 처리가 끝난 뒤 경고창(스캐너 Enter가 경고창을 바로 닫지 않게)
        private void WarnAfterScan(string message)
        {
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void ClearScans()
        {
            _rack.Text = "";
            _lot.Text = "";
            _lots.Clear();
            ShowCharge();
        }

        private void StartPlating()
        {
            var tank = _tanks[_selected - 1];
            var check = PlatingRules.Check(tank, _rack.Text, _lots, _tanks);   // 버튼이 꺼져 있어도 한 번 더 확인
            if (!check.CanCharge) { ApcDialog.Warn(FindForm(), check.BlockReason); return; }
            _source.StartPlating(tank.Number, _rack.Text, _lots.ToList(), check);
            ClearScans();
            Reload();
        }

        private void RemoveRack()
        {
            var tank = _tanks[_selected - 1];
            if (tank.Phase != TankPhase.Done) return;
            if (!ApcDialog.Confirm(FindForm(), tank.Number + "조 랙 " + tank.Rack + "을 꺼냈습니까?", "꺼냄", ApcButtonVariant.Primary)) return;
            _source.RemoveRack(tank.Number);
            Reload();
        }

        private void ForceEnd()
        {
            var tank = _tanks[_selected - 1];
            if (tank.Phase != TankPhase.Plating) return;
            using (var dlg = new ForceEndDialog(tank.Number, tank.Rack, tank.LotNos, _source.FindForeman))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ForceEnd(tank.Number, dlg.BadgeId, dlg.Reason, dlg.Detail);
            }
            Reload();
        }
    }
}
