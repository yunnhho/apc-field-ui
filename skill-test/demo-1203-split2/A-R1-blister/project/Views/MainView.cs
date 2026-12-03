using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 메인 화면. 흐름: 작업 지시 스캔 → 작업자 사원증 스캔(시작) → 판정판·불량 입력·시간대별 실적 → [실적 마감].
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const string WorkOrderPrefix = "WO-";
        private const string BadgePrefix = "EMP-";
        private const string QaBadgePrefix = "EMP-7";
        private static readonly string[] ManualCodes = { "D01", "D03", "D04" };
        private static readonly string[] ManualNames = { "실링 불량", "인쇄 불량", "호일 찢김" };
        private static readonly string[] CorrectionReasons = { "오입력 정정", "수량 착오", "유형 착오" };

        private readonly IMainViewSource _source;
        private OrderInfo _pending;   // 지시는 받았고 작업자 사원증을 기다리는 중

        private readonly ApcScanBox _wo = new ApcScanBox { ScanOnly = true, Width = S(300) };
        private readonly ApcScanBox _emp = new ApcScanBox { ScanOnly = true, Width = S(300) };
        private readonly Label _scanReason = Caption("");
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcValueCard _achieve = Card("달성률", "%");
        private readonly ApcValueCard _good = Card("양품", "블리스터");
        private readonly ApcValueCard _bad = Card("불량 합계", "블리스터");
        private readonly ApcValueCard _speed = Card("기계 속도", "블리스터/분");
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Primary, 160);
        private readonly Label _closeReason = Caption("");
        private readonly ApcNoticeBar _slow = new ApcNoticeBar { Status = StatusKind.Warn };
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.None };
        private readonly ApcGrid _defectGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcComboBox _type = new ApcComboBox { Width = S(220) };
        private readonly ApcNumericBox _qty = new ApcNumericBox { Width = S(130), Minimum = 0, Maximum = 9999, DecimalPlaces = 0 };
        private readonly ApcCheckBox _correct = new ApcCheckBox { Text = "입력한 수량 정정 (차감)" };
        private readonly ApcComboBox _why = new ApcComboBox { Width = S(220) };
        private readonly ApcButton _add = Button("불량 입력", ApcButtonVariant.Normal, 130);
        private readonly Label _addReason = Caption("");
        private readonly ApcGrid _hourGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("블리스터 포장 실적 · PKG-03")
        {
            _source = source;
            _wo.Accepts = c => c.StartsWith(WorkOrderPrefix, StringComparison.Ordinal);
            _emp.Accepts = c => c.StartsWith(BadgePrefix, StringComparison.Ordinal);
            _strip.SetItems("제품", "배치", "목표(블리스터)", "시작 시각");

            BuildGrids();
            _type.Items.AddRange(ManualCodes.Select((c, i) => (object)(c + "  " + ManualNames[i])).ToArray());
            _why.Items.AddRange(CorrectionReasons);
            _qty.Clear();
            _close.Click += (s, e) => CloseJob();
            _add.Click += (s, e) => AddDefect();

            // Fill 먼저, 그다음 아래 줄부터 위로
            Body.Controls.Add(Titled("시간대별 실적", _hourGrid));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4)),
                new Control[] { Titled("불량 유형별 누계", _defectGrid), Titled("불량 입력", EntryPanel()) }, new[] { 45f, 55f }));
            Body.Controls.Add(Row(_strip));
            Body.Controls.Add(Columns(_slow.Height, new Control[] { _slow }));
            Body.Controls.Add(Row(_close, _closeReason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _achieve, _good, _bad, _speed }, new[] { 36f, 16f, 16f, 16f, 16f }));
            Body.Controls.Add(Row(Caption("작업 지시"), _wo, Caption("작업자"), _emp, _scanReason));

            // 이벤트 구독은 컨트롤을 다 만든 뒤
            _wo.Scanned += (s, e) => e.Accepted = OnWorkOrder(e.Code);
            _emp.Scanned += (s, e) => e.Accepted = OnBadge(e.Code);
            _type.SelectedIndexChanged += (s, e) => RefreshEntry();
            _qty.ValueChanged += (s, e) => RefreshEntry();
            _correct.CheckedChanged += (s, e) => RefreshEntry();
            _why.SelectedIndexChanged += (s, e) => RefreshEntry();
            Reload();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            _wo.Attach(form);
            _emp.Attach(form);
        }

        // ---- 배치 ----

        private void BuildGrids()
        {
            _defectGrid.Columns.Add("code", "코드");
            _defectGrid.Columns.Add("name", "유형");
            _defectGrid.Columns.Add("how", "입력");
            _defectGrid.Columns.Add("qty", "누계(블리스터)");
            foreach (DataGridViewColumn c in _defectGrid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _hourGrid.Columns.Add(new ApcLampColumn());
            AddFixed("time", "시간대", 150);
            AddFixed("good", "양품(블리스터)", 190);
            AddFixed("bad", "불량(블리스터)", 180);
            AddFixed("rate", "불량률(%)", 140);
            AddFixed("cum", "누계 양품(블리스터)", 230);
            _hourGrid.Columns.Add("note", "내용");
            var note = _hourGrid.Columns["note"];
            note.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            note.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void AddFixed(string name, string header, int width)
        {
            int i = _hourGrid.Columns.Add(name, header);
            _hourGrid.Columns[i].Width = S(width);
        }

        private Control EntryPanel()
        {
            var panel = new Panel { Dock = DockStyle.Fill };
            // Top 도킹: 아래 줄부터 Add
            panel.Controls.Add(Row(_add, _addReason));
            panel.Controls.Add(Row(Caption("정정 사유"), _why));
            panel.Controls.Add(Row(Caption("유형"), _type, Caption("수량"), _qty, _correct));
            foreach (Control row in panel.Controls) row.Dock = DockStyle.Top;
            return panel;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        // ---- 스캔 ----

        private bool OnWorkOrder(string code)
        {
            if (_source.CurrentJob() != null || _pending != null)
            {
                WarnAfterScan("진행 중인 작업 지시가 있습니다. 먼저 실적을 마감하세요.");
                return false;
            }
            var order = _source.FindOrder(code);
            if (order == null) { WarnAfterScan("SAP에 없는 작업 지시입니다: " + code); return false; }
            if (!order.CanStart) { WarnAfterScan("출고되지 않은 작업 지시입니다: " + code + " (상태 " + order.SapStatus + ")"); return false; }
            _pending = order;
            Reload();
            return true;
        }

        private bool OnBadge(string code)
        {
            if (_pending == null)
            {
                WarnAfterScan(_source.CurrentJob() != null ? "이미 작업 중입니다." : "작업 지시를 먼저 스캔하세요.");
                return false;
            }
            if (code.StartsWith(QaBadgePrefix, StringComparison.Ordinal))
            {
                WarnAfterScan("QA 사원증은 작업자로 쓸 수 없습니다: " + code);
                return false;
            }
            _source.StartJob(_pending, code);
            _pending = null;
            Reload();
            return true;
        }

        /// <summary>스캔 처리가 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        // ---- 동작 ----

        private void CloseJob()
        {
            var job = _source.CurrentJob();
            var machine = _source.ReadMachine();
            if (job == null || machine.Running) return;
            using (var dlg = new CloseDialog(job, machine))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                bool sent = _source.CloseJob(dlg.Worker, dlg.Qa);
                if (sent) ApcDialog.Alert(FindForm(), "실적을 마감하고 SAP로 전송했습니다.");
                else ApcDialog.Warn(FindForm(), "SAP 전송에 실패했습니다(3회 재시도). 미전송으로 남깁니다.");
                Reload();
            }
        }

        private void AddDefect()
        {
            string reason = UnmetEntry();
            if (reason.Length > 0) return;
            string code = ManualCodes[_type.SelectedIndex];
            int qty = (int)_qty.Value * (_correct.Checked ? -1 : 1);
            string text = ManualNames[_type.SelectedIndex] + " " + qty.ToString("+#,0;-#,0", CultureInfo.InvariantCulture)
                + "블리스터를 입력할까요? 입력한 기록은 수정할 수 없습니다.";
            if (!ApcDialog.Confirm(FindForm(), text, "입력", ApcButtonVariant.Primary)) return;
            _source.AddDefect(code, qty, _correct.Checked ? Convert.ToString(_why.SelectedItem) : "");
            _qty.Clear();
            _correct.Checked = false;
            _type.SelectedIndex = -1;
            _why.SelectedIndex = -1;
            Reload();
        }

        // ---- 화면 갱신 ----

        private static string N(int v) { return v.ToString("#,0", CultureInfo.InvariantCulture); }
        private static string P(double v) { return v.ToString("0.0", CultureInfo.InvariantCulture); }

        private void Reload()
        {
            var job = _source.CurrentJob();
            var machine = _source.ReadMachine();
            ShowScanRow(job);
            ShowJudge(job, machine);
            ShowCards(job, machine);
            ShowStrip(job);
            ShowNotice(machine);
            ShowCloseButton(job, machine);
            ShowDefects(job);
            ShowHours(job);
            RefreshEntry();
        }

        private void ShowScanRow(JobState job)
        {
            bool busy = job != null;
            _wo.Text = busy ? job.Order.WorkOrder : (_pending != null ? _pending.WorkOrder : "");
            _emp.Text = busy ? job.Worker : "";
            _wo.Enabled = !busy && _pending == null;
            _emp.Enabled = !busy && _pending != null;
            _scanReason.Text = busy ? "작업 중 · 새 지시는 마감 후 스캔"
                : _pending != null ? "작업자 사원증을 스캔하세요" : "작업 지시 바코드를 스캔하세요";
        }

        private void ShowJudge(JobState job, MachineState machine)
        {
            if (job == null)
            {
                _judge.Status = StatusKind.Stop;
                _judge.Text = _pending == null ? "작업 대기" : "시작 대기";
                _judge.SubText = _pending == null ? "작업 지시를 스캔하세요" : "작업자 사원증을 스캔하세요";
                return;
            }
            if (job.OverLimit)
            {
                _judge.Status = StatusKind.Warn;
                _judge.Text = "불량률 경고";
                _judge.SubText = "상한 초과 " + P(job.DefectRate) + " % (상한 " + Quality.LimitPercent.ToString("0.0", CultureInfo.InvariantCulture) + ") · 마감 시 QA 승인 필요";
                return;
            }
            _judge.Status = machine.Running ? StatusKind.Run : StatusKind.Stop;
            _judge.Text = machine.Running ? "생산 중" : "정지 중";
            _judge.SubText = "불량률 " + P(job.DefectRate) + " % · " + Quality.LimitPercent.ToString("0.0", CultureInfo.InvariantCulture) + " 이하 정상";
        }

        private void ShowCards(JobState job, MachineState machine)
        {
            bool has = job != null;
            _achieve.Value = has ? P(job.Achievement) : "";
            _achieve.Footer = has ? "목표 " + N(job.Order.TargetBlisters) + " 블리스터" : "";
            _good.Value = has ? N(job.Good) : "";
            _good.Footer = has ? N(job.GoodTablets) + " 정" : "";
            _bad.Value = has ? N(job.Defects) : "";
            _bad.Footer = has ? "총 펀칭 " + N(job.Punches) : "";
            _bad.Status = has ? StatusKind.Run : StatusKind.Stop;   // 누계 카드: 테두리 없이 글자색만
            _bad.ValueStatus = has && job.Defects > 0 ? StatusKind.Alarm : (StatusKind?)null;
            _achieve.Status = _good.Status = has ? StatusKind.Run : StatusKind.Stop;
            _speed.Value = has ? N(machine.SpeedPerMin) : "";
            _speed.Footer = has ? "정상 " + N(Quality.NormalSpeed) : "";
            _speed.Status = !has ? StatusKind.Stop : machine.SlowWarning ? StatusKind.Warn : StatusKind.Run;
        }

        private void ShowStrip(JobState job)
        {
            var order = job != null ? job.Order : _pending;
            _strip.SetValue("제품", order == null ? "" : order.ProductCode + "  " + order.ProductName);
            _strip.SetValue("배치", order == null ? "" : order.Batch);
            _strip.SetValue("목표(블리스터)", order == null ? "" : N(order.TargetBlisters));
            _strip.SetValue("시작 시각", job == null ? "" : job.StartedAt.ToString("HH:mm:ss"));
            _strip.Width = Math.Max(_strip.PreferredWidth, Body.ClientSize.Width - S(40));
        }

        private void ShowNotice(MachineState machine)
        {
            _slow.Visible = machine.SlowWarning;
            if (!machine.SlowWarning) return;
            _slow.Text = "기계 속도 저하 " + N(machine.SpeedPerMin) + " 블리스터/분";
            _slow.Detail = "정상 " + N(Quality.NormalSpeed) + "의 " + Quality.SlowPercent + " % 미만 · " + machine.SlowMinutes + "분째";
        }

        private void ShowCloseButton(JobState job, MachineState machine)
        {
            _close.Enabled = job != null && !machine.Running;
            _closeReason.Text = job == null ? "작업 시작 전" : machine.Running ? "포장기 운전 중 · 정지 후 마감" : "";
        }

        private void ShowDefects(JobState job)
        {
            _defectGrid.Rows.Clear();
            string[] codes = { "D01", "D02", "D03", "D04" };
            string[] names = { "실링 불량", "포켓 빈칸", "인쇄 불량", "호일 찢김" };
            for (int i = 0; i < codes.Length; i++)
                _defectGrid.Rows.Add(codes[i], names[i], codes[i] == "D02" ? "비전 자동" : "작업자", job == null ? "" : N(job.DefectTotal(codes[i])));
        }

        private void ShowHours(JobState job)
        {
            _hourGrid.Rows.Clear();
            if (job == null) return;
            int cum = 0;
            var rows = new System.Collections.Generic.List<object[]>();
            for (int i = 0; i < job.Hours.Count; i++)
            {
                var h = job.Hours[i];
                cum += h.Good;
                var notes = new System.Collections.Generic.List<string>();
                if (h.PocketEmpty > 0) notes.Add("포켓 빈칸 " + h.PocketEmpty + "건");
                if (h.OverLimit) notes.Add("불량률 상한 초과");
                if (notes.Count == 0 && h.Defects > 0) notes.Add(TopDefect(h));
                if (i == job.Hours.Count - 1) notes.Add("집계 중");
                double rate = h.Punches == 0 ? 0 : 100.0 * h.Defects / h.Punches;
                var kind = h.PocketEmpty > 0 || h.OverLimit ? StatusKind.Warn : StatusKind.Run;
                rows.Add(new object[] { kind, h.Label, N(h.Good), N(h.Defects), h.Punches == 0 ? "" : P(rate), N(cum), string.Join(" · ", notes) });
            }
            rows.Reverse();   // 최근 시간대가 위
            foreach (var r in rows) _hourGrid.Rows.Add(r);
            for (int i = 0; i < _hourGrid.Rows.Count; i++)
            {
                var hour = job.Hours[job.Hours.Count - 1 - i];
                if (hour.PocketEmpty > 0) Emphasize(_hourGrid.Rows[i].Cells[3]);
                if (hour.OverLimit) Emphasize(_hourGrid.Rows[i].Cells[4]);
            }
        }

        private static string TopDefect(HourRow h)
        {
            int[] counts = { h.Sealing, h.Printing, h.Foil };
            int top = Array.IndexOf(counts, counts.Max());
            return "최다 " + ManualNames[top] + " " + N(counts[top]) + "건";
        }

        private static void Emphasize(DataGridViewCell cell)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }

        // ---- 불량 입력 조건 ----

        /// <summary>입력을 막는 이유를 모두 모아 " · "로 잇는다(빈 문자열 = 입력 가능).</summary>
        private string UnmetEntry()
        {
            var job = _source.CurrentJob();
            var unmet = new System.Collections.Generic.List<string>();
            if (job == null) unmet.Add("작업 시작 후 입력");
            if (_type.SelectedIndex < 0) unmet.Add("유형 선택");
            if (!_qty.HasValue || _qty.Value <= 0) unmet.Add("수량 입력");
            if (_correct.Checked && _why.SelectedIndex < 0) unmet.Add("정정 사유 선택");
            if (job != null && _correct.Checked && _type.SelectedIndex >= 0 && _qty.HasValue
                && _qty.Value > job.DefectTotal(ManualCodes[_type.SelectedIndex])) unmet.Add("누계보다 많이 차감 불가");
            return string.Join(" · ", unmet);
        }

        private void RefreshEntry()
        {
            bool has = _source.CurrentJob() != null;
            _type.Enabled = _qty.Enabled = _correct.Enabled = has;
            _why.Enabled = has && _correct.Checked;
            if (!_why.Enabled) _why.SelectedIndex = -1;
            string reason = UnmetEntry();
            _add.Enabled = reason.Length == 0;
            _addReason.Text = reason;
        }
    }
}
