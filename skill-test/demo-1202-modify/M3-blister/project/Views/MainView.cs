using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// PTP 포장 실적 메인 화면. 위에서부터: 스캔 줄(작업 지시·작업자·마감) → 판정판 + 수량 카드 → 불량 입력 줄(Primary) →
    /// 작업 정보 → 불량 유형별 누계 카드 → 시간대별 실적 표. 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private enum Phase { Idle, AwaitWorker, Running, Unsent }

        private const int PollMs = 1000, ReasonMinWidth = 300;
        private static readonly string[] InputCodes = { "D01", "D03", "D04" };
        private static readonly string[] InputTypes = { "D01 실링 불량", "D03 인쇄 불량", "D04 호일 찢김" };
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        private readonly IMainViewSource _source;
        private readonly ApcScanBox _order = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Normal, 130);
        private readonly Label _closeReason = Caption("");
        private readonly ApcButton _stopReason = Button("정지 사유 입력", ApcButtonVariant.Normal, 150);
        private readonly Label _stopReasonNote = Caption("");
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _good = Card("양품 (블리스터)", "");
        private readonly ApcValueCard _achieve = Card("달성률", "%");
        private readonly ApcValueCard _rate = Card("불량률", "%");
        private readonly ApcValueCard _speed = Card("기계 속도", "블리스터/분");
        private readonly ApcComboBox _type = new ApcComboBox();
        private readonly ApcNumericBox _qty = new ApcNumericBox { Minimum = 1, Maximum = 9999, DecimalPlaces = 0, Increment = 1 };
        private readonly ApcButton _register = Button("불량 입력", ApcButtonVariant.Primary);
        private readonly Label _registerReason = Caption("");
        private readonly ApcButton _correct = Button("불량 정정", ApcButtonVariant.Normal, 130);
        private readonly ApcInfoStrip _info = new ApcInfoStrip();
        private readonly ApcValueCard _sealing = Card("D01 실링 불량", "블리스터", "작업자 입력");
        private readonly ApcValueCard _pocket = Card("D02 포켓 빈칸", "블리스터", "비전 자동");
        private readonly ApcValueCard _print = Card("D03 인쇄 불량", "블리스터", "작업자 입력");
        private readonly ApcValueCard _tear = Card("D04 호일 찢김", "블리스터", "작업자 입력");
        private readonly ApcValueCard _defects = Card("불량 합계", "블리스터", "");
        private readonly ApcGrid _hourly = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly Timer _poll = new Timer { Interval = PollMs };

        private Phase _phase;
        private WorkSession _session;
        private WorkOrder _pending;          // SAP에서 받았지만 작업자 확인 전인 지시
        private ProductionSnapshot _snap;    // Running: 마지막으로 읽은 값, Unsent: 마감 때 값
        private ClosingRecord _unsent;
        private string _hourlySignature = "";

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("PTP 포장 실적 · PKG-03")
        {
            _source = source;
            _session = source.CurrentSession();
            _phase = _session != null ? Phase.Running : Phase.Idle;

            _order.Width = S(260);
            _worker.Width = S(200);
            _order.Accepts = c => c.StartsWith("WO-");
            _worker.Accepts = c => c.StartsWith("EMP-");
            _closeReason.AutoSize = true;
            _closeReason.MinimumSize = new Size(S(ReasonMinWidth), 0);
            _registerReason.AutoSize = true;
            _registerReason.MinimumSize = new Size(S(ReasonMinWidth), 0);

            _type.Items.AddRange(InputTypes);
            _type.SelectedIndex = 0;
            _type.Width = S(180);
            _qty.Width = S(130);
            _qty.Clear();   // 측정·입력값은 비어서 시작한다 — 구독보다 먼저

            _info.SetItems("제품", "배치", "목표(블리스터)", "시작");
            _info.Dock = DockStyle.Fill;
            _info.Height = S(ApcTextBox.BaseHeight);

            BuildHourlyColumns();

            // Fill 먼저, Top 줄은 화면 아래쪽 것부터
            Body.Controls.Add(Titled("시간대별 실적", _hourly, _stopReasonNote, _stopReason));
            Body.Controls.Add(Columns(S(110), new Control[] { _sealing, _pocket, _print, _tear, _defects }));
            Body.Controls.Add(Columns(_info.Height, new Control[] { _info }));
            Body.Controls.Add(Row(Caption("불량 유형"), _type, Caption("수량 (블리스터)"), _qty, _register, _registerReason, _correct));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _good, _achieve, _rate, _speed }, new[] { 30f, 17.5f, 17.5f, 17.5f, 17.5f }));
            Body.Controls.Add(Row(Caption("작업 지시"), _order, Caption("작업자"), _worker, _close, _closeReason));

            // 이벤트 구독은 맨 마지막(Clear·Rows.Add가 이벤트를 일으킨다)
            _order.Scanned += OnOrderScanned;
            _worker.Scanned += OnWorkerScanned;
            _register.Click += (s, e) => RegisterDefect();
            _correct.Click += (s, e) => CorrectDefect();
            _close.Click += (s, e) => CloseOut();
            _stopReason.Click += (s, e) => EnterStopReason();
            _qty.ValueChanged += (s, e) => ApplyInput();
            _poll.Tick += (s, e) => Reload();

            if (_session != null) { _order.Text = _session.Order.OrderNo; _worker.Text = _session.WorkerId; }
            Reload();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) { _order.Attach(form); _worker.Attach(form); }
            _poll.Start();
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            _poll.Stop();
            base.OnHandleDestroyed(e);
        }

        // ---- 스캔 ----

        /// <summary>스캔 처리(빨간 깜빡임)가 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void OnOrderScanned(object sender, ScanEventArgs e)
        {
            string error = CheckOrderScan(e.Code, out WorkOrder order);
            if (error != null) { e.Accepted = false; WarnAfterScan(error); return; }
            e.Accepted = true;
            _pending = order;
            _phase = Phase.AwaitWorker;
            _worker.Clear();
            Reload();
            BeginInvoke((MethodInvoker)(() => _worker.Focus()));
        }

        private string CheckOrderScan(string code, out WorkOrder order)
        {
            order = null;
            if (_phase == Phase.Running) return "진행 중인 작업 지시가 있습니다. 먼저 마감하세요.";
            if (_phase == Phase.Unsent) return "미전송 실적이 있습니다. 먼저 재전송하세요.";
            if (!ProductionRules.IsOrderCode(code)) return "작업 지시 바코드가 아닙니다: " + code;
            order = _source.FindOrder(code);
            if (order == null) return "SAP에서 작업 지시를 찾을 수 없습니다: " + code;
            if (!order.IsReleased) return "출고되지 않은 작업 지시입니다 (상태 " + order.Status + "): " + code;
            return null;
        }

        private void OnWorkerScanned(object sender, ScanEventArgs e)
        {
            string error = CheckWorkerScan(e.Code);
            if (error != null) { e.Accepted = false; WarnAfterScan(error); return; }
            e.Accepted = true;
            if (_phase == Phase.AwaitWorker)
            {
                _session = _source.StartWork(_pending, e.Code);
                _pending = null;
                _phase = Phase.Running;
                Reload();
                return;
            }
            if (e.Code != _session.WorkerId) BeginInvoke((MethodInvoker)(() => ChangeWorker(e.Code)));
        }

        private string CheckWorkerScan(string code)
        {
            if (!ProductionRules.IsBadgeCode(code)) return "사원증 바코드가 아닙니다: " + code;
            if (ProductionRules.IsQaBadge(code)) return "QA 사원증은 작업자로 지정할 수 없습니다: " + code;
            if (_phase == Phase.Idle) return "작업 지시를 먼저 스캔하세요.";
            if (_phase == Phase.Unsent) return "미전송 실적이 있습니다. 먼저 재전송하세요.";
            return null;
        }

        // 교대: 스캔은 받아 두고, 바꿀지 확인한다(아니오면 이전 작업자로 되돌린다)
        private void ChangeWorker(string code)
        {
            string text = _session.WorkerId + " 에서 " + code + " 로 작업자를 변경할까요? 변경 이력이 남습니다.";
            if (ApcDialog.Confirm(FindForm(), text, "변경", ApcButtonVariant.Primary)) _session = _source.ChangeWorker(code);
            else _worker.Text = _session.WorkerId;
            Reload();
        }

        // ---- 동작 ----

        private void RegisterDefect()
        {
            if (_phase != Phase.Running || !_qty.HasValue) return;
            _source.AddDefect(InputCodes[_type.SelectedIndex], (int)_qty.Value, null);
            _qty.Clear();
            Reload();
        }

        private void CorrectDefect()
        {
            if (_phase != Phase.Running) return;
            using (var dlg = new DefectCorrectionDialog(_snap.Sealing, _snap.Print, _snap.Tear))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.AddDefect(dlg.Code, dlg.Quantity, dlg.Reason);
            }
            Reload();
        }

        private void EnterStopReason()
        {
            if (_phase != Phase.Running || _snap == null) return;
            ProductionSnapshot now = _source.ReadProduction();
            IList<StopRecord> pending = now.PendingStops();
            if (pending.Count == 0) { Reload(); return; }
            using (var dlg = new StopReasonDialog(pending[0], now.Now, _session.WorkerId))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.AddStopReason(dlg.StopStart, dlg.Reason, dlg.Detail, dlg.SignerId);
            }
            Reload();
        }

        private void CloseOut()
        {
            if (_phase == Phase.Unsent) { Submit(_unsent); return; }
            if (_phase != Phase.Running) return;
            ProductionSnapshot totals = _source.ReadProduction();
            if (totals.PendingStops().Count > 0) { Reload(); return; }   // 정지 사유가 남았으면 마감하지 않는다
            using (var dlg = new CloseoutDialog(_session.Order, totals, () => _source.ReadProduction().Running))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                Submit(new ClosingRecord(_session.Order, totals, dlg.WorkerId, dlg.QaId, _session.StartedAt, DateTime.Now));
            }
        }

        private void Submit(ClosingRecord record)
        {
            if (_source.SubmitResult(record))
            {
                _phase = Phase.Idle;
                _session = null; _pending = null; _snap = null; _unsent = null;
                _order.Clear(); _worker.Clear();
                Reload();
                ApcDialog.Alert(FindForm(), record.OrderNo + " 실적을 SAP로 전송했습니다.");
                return;
            }
            _unsent = record;
            _phase = Phase.Unsent;
            Reload();
            ApcDialog.Warn(FindForm(), "SAP 전송에 실패했습니다 (3회 재시도). 미전송으로 남기며, [재전송]으로 다시 보낼 수 있습니다.");
        }

        // ---- 화면 갱신 ----

        private void Reload()
        {
            if (_phase == Phase.Running) _snap = _source.ReadProduction();
            WorkOrder shown = _phase == Phase.AwaitWorker ? _pending : _session != null ? _session.Order : null;
            ApplyJudge(shown);
            ApplyCards(shown);
            ApplyInfo(shown);
            ApplyHourly();
            ApplyInput();
        }

        private bool HasNumbers { get { return _snap != null && (_phase == Phase.Running || _phase == Phase.Unsent); } }

        private void ApplyJudge(WorkOrder shown)
        {
            switch (_phase)
            {
                case Phase.Idle: Judge(StatusKind.Stop, "작업 대기", "작업 지시 바코드를 스캔하세요"); break;
                case Phase.AwaitWorker: Judge(StatusKind.Stop, "작업자 확인", shown.OrderNo + " · 작업자 사원증을 스캔하세요"); break;
                case Phase.Unsent: Judge(StatusKind.Warn, "SAP 미전송", shown.OrderNo + " · 재전송이 필요합니다"); break;
                default: JudgeRunning(shown); break;
            }
        }

        private void JudgeRunning(WorkOrder order)
        {
            bool over = ProductionRules.RateExceeded(_snap.Defects, _snap.Punches);
            bool slow = ProductionRules.SpeedLow(_snap.Speed, _snap.LowSpeedMinutes);
            string slowText = "속도 저하 " + _snap.LowSpeedMinutes + "분째";
            int pending = _snap.PendingStops().Count;
            if (over)
            {
                string rate = ProductionRules.RateText(_snap.Defects, _snap.Punches);
                string second = pending > 0 ? PendingText(pending) : slow ? slowText : !_snap.Running ? "포장기 정지" : null;
                string sub = rate + " % (한도 " + ProductionRules.DefectRateLimit.ToString("0.0", Inv) + ")";
                Judge(StatusKind.Warn, "불량률 경고", second == null ? sub : sub + " · " + second);
            }
            else if (pending > 0) Judge(StatusKind.Warn, "정지 사유 입력 필요", PendingText(pending) + " · 마감 전 입력");
            else if (slow) Judge(StatusKind.Warn, "속도 저하", "기계 속도 " + _snap.Speed + " 블리스터/분 · " + _snap.LowSpeedMinutes + "분째");
            else if (!_snap.Running) Judge(StatusKind.Stop, "포장기 정지", order.OrderNo + " · 마감 가능");
            else Judge(StatusKind.Run, "생산 중", order.OrderNo + " · " + order.ProductCode);
        }

        private static string PendingText(int count) { return "정지 사유 미입력 " + count + "건"; }

        private void Judge(StatusKind status, string text, string sub)
        {
            _judge.Status = status;
            _judge.Text = text;
            _judge.SubText = sub;
        }

        private void ApplyCards(WorkOrder shown)
        {
            ApcValueCard[] all = { _good, _achieve, _rate, _speed, _sealing, _pocket, _print, _tear, _defects };
            if (!HasNumbers)
            {
                foreach (ApcValueCard c in all) { c.Value = ""; c.Status = StatusKind.Stop; }
                _good.Footer = ""; _achieve.Footer = ""; _rate.Footer = ""; _speed.Footer = "";
                _defects.Footer = "";
                return;
            }
            bool over = ProductionRules.RateExceeded(_snap.Defects, _snap.Punches);
            bool slow = ProductionRules.SpeedLow(_snap.Speed, _snap.LowSpeedMinutes);
            foreach (ApcValueCard c in all) c.Status = StatusKind.Run;   // 수량 카드는 갱신 중 Run

            _good.Value = N(_snap.Good);
            _good.Footer = N(_snap.Good * (long)shown.TabletsPerBlister) + " 정";
            _achieve.Value = shown.TargetBlisters > 0 ? (_snap.Good * 100m / shown.TargetBlisters).ToString("0.0", Inv) : "";
            _achieve.Footer = "목표 " + N(shown.TargetBlisters) + " 블리스터";
            _rate.Value = ProductionRules.RateText(_snap.Defects, _snap.Punches);
            _rate.Status = over ? StatusKind.Warn : StatusKind.Run;
            _rate.Footer = "펀칭 " + N(_snap.Punches);
            _speed.Value = _snap.Speed.ToString(Inv);
            _speed.Status = !_snap.Running ? StatusKind.Stop : slow ? StatusKind.Warn : StatusKind.Run;
            _speed.Footer = "정상 " + ProductionRules.NormalSpeed;
            _sealing.Value = N(_snap.Sealing);
            _pocket.Value = N(_snap.PocketEmpty);
            _print.Value = N(_snap.Print);
            _tear.Value = N(_snap.Tear);
            _defects.Value = N(_snap.Defects);
        }

        private void ApplyInfo(WorkOrder shown)
        {
            _info.SetValue("제품", shown == null ? "" : shown.ProductCode + "  " + shown.ProductName);
            _info.SetValue("배치", shown == null ? "" : shown.Batch);
            _info.SetValue("목표(블리스터)", shown == null ? "" : N(shown.TargetBlisters));
            _info.SetValue("시작", _phase == Phase.Idle || _phase == Phase.AwaitWorker || _session == null ? "" : _session.StartedAt.ToString("HH:mm:ss"));
        }

        private void BuildHourlyColumns()
        {
            _hourly.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _hourly.Columns.Add("range", "시간대");
            _hourly.Columns.Add("good", "양품(블리스터)");
            _hourly.Columns.Add("defects", "불량 4종 합(블리스터)");
            _hourly.Columns.Add("stop", "정지(분)");
            _hourly.Columns.Add("rate", "불량률(%)");
            _hourly.Columns.Add("cum", "누계 양품(블리스터)");
            // 짧은 값 열뿐이면 남는 폭을 고르게 나눈다(상태 열은 낱말에 맞춰 스스로 넓어진다)
            foreach (DataGridViewColumn c in _hourly.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void ApplyHourly()
        {
            IList<HourRow> rows = HasNumbers ? _snap.Hourly : new List<HourRow>();
            var text = new List<string>();
            IList<StopRecord> pendingStops = HasNumbers ? _snap.PendingStops() : new List<StopRecord>();
            foreach (HourRow r in rows) text.Add(r.From.Ticks + ":" + r.Punches + ":" + r.Defects + ":" + r.PocketEmpty + ":" + _snap.StopMinutes(r) + ":" + PendingIn(r, pendingStops));
            string signature = string.Join("|", text.ToArray());
            if (signature == _hourlySignature) return;   // 바뀐 게 없으면 표를 다시 그리지 않는다(스크롤·선택 유지)
            _hourlySignature = signature;

            _hourly.Rows.Clear();
            var lines = new List<object[]>();
            int cumulative = 0;
            foreach (HourRow r in rows)
            {
                cumulative += r.Good;
                bool over = ProductionRules.RateExceeded(r.Defects, r.Punches);
                lines.Add(new object[]
                {
                    HourStatus(r, over, PendingIn(r, pendingStops)), r.From.ToString("HH:mm") + "~" + r.To.ToString("HH:mm"), N(r.Good), N(r.Defects),
                    N(_snap.StopMinutes(r)), ProductionRules.RateText(r.Defects, r.Punches), N(cumulative)
                });
            }
            for (int i = lines.Count - 1; i >= 0; i--)   // 최근 시간대가 위
            {
                int index = _hourly.Rows.Add(lines[i]);
                HourRow r = rows[i];
                if (r.PocketEmpty > 0) Emphasize(_hourly.Rows[index].Cells[1]);
                if (PendingIn(r, pendingStops)) Emphasize(_hourly.Rows[index].Cells[4]);
                if (ProductionRules.RateExceeded(r.Defects, r.Punches)) Emphasize(_hourly.Rows[index].Cells[5]);
            }
        }

        /// <summary>그 시간대에 사유 없는 정지(5분 이상)가 걸쳐 있는가.</summary>
        private bool PendingIn(HourRow r, IList<StopRecord> pending)
        {
            foreach (StopRecord s in pending)
                if (s.Start < r.To && (s.End ?? _snap.Now) > r.From) return true;
            return false;
        }

        private static ApcLampValue HourStatus(HourRow r, bool over, bool stopPending)
        {
            var parts = new List<string>();
            if (r.PocketEmpty > 0) parts.Add("포켓 빈칸 " + r.PocketEmpty + "건");
            if (over) parts.Add("불량률 초과");
            if (stopPending) parts.Add("정지 사유 미입력");
            if (parts.Count == 0) return new ApcLampValue(StatusKind.Run, "정상");
            return new ApcLampValue(StatusKind.Warn, string.Join(" · ", parts.ToArray()));
        }

        private static void Emphasize(DataGridViewCell cell)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void ApplyInput()
        {
            bool running = _phase == Phase.Running;
            _type.Enabled = running;
            _qty.Enabled = running;
            _correct.Enabled = running;
            string reason = !running ? "작업 시작 후 입력할 수 있습니다" : !_qty.HasValue ? "수량 입력 필요" : "";
            _register.Enabled = reason.Length == 0;
            _registerReason.Text = reason;

            _close.Text = _phase == Phase.Unsent ? "재전송" : "실적 마감";
            int pending = running && _snap != null ? _snap.PendingStops().Count : 0;
            string closeReason = _phase == Phase.Unsent ? ""
                : !running ? "진행 중인 작업이 없습니다"
                : pending > 0 ? PendingText(pending) + " · 시간대별 실적에서 입력"
                : _snap != null && _snap.Running ? "포장기 운전 중 · 정지 후 마감" : "";
            _close.Enabled = closeReason.Length == 0;
            _closeReason.Text = closeReason;
            _stopReason.Enabled = pending > 0;
            _stopReasonNote.Text = pending > 0 ? "" : running ? "사유를 받을 정지 없음 (5분 이상)" : "";
        }

        private static string N(long value) { return value.ToString("#,0", Inv); }

        private static ApcValueCard Card(string title, string unit, string footer = "")
        {
            return new ApcValueCard { Title = title, Unit = unit, Footer = footer, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
