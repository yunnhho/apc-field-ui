using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// PTP 포장 실적 메인 화면: 판정판 + 수량 카드 → 스캔·마감 줄 → 지시 정보 → 불량 현황·입력 → 시간대별 실적.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터). 값이 바뀌면 Reload()를 부른다(실제 연결에서는 타이머가 부른다).
    /// 템플릿: JudgeView(판정판·카드 줄·스캔 줄) + DefectView(불량 입력) + ProductionView(마감).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        // 요구사항서 6장: 기계 속도 정상 240, 80 % 미만이 10분 이상이면 경고.
        private const int SpeedNormal = 240, SlowPercentOfNormal = 80, SlowMinutesWarn = 10;
        private const int MinDefectQty = -9999, MaxDefectQty = 9999;
        private const string WorkOrderPrefix = "WO-", BadgePrefix = "EMP-";
        private static readonly Regex WorkOrderFormat = new Regex(@"^WO-\d{6}-\d{3}$");

        private readonly IMainViewSource _source;
        private OrderInfo _pending;   // 지시는 받았고 작업자 사원증을 기다리는 중

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _rate = Card("불량률", "%");
        private readonly ApcValueCard _good = Card("양품 (블리스터)", "");
        private readonly ApcValueCard _achieve = Card("달성률", "%");
        private readonly ApcValueCard _speed = Card("기계 속도 (블리스터/분)", "");

        private readonly ApcScanBox _orderScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _badgeScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Primary);
        private readonly Label _closeReason = Caption("");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.Fill };

        private readonly ApcGrid _defectGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcComboBox _type = new ApcComboBox();
        private readonly ApcNumericBox _qty = new ApcNumericBox { Minimum = MinDefectQty, Maximum = MaxDefectQty, Value = 0 };
        private readonly ApcTextBox _reason = new ApcTextBox();
        private readonly ApcButton _addDefect = Button("불량 입력", ApcButtonVariant.Normal);
        private readonly Label _addReason = Caption("");
        private Panel _defectTitled, _hourTitled;
        private readonly List<DefectType> _manualTypes = new List<DefectType>();

        private readonly ApcGrid _hourGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("PTP 포장 실적 · PKG-03")
        {
            _source = source;

            foreach (DefectType t in DefectType.All) if (!t.IsAuto) { _manualTypes.Add(t); _type.Items.Add(t.Label); }
            _type.SelectedIndex = 0;
            _type.Width = S(190);
            _qty.Width = S(130);
            _qty.Clear();   // 측정·입력값은 빈 칸에서 시작
            _reason.Width = S(300);
            _orderScan.Width = S(260);
            _badgeScan.Width = S(200);
            _orderScan.Accepts = c => c.StartsWith(WorkOrderPrefix, StringComparison.OrdinalIgnoreCase);
            _badgeScan.Accepts = c => c.StartsWith(BadgePrefix, StringComparison.OrdinalIgnoreCase);

            _strip.SetItems("작업 지시", "제품", "배치", "작업자");

            BuildDefectGrid();
            BuildHourGrid();

            var defectInput = new Panel { Dock = DockStyle.Fill };
            AddTop(defectInput, Row(_addDefect, _addReason));
            AddTop(defectInput, Row(Caption("정정 사유"), _reason));
            AddTop(defectInput, Row(Caption("유형"), _type, Caption("수량"), _qty));

            // Fill 먼저, Top 줄은 화면 아래쪽 것부터
            _hourTitled = Titled("시간대별 실적", _hourGrid);
            _defectTitled = Titled("불량 현황", _defectGrid);
            Body.Controls.Add(_hourTitled);
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(DefectType.All.Length)),
                new Control[] { _defectTitled, Titled("불량 입력", defectInput) }, new[] { 58f, 42f }));
            Body.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));
            Body.Controls.Add(Row(Caption("작업 지시"), _orderScan, Caption("작업자"), _badgeScan, _close, _closeReason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _rate, _good, _achieve, _speed },
                new[] { 32f, 16f, 20f, 16f, 16f }));

            Reload();

            // 이벤트는 모든 컨트롤을 만든 뒤에 연결한다.
            _orderScan.Scanned += OnOrderScanned;
            _badgeScan.Scanned += OnBadgeScanned;
            _close.Click += (s, e) => CloseWork();
            _addDefect.Click += (s, e) => AddDefect();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            _orderScan.Attach(form);
            _badgeScan.Attach(form);
        }

        // ---- 화면 구성 ----

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }

        private static void AddTop(Panel host, FlowLayoutPanel row)
        {
            row.Dock = DockStyle.Top;
            host.Controls.Add(row);   // 나중에 Add한 것이 위
        }

        private void BuildDefectGrid()
        {
            _defectGrid.Columns.Add("code", "코드");
            _defectGrid.Columns.Add("type", "유형");
            _defectGrid.Columns.Add("source", "입력 구분");
            _defectGrid.Columns.Add("qty", "수량(블리스터)");
            foreach (DataGridViewColumn c in _defectGrid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (DefectType t in DefectType.All) _defectGrid.Rows.Add(t.Code, t.Name, t.IsAuto ? "비전 자동" : "작업자 입력", "");
        }

        private void BuildHourGrid()
        {
            _hourGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _hourGrid.Columns.Add("band", "시간대");
            _hourGrid.Columns.Add("good", "양품(블리스터)");
            _hourGrid.Columns.Add("defect", "불량(블리스터)");
            _hourGrid.Columns.Add("rate", "불량률(%)");
            _hourGrid.Columns.Add("cum", "누계 양품(블리스터)");
            foreach (DataGridViewColumn c in _hourGrid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        // ---- 화면 갱신 ----

        /// <summary>데이터 소스를 다시 읽어 화면을 그린다.</summary>
        public void Reload()
        {
            WorkSnapshot s = _source.Read();
            OrderInfo order = s.Order ?? _pending;
            ShowOrder(order, s);
            ShowCards(s);
            ShowJudge(s);
            ShowDefects(s);
            ShowHours(s);
            ShowGates(s);
            ShowSource(s);
        }

        /// <summary>통신이 끊긴 동안 표는 마지막 수신값이다 — 제목에 출처를 밝히고 램프는 판정하지 않는다(Stop).</summary>
        private void ShowSource(WorkSnapshot s)
        {
            string note = s.PlcOnline || s.LastReceivedAt == null ? "" : " · 직전 수신값 " + s.LastReceivedAt.Value.ToString("HH:mm:ss");
            _hourTitled.Text = "시간대별 실적" + note;
            _defectTitled.Text = "불량 현황" + note;
        }

        private void ShowOrder(OrderInfo order, WorkSnapshot s)
        {
            _strip.SetValue("작업 지시", order == null ? "" : order.WorkOrder);
            _strip.SetValue("제품", order == null ? "" : order.ProductName);
            _strip.SetValue("배치", order == null ? "" : order.Batch);
            _strip.SetValue("작업자", s.Order == null ? "" : s.Worker);
            _orderScan.Text = order == null ? "" : order.WorkOrder;
            _badgeScan.Text = s.Order == null ? "" : s.Worker;
        }

        private static bool IsSlow(Counter c)
        {
            return c.Running && c.SlowMinutes >= SlowMinutesWarn && c.SpeedPerMinute * 100 < SpeedNormal * SlowPercentOfNormal;
        }

        private void ShowCards(WorkSnapshot s)
        {
            Counter c = s.Counter;
            if (c == null)
            {
                foreach (ApcValueCard card in new[] { _rate, _good, _achieve, _speed })
                {
                    card.Value = ""; card.Footer = ""; card.Status = StatusKind.Stop; card.ValueStatus = null;
                }
                return;
            }
            int punched = c.TotalPunched, defects = s.DefectTotal, goodBlisters = punched - defects;
            bool over = RateRule.IsOver(defects, punched);
            _rate.Value = RateRule.Text(defects, punched);
            _rate.Footer = "불량 " + N(defects) + " · 펀칭 " + N(punched);
            _rate.Status = over ? StatusKind.Warn : StatusKind.Run;

            int tablets = goodBlisters * s.Order.TabletsPerBlister;
            _good.Value = N(goodBlisters);
            _good.Footer = N(tablets) + " 정";
            _good.Status = StatusKind.Run;

            _achieve.Value = (100.0 * tablets / s.Order.TargetTablets).ToString("0.0", CultureInfo.InvariantCulture);
            _achieve.Footer = "목표 " + N(s.Order.TargetTablets) + " 정";
            _achieve.Status = StatusKind.Run;

            _speed.Value = N(c.SpeedPerMinute);
            bool slow = IsSlow(c);
            _speed.Footer = !c.Running ? "정지 · 정상 " + SpeedNormal
                          : slow ? "운전 중 · " + c.SlowMinutes + "분째 저하" : "운전 중 · 정상 " + SpeedNormal;
            _speed.Status = !c.Running ? StatusKind.Stop : slow ? StatusKind.Warn : StatusKind.Run;
        }

        private void ShowJudge(WorkSnapshot s)
        {
            Counter c = s.Counter;
            if (!s.PlcOnline || !s.SapOnline)
            {
                Judge(StatusKind.Stop, "통신 끊김",
                    !s.PlcOnline && !s.SapOnline ? "PLC · SAP 응답 없음"
                    : !s.PlcOnline ? "PLC 응답 없음 · 수량 갱신 중단" : "SAP 응답 없음 · 지시 조회 불가");
            }
            else if (s.Order == null && _pending == null) Judge(StatusKind.Stop, "작업 대기", "작업 지시 바코드를 스캔하세요");
            else if (s.Order == null) Judge(StatusKind.Stop, "시작 대기", _pending.WorkOrder + " · 작업자 사원증을 스캔하세요");
            else if (c == null) Judge(StatusKind.Stop, "수신 대기", "포장기 카운터 값을 기다리는 중");
            else if (RateRule.IsOver(s.DefectTotal, c.TotalPunched))
                Judge(StatusKind.Warn, "불량률 초과",
                    "불량률 " + RateRule.Text(s.DefectTotal, c.TotalPunched) + " % (한도 " + RateRule.LimitPercent.ToString("0.0", CultureInfo.InvariantCulture) + ") · 마감 시 QA 승인 필요");
            else if (!c.Running) Judge(StatusKind.Stop, "포장기 정지", "정지 상태 · 실적을 마감할 수 있습니다");
            else if (IsSlow(c)) Judge(StatusKind.Warn, "속도 저하", N(c.SpeedPerMinute) + " 블리스터/분 (정상 " + SpeedNormal + ") · " + c.SlowMinutes + "분째");
            else Judge(StatusKind.Run, "정상 생산",
                    "불량률 " + RateRule.Text(s.DefectTotal, c.TotalPunched) + " % (한도 " + RateRule.LimitPercent.ToString("0.0", CultureInfo.InvariantCulture) + ")");
        }

        private void Judge(StatusKind status, string text, string sub)
        {
            _judge.Status = status; _judge.Text = text; _judge.SubText = sub;
        }

        private void ShowDefects(WorkSnapshot s)
        {
            for (int i = 0; i < DefectType.All.Length; i++)
            {
                DefectType t = DefectType.All[i];
                string text = "";
                if (t.IsAuto) { if (s.Counter != null) text = N(s.Counter.VisionRejects); }
                else if (s.Order != null) text = N(s.ManualDefects[i]);
                _defectGrid.Rows[i].Cells[3].Value = text;
            }
        }

        private void ShowHours(WorkSnapshot s)
        {
            _hourGrid.Rows.Clear();
            int cumulative = 0;
            var cumulatives = new int[s.Hours.Count];
            for (int i = s.Hours.Count - 1; i >= 0; i--) { cumulative += s.Hours[i].Good; cumulatives[i] = cumulative; }
            for (int i = 0; i < s.Hours.Count; i++)
            {
                HourRow h = s.Hours[i];
                bool over = RateRule.IsOver(h.Defect, h.Punched);
                string word = over && h.EmptyPocket > 0 ? "불량률 초과 · 포켓 빈칸 " + h.EmptyPocket + "건"
                            : over ? "불량률 초과"
                            : h.EmptyPocket > 0 ? "포켓 빈칸 " + h.EmptyPocket + "건" : "정상";
                var lamp = new ApcLampValue(!s.PlcOnline ? StatusKind.Stop : over || h.EmptyPocket > 0 ? StatusKind.Warn : StatusKind.Run, word);
                int row = _hourGrid.Rows.Add(lamp, h.Band, N(h.Good), N(h.Defect), RateRule.Text(h.Defect, h.Punched), N(cumulatives[i]));
                if (h.EmptyPocket > 0) Emphasize(_hourGrid.Rows[row].Cells[3]);
                if (over) Emphasize(_hourGrid.Rows[row].Cells[4]);
            }
        }

        private static void Emphasize(DataGridViewCell cell)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }

        /// <summary>막힌 동작은 비활성 + 이유를 버튼 옆 글로 보인다.</summary>
        private void ShowGates(WorkSnapshot s)
        {
            Counter c = s.Counter;
            string closeBlock = s.Order == null ? (_pending == null ? "진행 중 지시 없음" : "작업 시작 전 · 마감 불가")
                : !s.PlcOnline ? "PLC 통신 끊김 · 마감 불가"
                : c == null ? "카운터 값 수신 전 · 마감 불가"
                : c.Running ? "포장기 운전 중 · 정지 후 마감" : "";
            _close.Enabled = closeBlock.Length == 0;
            _closeReason.Text = closeBlock;

            string addBlock = s.Order != null ? "" : _pending == null ? "작업 지시 스캔 전 · 입력 불가" : "작업자 사원증 스캔 전 · 입력 불가";
            _addDefect.Enabled = addBlock.Length == 0;
            _addReason.Text = addBlock;
        }

        // ---- 스캔 ----

        /// <summary>스캔 처리(깜빡임)가 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void OnOrderScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            WorkSnapshot s = _source.Read();
            OrderInfo order = null;
            string problem = null;
            if (!WorkOrderFormat.IsMatch(code)) problem = "작업 지시 바코드가 아닙니다: " + code;
            else if (s.Order != null) problem = "진행 중인 작업 지시가 있습니다 · 먼저 실적을 마감하세요";
            else if (!s.SapOnline) problem = "SAP 응답 없음 · 작업 지시를 조회할 수 없습니다";
            else
            {
                order = _source.FindOrder(code);
                if (order == null) problem = "SAP에 없는 작업 지시: " + code;
                else if (!order.IsReleased) problem = "출고되지 않은 작업 지시입니다 · 상태 " + order.Status;
            }
            e.Accepted = problem == null;
            if (problem != null) { WarnAfterScan(problem); return; }
            _pending = order;
            Reload();
            _badgeScan.Focus();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            WorkSnapshot s = _source.Read();
            string problem = null;
            if (!code.StartsWith(BadgePrefix, StringComparison.OrdinalIgnoreCase)) problem = "사원증 바코드가 아닙니다: " + code;
            else if (s.Order == null && _pending == null) problem = "작업 지시를 먼저 스캔하세요";
            else if (s.Order == null && !s.PlcOnline) problem = "PLC 통신 끊김 · 작업을 시작할 수 없습니다";
            e.Accepted = problem == null;
            if (problem != null) { WarnAfterScan(problem); return; }

            if (s.Order == null)
            {
                _source.StartWork(_pending, code);
                _pending = null;
                Reload();
            }
            else if (code != s.Worker) BeginInvoke((MethodInvoker)(() => ChangeWorker(code)));
        }

        private void ChangeWorker(string badge)
        {
            if (ApcDialog.Confirm(FindForm(), "작업자를 " + badge + " 로 바꿀까요?", "변경", ApcButtonVariant.Primary))
                _source.ChangeWorker(badge);
            Reload();
        }

        // ---- 동작 ----

        private void AddDefect()
        {
            _qty.Commit();
            if (!_qty.HasValue) { Reject("수량 입력 필요", _qty); return; }
            int qty = (int)_qty.Value;
            if (qty == 0) { Reject("수량 0은 입력할 수 없습니다.", _qty); return; }
            DefectType type = _manualTypes[_type.SelectedIndex];
            if (qty < 0)
            {
                if (_reason.Text.Trim().Length == 0) { Reject("정정(음수 수량)은 사유를 입력해야 합니다.", _reason); return; }
                int entered = _source.Read().ManualDefects[Array.IndexOf(DefectType.All, type)];
                if (entered + qty < 0) { Reject("정정 수량이 입력된 " + type.Name + " " + N(entered) + "개보다 큽니다.", _qty); return; }
            }
            string sign = qty > 0 ? "+" : "";
            if (!ApcDialog.Confirm(FindForm(), type.Label + " " + sign + N(qty) + " 블리스터를 입력할까요? 입력한 기록은 수정할 수 없습니다.")) return;
            _source.AddDefect(type, qty, _reason.Text.Trim());
            _qty.Clear();
            _reason.Clear();
            Reload();
        }

        private void Reject(string message, Control focus)
        {
            ApcDialog.Warn(FindForm(), message);
            focus.Focus();
        }

        private void CloseWork()
        {
            CloseSummary summary = _source.GetCloseSummary();
            if (summary == null) return;
            using (var dlg = new CloseDialog(summary))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                CloseResult result = _source.Close(dlg.WorkerBadge, dlg.QaBadge);
                Reload();
                if (result.Sent) ApcDialog.Alert(FindForm(), "실적을 마감하고 SAP에 전송했습니다.");
                else ApcDialog.Warn(FindForm(), "SAP 전송에 실패했습니다. 3회 재시도 후 미전송으로 남겼습니다.");
            }
        }

        private static string N(int value)
        {
            return value.ToString("#,0", CultureInfo.InvariantCulture);
        }
    }
}
