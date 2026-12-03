using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// PTP 포장 실적 화면: 판정판(불량률 경고·상태) + 카드 3 → 스캔 줄 + [실적 마감] → 현재 작업 → 불량 입력 / 유형별 누계 → 시간대별 실적.
    /// 흐름: 작업 지시 스캔 → 작업자 사원증 스캔(작업 시작) → 생산(카운터 자동) · 불량 입력 → 정지 후 [실적 마감].
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int DefectRows = 4;
        private const int MaxDefectQty = 9999;
        private static readonly string[] ManualCodes = { DefectTypes.Sealing, DefectTypes.Printing, DefectTypes.FoilTear };
        private static readonly string[] ManualNames = { "실링 불량", "인쇄 불량", "호일 찢김" };

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _achievement = Card("달성률", "%");
        private readonly ApcValueCard _rate = Card("불량률", "%");
        private readonly ApcValueCard _speed = Card("기계 속도", "블리스터/분");
        private readonly Label _prompt = Caption("작업 지시");
        private readonly ApcScanBox _scan = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Primary);
        private readonly Label _closeReason = Caption("");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.None };
        private readonly ApcComboBox _type = new ApcComboBox();
        private readonly ApcNumericBox _qty = new ApcNumericBox { Minimum = -MaxDefectQty, Maximum = MaxDefectQty, DecimalPlaces = 0, Increment = 1 };
        private readonly ApcTextBox _reason = new ApcTextBox();
        private readonly ApcScanBox _supervisor = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _addDefect = Button("불량 입력", ApcButtonVariant.Normal);
        private readonly Label _addReason = Caption("");
        private readonly ApcGrid _defectGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcGrid _slotGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        private JobInfo _job;
        private OrderInfo _pending;   // 작업 지시를 스캔했고 작업자 사원증을 기다리는 중
        private DefectCount[] _defects = new DefectCount[0];

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("PTP 포장 실적 관리")
        {
            _source = source;
            _scan.Width = S(300);
            _type.Width = S(180);
            _type.Items.AddRange(ManualNames);
            _qty.Width = S(130);
            _reason.Width = S(300);
            _supervisor.Width = S(200);
            _scan.Accepts = c => !SupervisorWanted(c);
            _supervisor.Accepts = SupervisorWanted;
            _supervisor.Scanned += OnSupervisorScanned;
            _judge.Margin = new Padding(0, 0, S(12), 0);

            BuildDefectGrid();
            BuildSlotGrid();
            _strip.SetItems("작업 지시", "제품", "배치 번호", "목표(정)", "작업자", "시작");

            var input = new Panel { BackColor = Color.Transparent };
            input.Controls.Add(Row(_addDefect, _addReason));
            input.Controls.Add(Row(Caption("사유 (정정 시 필수)"), _reason, Caption("반장 사원증"), _supervisor));
            input.Controls.Add(Row(Caption("유형"), _type, Caption("수량 (블리스터, 정정은 음수)"), _qty));

            // Top 도킹은 나중에 Add한 것이 위 → 시간대 표(Fill) 먼저, 판정판 줄이 맨 위
            Body.Controls.Add(Titled("시간대별 실적", _slotGrid));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(DefectRows)),
                new Control[] { Titled("불량 입력", input), Titled("불량 유형별 누계", _defectGrid) }, new[] { 58f, 42f }));
            Body.Controls.Add(Row(_strip));
            Body.Controls.Add(Row(_prompt, _scan, _close, _closeReason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _achievement, _rate, _speed }, new[] { 46f, 18f, 18f, 18f }));

            _qty.Clear();
            _type.SelectedIndex = -1;
            Reload();

            // 이벤트는 마지막에(Clear·Rows.Add가 이벤트를 일으킨다)
            _scan.Scanned += OnScanned;
            _close.Click += (s, e) => CloseJob();
            _addDefect.Click += (s, e) => AddDefect();
            _type.SelectedIndexChanged += (s, e) => UpdateDefectInput();
            _qty.ValueChanged += (s, e) => UpdateDefectInput();
            _reason.TextChanged += (s, e) => UpdateDefectInput();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) { _scan.Attach(form); _supervisor.Attach(form); }
        }

        // ---------- 표 ----------

        private void BuildDefectGrid()
        {
            _defectGrid.Columns.Add("code", "코드");
            _defectGrid.Columns.Add("name", "유형");
            _defectGrid.Columns.Add("source", "입력");
            _defectGrid.Columns.Add("qty", "수량(블리스터)");
            foreach (DataGridViewColumn c in _defectGrid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void BuildSlotGrid()
        {
            _slotGrid.Columns.Add(new ApcLampColumn());
            _slotGrid.Columns.Add("slot", "시간대");
            _slotGrid.Columns.Add("good", "양품(블리스터)");
            _slotGrid.Columns.Add("defect", "불량(블리스터)");
            _slotGrid.Columns.Add("rate", "불량률(%)");
            _slotGrid.Columns.Add("cum", "누계 양품(블리스터)");
            _slotGrid.Columns.Add("note", "내용");
            foreach (DataGridViewColumn c in _slotGrid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        // ---------- 화면 갱신 ----------

        private void Reload()
        {
            _job = _source.GetJob();
            var counter = _source.GetCounter();
            var slots = _source.GetSlots();
            _defects = _source.GetDefects();

            int defectSum = _defects.Sum(d => d.Qty);
            bool over = ProductionStats.RateOver(defectSum, counter.TotalPunch);

            ShowDefects();
            ShowSlots(slots);
            ShowJob();
            ShowCards(counter, defectSum, over);
            ShowJudge(counter, slots, over);
            ShowControls(counter);
        }

        private void ShowDefects()
        {
            _defectGrid.Rows.Clear();
            foreach (var d in _defects) _defectGrid.Rows.Add(d.Code, d.Name, d.IsAuto ? "비전 자동" : "작업자", ProductionStats.Qty(d.Qty));
        }

        private void ShowSlots(SlotInfo[] slots)
        {
            _slotGrid.Rows.Clear();
            int cumulative = 0;
            foreach (var s in slots)
            {
                cumulative += s.Good;
                bool pocket = s.PocketBlank > 0;
                var notes = new List<string>();
                if (pocket) notes.Add("포켓 빈칸 " + s.PocketBlank + "건");
                int i = _slotGrid.Rows.Add(pocket ? StatusKind.Warn : StatusKind.Run, s.Label, ProductionStats.Qty(s.Good), ProductionStats.Qty(s.Defects),
                    ProductionStats.Pct(ProductionStats.RatePct(s.Defects, s.Punch)), ProductionStats.Qty(cumulative), notes.Count == 0 ? "정상" : string.Join(" · ", notes));
                var row = _slotGrid.Rows[i];
                if (pocket) Emphasize(row.Cells[6]);   // 포켓 빈칸이 있는 시간대 강조(이물·결품 추적)
            }
        }

        private static void Emphasize(DataGridViewCell cell)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void ShowJob()
        {
            var o = _job != null ? _job.Order : null;
            _strip.SetValue("작업 지시", o != null ? o.WorkOrder : "");
            _strip.SetValue("제품", o != null ? o.MaterialCode + " " + o.ProductName : "");
            _strip.SetValue("배치 번호", o != null ? o.Batch : "");
            _strip.SetValue("목표(정)", o != null ? ProductionStats.Qty(o.TargetTablets) : "");
            _strip.SetValue("작업자", _job != null ? _job.OperatorId : "");
            _strip.SetValue("시작", _job != null ? _job.StartedAt.ToString("HH:mm:ss") : "");
            _strip.Width = _strip.PreferredWidth;
        }

        private void ShowCards(CounterInfo counter, int defectSum, bool over)
        {
            bool hasJob = _job != null;
            var active = counter.Running ? StatusKind.Run : StatusKind.Stop;

            int goodTablets = hasJob ? (counter.TotalPunch - defectSum) * _job.Order.TabletsPerBlister : 0;
            _achievement.Value = hasJob ? ProductionStats.Pct(goodTablets * 100m / _job.Order.TargetTablets) : "";
            _achievement.Footer = hasJob ? ProductionStats.Qty(goodTablets) + " / " + ProductionStats.Qty(_job.Order.TargetTablets) + " 정" : "";
            _achievement.Status = active;

            _rate.Value = hasJob && counter.TotalPunch > 0 ? ProductionStats.Pct(ProductionStats.RatePct(defectSum, counter.TotalPunch)) : "";
            _rate.Footer = hasJob ? "불량 " + ProductionStats.Qty(defectSum) + " · 한도 " + ProductionStats.Pct(ProductionStats.RateLimitPct) : "";
            _rate.Status = !hasJob ? StatusKind.Stop : over ? StatusKind.Warn : StatusKind.Run;

            bool low = ProductionStats.SpeedLow(counter);
            _speed.Value = hasJob ? ProductionStats.Qty(counter.SpeedBpm) : "";
            _speed.Footer = !hasJob ? "" : low ? "정상 " + ProductionStats.NormalSpeed + " · " + counter.LowSpeedMinutes + "분째 저하" : "정상 " + ProductionStats.NormalSpeed;
            _speed.Status = !hasJob || !counter.Running ? StatusKind.Stop : low ? StatusKind.Warn : StatusKind.Run;
        }

        private void ShowJudge(CounterInfo counter, SlotInfo[] slots, bool over)
        {
            if (_job == null)
            {
                _judge.Status = StatusKind.Stop;
                _judge.Text = "READY";
                _judge.SubText = _pending == null ? "작업 지시를 스캔하세요" : "작업자 사원증을 스캔하세요 · " + _pending.WorkOrder;
                return;
            }
            var pocketSlots = slots.Where(s => s.PocketBlank > 0).ToArray();
            string pocket = pocketSlots.Length == 0 ? null
                : pocketSlots.Length == 1 ? pocketSlots[0].Label + " 포켓 빈칸 " + pocketSlots[0].PocketBlank + "건"
                : "포켓 빈칸 " + pocketSlots.Length + "개 시간대";
            if (over)
            {
                _judge.Status = StatusKind.Warn;
                _judge.Text = "불량률 경고";
                _judge.SubText = (pocket ?? "불량률 한도 초과") + " · 마감 시 QA 승인 필요";
            }
            else if (!counter.Running)
            {
                _judge.Status = StatusKind.Stop;
                _judge.Text = "정지";
                _judge.SubText = "포장기 정지 · 실적 마감 가능";
            }
            else
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "생산 중";
                _judge.SubText = pocket ?? _job.Order.WorkOrder;
            }
        }

        private void ShowControls(CounterInfo counter)
        {
            _prompt.Text = _job != null ? "작업 지시 (진행 중 · 마감 후 스캔)" : _pending == null ? "작업 지시" : "작업자 사원증";
            _close.Enabled = _job != null && !counter.Running;
            _closeReason.Text = _job == null ? "진행 중인 작업 없음" : counter.Running ? "포장기 운전 중 · 정지 후 마감" : "";
            UpdateDefectInput();
        }

        // ---------- 스캔 ----------

        // 음수 정정을 입력 중이면 사원증은 반장 칸으로 간다(전자 서명)
        private bool SupervisorWanted(string code)
        {
            return _job != null && _qty.HasValue && _qty.Value < 0 && code.StartsWith(ProductionStats.BadgePrefix, StringComparison.OrdinalIgnoreCase);
        }

        private void OnSupervisorScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            if (!SupervisorWanted(code)) { e.Accepted = false; Reject("반장 사원증(EMP-)이 아닙니다: " + code); return; }
            _supervisor.Text = code;
            UpdateDefectInput();
        }

        private void OnScanned(object sender, ScanEventArgs e) { e.Accepted = HandleScan(e.Code.Trim()); }

        private bool HandleScan(string code)
        {
            if (_job != null) return Reject("진행 중인 작업 지시(" + _job.Order.WorkOrder + ")가 있습니다 · 먼저 마감하세요");
            if (code.StartsWith(ProductionStats.OrderPrefix, StringComparison.OrdinalIgnoreCase)) return AcceptOrder(code);
            if (_pending == null) return Reject("작업 지시 바코드가 아닙니다: " + code);
            if (!ProductionStats.IsOperatorBadge(code)) return Reject("작업자 사원증(EMP-)이 아닙니다: " + code);
            _source.StartJob(_pending, code);
            _pending = null;
            _scan.Text = "";
            Reload();
            return true;
        }

        private bool AcceptOrder(string code)
        {
            var order = _source.FindOrder(code);
            if (order == null) return Reject("SAP에 없는 작업 지시입니다: " + code);
            if (!order.IsReleased) return Reject("출고되지 않은 작업 지시입니다 (" + order.Status + ") · 시작할 수 없습니다");
            _pending = order;
            Reload();
            return true;
        }

        // 스캔 피드백이 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.
        private bool Reject(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
            return false;
        }

        // ---------- 불량 입력 ----------

        private int ManualQty(string code)
        {
            var d = _defects.FirstOrDefault(x => x.Code == code);
            return d == null ? 0 : d.Qty;
        }

        // 막힌 조건을 모두 버튼 옆에 쓴다
        private List<string> DefectUnmet()
        {
            var unmet = new List<string>();
            if (_job == null) { unmet.Add("진행 중인 작업 없음"); return unmet; }
            if (_type.SelectedIndex < 0) unmet.Add("유형 선택");
            if (!_qty.HasValue || _qty.Value == 0) unmet.Add("수량 입력");
            else if (_qty.Value < 0)
            {
                if (_reason.Text.Trim().Length == 0) unmet.Add("정정 사유 입력");
                if (_supervisor.Text.Length == 0) unmet.Add("반장 사원증 스캔");
                if (_type.SelectedIndex >= 0 && -_qty.Value > ManualQty(ManualCodes[_type.SelectedIndex])) unmet.Add("정정은 입력한 수량까지");
            }
            return unmet;
        }

        private void UpdateDefectInput()
        {
            var unmet = DefectUnmet();
            _addDefect.Enabled = unmet.Count == 0;
            _addReason.Text = string.Join(" · ", unmet);
            _type.Enabled = _job != null;
            _qty.Enabled = _job != null;
            _reason.Enabled = _job != null;
            bool negative = _job != null && _qty.HasValue && _qty.Value < 0;
            if (!negative) _supervisor.Text = "";
            _supervisor.Enabled = negative;
        }

        private void AddDefect()
        {
            if (DefectUnmet().Count > 0) return;
            string code = ManualCodes[_type.SelectedIndex], name = ManualNames[_type.SelectedIndex];
            int qty = (int)_qty.Value;
            string message = qty > 0 ? name + " " + qty + " 블리스터를 입력할까요? 입력한 기록은 수정할 수 없습니다."
                : name + " " + qty + " 블리스터 정정을 입력할까요? 입력한 기록은 수정할 수 없습니다.";
            if (!ApcDialog.Confirm(FindForm(), message, "입력", ApcButtonVariant.Primary)) return;

            _source.AddManualDefect(code, qty, _reason.Text.Trim(), qty < 0 ? _supervisor.Text : null);
            _supervisor.Text = "";
            _qty.Clear();
            _reason.Text = "";
            _type.SelectedIndex = -1;   // 다음 입력도 빈 상태에서 고른다
            Reload();
        }

        // ---------- 마감 ----------

        private void CloseJob()
        {
            if (_job == null) return;
            using (var dlg = new CloseJobDialog(CloseSummary.From(_source)))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                bool sent = _source.CloseJob(dlg.OperatorId, dlg.QaId);
                Reload();
                if (sent) ApcDialog.Alert(FindForm(), "실적을 마감하고 SAP로 전송했습니다.");
                else ApcDialog.Warn(FindForm(), "SAP 전송에 실패했습니다 (3회 재시도) · 미전송 실적입니다.");
            }
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
