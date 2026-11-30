using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// PTP 포장 실적: 작업 지시·작업자 스캔 → 판정판(불량률) → 불량 입력(Primary) → 상태 줄 → 유형별 카드 → 시간대별 실적.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int SendRetries = 3;
        private static readonly string[] ManualCodes = { "D01", "D03", "D04" };
        private static readonly string[] CorrectionReasons = { "", "오입력", "중복 입력", "유형 착오" };

        private readonly IMainViewSource _source;
        private readonly ApcScanBox _orderScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _workerScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _good = Card("양품");
        private readonly ApcValueCard _punched = Card("총 펀칭");
        private readonly ApcValueCard _achieved = Card("달성률");
        private readonly ApcValueCard[] _typeCards = { Card(""), Card(""), Card(""), Card("") };
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcNoticeBar _notice = new ApcNoticeBar();
        private readonly TableLayoutPanel _noticeRow;
        private readonly ApcComboBox _type = new ApcComboBox();
        private readonly ApcNumericBox _qty = new ApcNumericBox { Minimum = -999, Maximum = 999 };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcButton _register;
        private readonly Label _registerNote = Caption("");
        private readonly ApcButton _close;
        private readonly Label _closeNote = Caption("");
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private WorkOrder _pending;      // 지시만 스캔하고 작업자 사원증을 기다리는 중
        private bool _unsent;            // 마감 서명은 했으나 SAP 전송이 3회 실패

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("PTP 포장 실적 · PKG-03")
        {
            _source = source;
            _orderScan.Width = S(260);
            _workerScan.Width = S(200);
            _orderScan.Accepts = Barcodes.IsOrder;
            _workerScan.Accepts = Barcodes.IsWorker;
            _judge.Margin = new Padding(0, 0, S(12), 0);

            foreach (string code in ManualCodes) _type.Items.Add(DefectCatalog.Name(code));
            _type.SelectedIndex = 0;
            _type.Width = S(170);
            _qty.Width = S(130);
            _qty.Clear();
            _reason.Items.AddRange(CorrectionReasons);
            _reason.SelectedIndex = 0;
            _reason.Width = S(170);
            _register = Button("불량 등록", ApcButtonVariant.Primary);
            _close = Button("실적 마감", ApcButtonVariant.Normal);

            _strip.SetItems("제품", "배치 번호", "작업 시작", "포장기", "속도 (블리스터/분)");
            _strip.Dock = DockStyle.None;
            _notice.Dock = DockStyle.Fill;

            _grid.Columns.Add("hour", "시간대");
            _grid.Columns.Add("good", "양품");
            _grid.Columns.Add("defects", "불량(4종 합)");
            _grid.Columns.Add("rate", "불량률(%)");
            _grid.Columns.Add("cum", "누계 양품");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "포켓 빈칸", Name = "blank" });
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _noticeRow = Columns(S(44), new Control[] { _notice });

            Body.Controls.Add(Titled("시간대별 실적", _grid, _closeNote, _close));
            Body.Controls.Add(Columns(S(130), new Control[] { _typeCards[0], _typeCards[1], _typeCards[2], _typeCards[3] }));
            Body.Controls.Add(_noticeRow);
            Body.Controls.Add(Row(_strip));
            Body.Controls.Add(Row(Caption("불량 유형"), _type, Caption("수량"), _qty, Caption("정정 사유"), _reason, _register, _registerNote));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _good, _punched, _achieved }, new[] { 36f, 24f, 24f, 16f }));
            Body.Controls.Add(Row(Caption("작업 지시"), _orderScan, Caption("작업자"), _workerScan));

            Reload();

            // 이벤트는 컨트롤을 다 만든 뒤에 연결한다.
            _orderScan.Scanned += OnOrderScanned;
            _workerScan.Scanned += OnWorkerScanned;
            _qty.ValueChanged += (s, e) => UpdateInputState();
            _type.SelectedIndexChanged += (s, e) => UpdateInputState();
            _reason.SelectedIndexChanged += (s, e) => UpdateInputState();
            _register.Click += (s, e) => Register();
            _close.Click += (s, e) => CloseRun();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            _orderScan.Attach(form);
            _workerScan.Attach(form);
        }

        private static ApcValueCard Card(string title)
        {
            return new ApcValueCard { Title = title, Dock = DockStyle.Fill, Margin = new Padding(0, 0, ApcTheme.Px(12), 0) };
        }

        // ----- 스캔 -----

        private void OnOrderScanned(object sender, ScanEventArgs e)
        {
            if (!Barcodes.IsOrder(e.Code)) { Reject(e, "작업 지시 바코드가 아닙니다: " + e.Code); return; }
            if (_source.GetRun() != null) { Reject(e, "진행 중인 작업 지시가 있습니다 · 먼저 마감하세요"); return; }
            WorkOrder order = _source.LookupOrder(e.Code);
            if (order == null) { Reject(e, "SAP에 없는 작업 지시입니다: " + e.Code); return; }
            if (!order.CanStart) { Reject(e, "출고되지 않은 작업 지시입니다 (상태 " + order.Status + ")"); return; }
            _pending = order;
            Reload();
        }

        private void OnWorkerScanned(object sender, ScanEventArgs e)
        {
            if (!Barcodes.IsWorker(e.Code)) { Reject(e, "작업자 사원증이 아닙니다: " + e.Code); return; }
            if (_source.GetRun() != null) { Reject(e, "작업이 이미 시작되었습니다"); return; }
            if (_pending == null) { Reject(e, "작업 지시를 먼저 스캔하세요"); return; }
            _source.StartRun(_pending, e.Code);
            _pending = null;
            Reload();
        }

        /// <summary>스캔 거부: 빨간 깜빡임은 ApcScanBox가 하고, 경고창은 스캔 처리가 끝난 뒤에 띄운다. 칸은 현재 값으로 되돌린다.</summary>
        private void Reject(ScanEventArgs e, string message)
        {
            e.Accepted = false;
            BeginInvoke((MethodInvoker)(() => { ApcDialog.Warn(FindForm(), message); ShowScanValues(); }));
        }

        private void ShowScanValues()
        {
            RunState run = _source.GetRun();
            _orderScan.Text = run != null ? run.Order.Code : _pending != null ? _pending.Code : "";
            _workerScan.Text = run != null ? run.Worker : "";
        }

        // ----- 불량 입력 -----

        private string InputBlockReason()
        {
            if (_source.GetRun() == null) return "작업 시작 후 입력 가능";
            if (!_qty.HasValue) return "수량 입력 필요";
            int qty = (int)_qty.Value;
            if (qty == 0) return "수량 0은 입력할 수 없음";
            if (qty > 0) return "";
            if (_reason.SelectedIndex <= 0) return "정정 사유 선택 필요";
            string code = ManualCodes[_type.SelectedIndex];
            int have = _source.GetDefectCounts()[code];
            return -qty > have ? "정정 수량이 입력 누계 초과 (" + DefectCatalog.Name(code) + " " + PackJudge.Count(have) + ")" : "";
        }

        private void UpdateInputState()
        {
            bool negative = _qty.HasValue && _qty.Value < 0;
            _reason.Enabled = negative && _source.GetRun() != null;
            if (!negative && _reason.SelectedIndex != 0) _reason.SelectedIndex = 0;
            string reason = InputBlockReason();
            _register.Enabled = reason.Length == 0;
            _registerNote.Text = reason;
        }

        private void Register()
        {
            if (InputBlockReason().Length != 0) return;
            string code = ManualCodes[_type.SelectedIndex];
            int qty = (int)_qty.Value;
            string text = DefectCatalog.Name(code) + " " + qty + (qty < 0 ? " (정정 · " + _reason.SelectedItem + ")" : "");
            if (!ApcDialog.Confirm(FindForm(), text + " 입력은 수정할 수 없습니다. 등록할까요?", "등록", ApcButtonVariant.Primary)) return;
            _source.AddManualDefect(code, qty, (string)_reason.SelectedItem, _source.GetRun().Worker);
            _qty.Clear();
            Reload();
        }

        // ----- 마감 -----

        private CloseSummary Summary()
        {
            MachineState m = _source.GetMachine();
            Dictionary<string, int> counts = _source.GetDefectCounts();
            int defects = 0;
            foreach (int v in counts.Values) defects += v;
            return new CloseSummary(_source.GetRun(), m.TotalPunched - defects, m.TotalPunched, counts, m.Running);
        }

        private void CloseRun()
        {
            if (_source.GetRun() == null || _source.GetMachine().Running) return;
            CloseSummary summary = Summary();
            string worker, qa;
            using (var dlg = new CloseResultDialog(summary))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                worker = dlg.Worker; qa = dlg.Qa;
            }
            var record = new ResultRecord(summary, worker, qa, DateTime.Now);
            bool sent = false;
            for (int i = 0; i < SendRetries && !sent; i++) sent = _source.SaveResult(record);
            _unsent = !sent;
            if (sent)
            {
                _source.EndRun();
                ApcDialog.Alert(FindForm(), "SAP 실적 전송을 마쳤습니다.");
            }
            else ApcDialog.Warn(FindForm(), "SAP 전송에 " + SendRetries + "회 실패했습니다. 미전송으로 남기며, 실적 마감을 다시 눌러 재전송합니다.");
            Reload();
        }

        // ----- 표시 -----

        private void Reload()
        {
            RunState run = _source.GetRun();
            MachineState machine = _source.GetMachine();
            ShowScanValues();
            if (run == null) ShowIdle(machine); else ShowRun(run, machine);
            UpdateInputState();
            ShowHours();
        }

        private void ShowIdle(MachineState machine)
        {
            bool waitingWorker = _pending != null;
            _judge.Status = StatusKind.Stop;
            _judge.Text = waitingWorker ? "시작 대기" : "작업 대기";
            _judge.SubText = waitingWorker ? "작업자 사원증을 스캔하세요 · " + _pending.Code : "작업 지시 바코드를 스캔하세요";
            foreach (ApcValueCard c in new[] { _good, _punched, _achieved }) { c.Value = ""; c.Unit = ""; c.Footer = ""; c.Status = StatusKind.Stop; }
            _good.Unit = "블리스터"; _punched.Unit = "블리스터"; _achieved.Unit = "%";
            foreach (ApcValueCard c in _typeCards) { c.Value = ""; c.Status = StatusKind.Stop; c.Unit = "블리스터"; }
            SetTypeTitles();
            _strip.SetValue("제품", waitingWorker ? _pending.ProductName : "");
            _strip.SetValue("배치 번호", waitingWorker ? _pending.Batch : "");
            _strip.SetValue("작업 시작", "");
            _strip.SetValue("포장기", "");
            _strip.SetValue("속도 (블리스터/분)", "");
            _noticeRow.Visible = _unsent;
            _closeNote.Text = "작업 시작 후 마감 가능";
            _close.Enabled = false;
        }

        private void ShowRun(RunState run, MachineState machine)
        {
            Dictionary<string, int> counts = _source.GetDefectCounts();
            int defects = 0;
            foreach (int v in counts.Values) defects += v;
            int good = machine.TotalPunched - defects;
            bool over = PackJudge.IsOverLimit(defects, machine.TotalPunched);
            decimal rate = PackJudge.Rate(defects, machine.TotalPunched);
            string worst = WorstType(counts);

            _judge.Status = over ? StatusKind.Warn : StatusKind.Run;
            _judge.Text = over ? "불량률 경고" : "정상 생산";
            _judge.SubText = over
                ? "상한 초과 " + PackJudge.Percent(rate) + " % (상한 " + PackJudge.Percent(PackJudge.DefectRateLimit) + ") · " + worst
                : "불량률 " + PackJudge.Percent(rate) + " % (상한 " + PackJudge.Percent(PackJudge.DefectRateLimit) + ") · " + worst;

            _good.Value = PackJudge.Count(good); _good.Unit = "블리스터"; _good.Status = StatusKind.Run;
            _good.Footer = PackJudge.Count(good * run.Order.TabletsPerBlister) + " 정";
            _punched.Value = PackJudge.Count(machine.TotalPunched); _punched.Unit = "블리스터"; _punched.Status = StatusKind.Run; _punched.Footer = "";
            decimal achieved = 100m * good / run.Order.TargetBlisters;
            _achieved.Value = PackJudge.Percent(achieved); _achieved.Unit = "%"; _achieved.Status = StatusKind.Run;
            _achieved.Footer = "목표 " + PackJudge.Count(run.Order.TargetTablets) + " 정";

            SetTypeTitles();
            for (int i = 0; i < _typeCards.Length; i++)
            {
                string code = DefectCatalog.Codes[i];
                _typeCards[i].Value = PackJudge.Count(counts[code]);
                _typeCards[i].Unit = "블리스터";
                _typeCards[i].Status = StatusKind.Run;
                _typeCards[i].Footer = DefectCatalog.IsManual(code) ? "작업자 입력" : "비전 자동";
            }

            _strip.SetValue("제품", run.Order.ProductName);
            _strip.SetValue("배치 번호", run.Order.Batch);
            _strip.SetValue("작업 시작", run.StartedAt.ToString("HH:mm:ss"));
            _strip.SetValue("포장기", machine.Running ? "운전" : "정지");
            _strip.SetValue("속도 (블리스터/분)", PackJudge.Count(machine.SpeedPerMin));
            _strip.Width = _strip.PreferredWidth;

            ShowNotice(machine);
            _close.Enabled = !machine.Running;
            _closeNote.Text = machine.Running ? "포장기 운전 중 · 정지 후 마감" : "";
        }

        private void ShowNotice(MachineState machine)
        {
            if (_unsent)
            {
                _notice.Status = StatusKind.Warn;
                _notice.Text = "SAP 미전송";
                _notice.Detail = "마감 서명 완료 · 실적 마감을 눌러 재전송";
                _noticeRow.Visible = true;
            }
            else if (PackJudge.IsSpeedLow(machine.SpeedPerMin, machine.LowSpeedMinutes))
            {
                _notice.Status = StatusKind.Warn;
                _notice.Text = "기계 속도 저하 " + PackJudge.Count(machine.SpeedPerMin) + " 블리스터/분";
                _notice.Detail = "정상 " + PackJudge.Count(PackJudge.NormalSpeed) + "의 " + PackJudge.LowSpeedPercent + " % 미만 · " + machine.LowSpeedMinutes + "분째";
                _noticeRow.Visible = true;
            }
            else _noticeRow.Visible = false;
        }

        private void SetTypeTitles()
        {
            for (int i = 0; i < _typeCards.Length; i++) _typeCards[i].Title = DefectCatalog.Name(DefectCatalog.Codes[i]) + " (" + DefectCatalog.Codes[i] + ")";
        }

        private static string WorstType(Dictionary<string, int> counts)
        {
            string worst = DefectCatalog.Codes[0];
            foreach (string code in DefectCatalog.Codes) if (counts[code] > counts[worst]) worst = code;
            return DefectCatalog.Name(worst) + " 최다 " + PackJudge.Count(counts[worst]) + "건";
        }

        private void ShowHours()
        {
            _grid.Rows.Clear();
            foreach (HourRow h in _source.GetHours())
            {
                decimal rate = PackJudge.Rate(h.Defects, h.Punched);
                var blank = h.PocketBlank > 0
                    ? new ApcLampValue(StatusKind.Warn, h.PocketBlank + "건")
                    : new ApcLampValue(StatusKind.Run, "없음");
                _grid.Rows.Add(h.Label, PackJudge.Count(h.Good), PackJudge.Count(h.Defects), PackJudge.Percent(rate), PackJudge.Count(h.CumulativeGood), blank);
            }
        }
    }
}
