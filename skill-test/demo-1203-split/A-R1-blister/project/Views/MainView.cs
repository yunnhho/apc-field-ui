using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// PTP 포장 실적 메인 화면. 흐름: 작업 지시 스캔 → 작업자 사원증 스캔(시작) → 판정판·카드로 상태 확인 →
    /// 불량 유형·수량 입력 후 [불량 등록] → 시간대별 실적 확인 → 포장기 정지 후 [실적 마감].
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int QtyLimit = 9999;

        private readonly IMainViewSource _source;
        private JobSnapshot _job;
        private OrderInfo _pending;   // 지시는 스캔했고 사원증을 기다리는 중

        private readonly ApcScanBox _orderScan = new ApcScanBox();
        private readonly ApcScanBox _badgeScan = new ApcScanBox { ScanOnly = true };
        private readonly Label _scanReason = Caption("");
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _achieve = Card("달성률", "%");
        private readonly ApcValueCard _good = Card("양품", "블리스터");
        private readonly ApcValueCard _rate = Card("불량률", "%");
        private readonly ApcValueCard _speed = Card("기계 속도", "블리스터/분");
        private readonly ApcComboBox _type = new ApcComboBox();
        private readonly ApcNumericBox _qty = new ApcNumericBox();
        private readonly ApcComboBox _correctReason = new ApcComboBox();
        private readonly ApcButton _register = Button("불량 등록", ApcButtonVariant.Primary);
        private readonly Label _registerReason = Caption("");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcGrid _typeGrid = new ApcGrid { ReadOnly = true, ScrollBars = ScrollBars.None };
        private readonly ApcGrid _hourGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Normal);
        private readonly Label _closeReason = Caption("");

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("PTP 포장 실적 · PKG-03")
        {
            _source = source;
            _job = source.GetJob();

            _orderScan.Width = S(260);
            _orderScan.Accepts = c => c.StartsWith(PackJudge.OrderPrefix, StringComparison.Ordinal);
            _badgeScan.Width = S(200);
            _badgeScan.Accepts = c => c.StartsWith(PackJudge.WorkerBadgePrefix, StringComparison.Ordinal);

            for (int i = 0; i < PackJudge.TypeCodes.Length; i++)
                if (i != PackJudge.VisionIndex) _type.Items.Add(PackJudge.TypeCodes[i] + " " + PackJudge.TypeNames[i]);
            _type.SelectedIndex = -1;
            _type.Width = S(200);
            _qty.Minimum = -QtyLimit; _qty.Maximum = QtyLimit; _qty.DecimalPlaces = 0; _qty.Increment = 1;
            _qty.Width = S(120);
            _qty.Clear();
            _correctReason.Items.AddRange(new object[] { "입력 오류", "유형 착오", "중복 입력" });
            _correctReason.SelectedIndex = -1;
            _correctReason.Width = S(140);

            _strip.SetItems("작업 지시", "제품", "배치", "작업자", "시작");
            BuildGrids();

            _register.Click += (s, e) => Register();
            _close.Click += (s, e) => CloseJob();

            // Fill 먼저, 그다음 아래 줄부터 위로
            Body.Controls.Add(Titled("시간대별 실적", _hourGrid, _closeReason, _close));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(1)), new Control[] { Titled("유형별 불량 (블리스터)", _typeGrid) }));
            _strip.Width = S(1400);
            Body.Controls.Add(Row(_strip));
            Body.Controls.Add(Row(Caption("불량 유형"), _type, Caption("수량"), _qty, Caption("정정 사유 (음수 입력 시)"), _correctReason, _register, _registerReason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _achieve, _good, _rate, _speed }, new[] { 36f, 16f, 16f, 16f, 16f }));
            Body.Controls.Add(Row(Caption("작업 지시"), _orderScan, Caption("작업자 사원증"), _badgeScan, _scanReason));

            // 이벤트는 컨트롤을 다 만든 뒤 마지막에 연결
            _orderScan.Scanned += OnOrderScanned;
            _badgeScan.Scanned += OnBadgeScanned;
            _type.SelectedIndexChanged += (s, e) => UpdateRegisterState();
            _qty.ValueChanged += (s, e) => UpdateRegisterState();
            _correctReason.SelectedIndexChanged += (s, e) => UpdateRegisterState();

            Reload();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            _orderScan.Attach(form);
            _badgeScan.Attach(form);
        }

        private void BuildGrids()
        {
            _typeGrid.Columns.Add("d01", PackJudge.TypeCodes[0] + " " + PackJudge.TypeNames[0]);
            _typeGrid.Columns.Add("d02", PackJudge.TypeCodes[1] + " " + PackJudge.TypeNames[1] + " (비전 자동)");
            _typeGrid.Columns.Add("d03", PackJudge.TypeCodes[2] + " " + PackJudge.TypeNames[2]);
            _typeGrid.Columns.Add("d04", PackJudge.TypeCodes[3] + " " + PackJudge.TypeNames[3]);
            _typeGrid.Columns.Add("sum", "합계");
            foreach (DataGridViewColumn c in _typeGrid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _hourGrid.Columns.Add(new ApcLampColumn());
            _hourGrid.Columns.Add("band", "시간대");
            _hourGrid.Columns.Add("good", "양품(블리스터)");
            _hourGrid.Columns.Add("defect", "불량(블리스터)");
            _hourGrid.Columns.Add("rate", "불량률(%)");
            _hourGrid.Columns.Add("cum", "누계 양품(블리스터)");
            foreach (DataGridViewColumn c in _hourGrid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        /// <summary>데이터 소스에서 다시 읽어 화면 전체를 갱신한다.</summary>
        private void Reload()
        {
            _job = _source.GetJob();
            var m = _source.ReadMachine();
            var hours = _source.GetHourly();
            bool hasJob = _job != null;

            int[] byType = new int[4];
            foreach (var h in hours) for (int i = 0; i < 4; i++) byType[i] += h.Defects[i];
            int defects = byType[0] + byType[1] + byType[2] + byType[3];

            ShowJudge(hasJob, m, defects);
            ShowCards(hasJob, m, defects);
            ShowStrip();
            ShowGrids(hours, byType, defects);
            ShowScanState();
            UpdateRegisterState();
            UpdateCloseState(m);
        }

        private void ShowJudge(bool hasJob, MachineState m, int defects)
        {
            Verdict v = PackJudge.Evaluate(hasJob, m, defects);
            if (!hasJob && _pending != null)
                v = new Verdict("작업 대기", "작업자 사원증을 스캔하세요 · " + _pending.OrderNo, StatusKind.Stop);
            _judge.Text = v.Text;
            _judge.SubText = v.Sub;
            _judge.Status = v.Status;
        }

        private void ShowCards(bool hasJob, MachineState m, int defects)
        {
            if (!hasJob)
            {
                foreach (var c in new[] { _achieve, _good, _rate, _speed }) { c.Value = ""; c.Footer = ""; c.Status = StatusKind.Stop; }
                return;
            }
            var order = _job.Order;
            int good = m.Punched - defects;
            long goodTablets = (long)good * order.TabPerBls;
            _achieve.Value = (100.0 * goodTablets / order.TargetTablets).ToString("0.0", CultureInfo.InvariantCulture);
            _achieve.Footer = "목표 " + PackJudge.Count(order.TargetTablets) + " 정";
            _achieve.Status = m.Running ? StatusKind.Run : StatusKind.Stop;

            _good.Value = PackJudge.Count(good);
            _good.Footer = PackJudge.Count((int)goodTablets) + " 정";
            _good.Status = m.Running ? StatusKind.Run : StatusKind.Stop;

            bool over = PackJudge.OverLimit(defects, m.Punched);
            _rate.Value = PackJudge.RateText(defects, m.Punched);
            _rate.Footer = over ? "불량 합계 " + PackJudge.Count(defects) : "한도 0.5 · 불량 합계 " + PackJudge.Count(defects);
            _rate.Status = over ? StatusKind.Warn : StatusKind.Run;

            _speed.Value = m.Running ? m.SpeedPerMin.ToString(CultureInfo.InvariantCulture) : "";
            _speed.Footer = "정상 " + PackJudge.NormalSpeed;
            _speed.Status = !m.Running ? StatusKind.Stop : PackJudge.LowSpeed(m) ? StatusKind.Warn : StatusKind.Run;
        }

        private void ShowStrip()
        {
            var o = _job != null ? _job.Order : _pending;
            _strip.SetValue("작업 지시", o != null ? o.OrderNo : "");
            _strip.SetValue("제품", o != null ? o.Matnr + " · " + o.Maktx : "");
            _strip.SetValue("배치", o != null ? o.Charg : "");
            _strip.SetValue("작업자", _job != null ? _job.Worker : "");
            _strip.SetValue("시작", _job != null ? _job.StartedAt.ToString("yyyy-MM-dd HH:mm:ss") : "");
        }

        private void ShowGrids(IList<HourRow> hours, int[] byType, int defects)
        {
            _typeGrid.Rows.Clear();
            _typeGrid.Rows.Add(PackJudge.Count(byType[0]), PackJudge.Count(byType[1]), PackJudge.Count(byType[2]), PackJudge.Count(byType[3]), PackJudge.Count(defects));

            _hourGrid.Rows.Clear();
            int cum = 0;
            foreach (var h in hours)
            {
                cum += h.Good;
                Verdict v = PackJudge.EvaluateHour(h);
                int idx = _hourGrid.Rows.Add(new ApcLampValue(v.Status, v.Text), h.Band, PackJudge.Count(h.Good), PackJudge.Count(h.DefectTotal),
                    PackJudge.RateText(h.DefectTotal, h.Punched), PackJudge.Count(cum));
                if (PackJudge.OverLimit(h.DefectTotal, h.Punched))
                {
                    var cell = _hourGrid.Rows[idx].Cells[4];
                    cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
                    cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
                }
            }
        }

        private void ShowScanState()
        {
            bool running = _job != null;
            _orderScan.Enabled = !running;
            _badgeScan.Enabled = !running && _pending != null;
            if (running)
            {
                _orderScan.Text = _job.Order.OrderNo;
                _badgeScan.Text = _job.Worker;
                _scanReason.Text = "진행 중 · 마감 후 새 지시를 스캔하세요";
            }
            else
            {
                if (_pending == null) _orderScan.Text = "";
                _badgeScan.Text = "";
                _scanReason.Text = _pending == null ? "작업 지시를 스캔하세요" : "작업자 사원증을 스캔하세요";
                if (_pending == null) _orderScan.Focus(); else _badgeScan.Focus();
            }
        }

        private void OnOrderScanned(object sender, ScanEventArgs e)
        {
            if (_job != null) { e.Accepted = false; WarnAfterScan("진행 중인 지시가 있습니다. 먼저 실적을 마감하세요."); return; }
            string error;
            OrderInfo order = _source.FindOrder(e.Code, out error);
            if (order == null) { e.Accepted = false; WarnAfterScan(error); return; }
            if (order.Status != "REL") { e.Accepted = false; WarnAfterScan("출고되지 않은 지시입니다 (상태 " + order.Status + "): " + order.OrderNo); return; }
            _pending = order;
            Reload();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            if (_job != null || _pending == null) { e.Accepted = false; WarnAfterScan("작업 지시를 먼저 스캔하세요."); return; }
            _source.StartJob(_pending, e.Code);
            _pending = null;
            Reload();
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        private int SelectedTypeIndex()
        {
            if (_type.SelectedIndex < 0) return -1;
            int n = 0;
            for (int i = 0; i < PackJudge.TypeCodes.Length; i++)
            {
                if (i == PackJudge.VisionIndex) continue;
                if (n == _type.SelectedIndex) return i;
                n++;
            }
            return -1;
        }

        private int TypeTotal(int typeIndex)
        {
            int sum = 0;
            foreach (var h in _source.GetHourly()) sum += h.Defects[typeIndex];
            return sum;
        }

        /// <summary>불량 등록을 막는 이유를 모두 모아 글로 보여 준다(없으면 "").</summary>
        private string RegisterBlockReason()
        {
            if (_job == null) return "진행 중 지시 없음";
            var reasons = new List<string>();
            int t = SelectedTypeIndex();
            if (t < 0) reasons.Add("불량 유형 선택 필요");
            if (!_qty.HasValue || _qty.Value == 0) reasons.Add("수량 입력 필요");
            else if (_qty.Value < 0)
            {
                if (_correctReason.SelectedIndex < 0) reasons.Add("정정 사유 선택 필요");
                if (t >= 0 && -_qty.Value > TypeTotal(t)) reasons.Add("정정은 입력된 수량(" + TypeTotal(t) + ") 이하");
            }
            return string.Join(" · ", reasons.ToArray());
        }

        private void UpdateRegisterState()
        {
            string reason = RegisterBlockReason();
            _register.Enabled = reason.Length == 0;
            _registerReason.Text = reason;
            _type.Enabled = _job != null;
            _qty.Enabled = _job != null;
            _correctReason.Enabled = _job != null && _qty.HasValue && _qty.Value < 0;
        }

        private void Register()
        {
            if (RegisterBlockReason().Length > 0) return;
            int t = SelectedTypeIndex();
            int qty = (int)_qty.Value;
            string text = PackJudge.TypeNames[t] + " " + Math.Abs(qty) + "건을 " + (qty < 0 ? "정정(빼기)" : "등록") + "할까요? 등록한 기록은 수정할 수 없습니다.";
            if (!ApcDialog.Confirm(FindForm(), text, "등록", ApcButtonVariant.Primary)) return;
            _source.AddManualDefect(t, qty, qty < 0 ? Convert.ToString(_correctReason.SelectedItem) : "");
            _qty.Clear();
            _type.SelectedIndex = -1;
            _correctReason.SelectedIndex = -1;
            Reload();
        }

        private void UpdateCloseState(MachineState m)
        {
            string reason = _job == null ? "진행 중 지시 없음" : m.Running ? "포장기 운전 중 · 정지 후 마감" : "";
            _close.Enabled = reason.Length == 0;
            _closeReason.Text = reason;
        }

        private void CloseJob()
        {
            var m = _source.ReadMachine();
            if (_job == null || m.Running) return;
            var hours = _source.GetHourly();
            int[] byType = new int[4];
            foreach (var h in hours) for (int i = 0; i < 4; i++) byType[i] += h.Defects[i];
            int defects = byType[0] + byType[1] + byType[2] + byType[3];
            var summary = new CloseSummary(_job.Order, m.Punched, defects, m.Running);
            using (var dlg = new CloseOutDialog(summary))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                var result = new CloseResult(_job.Order.OrderNo, _job.Order.Charg, summary.Good, byType, dlg.Worker, dlg.Qa, _job.StartedAt, DateTime.Now);
                bool sent = _source.CloseJob(result);
                if (sent) ApcDialog.Alert(FindForm(), "실적을 SAP에 저장했습니다.");
                else ApcDialog.Warn(FindForm(), "SAP 전송에 3회 실패했습니다. 미전송으로 표시했습니다.");
                _pending = null;
                Reload();
            }
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
