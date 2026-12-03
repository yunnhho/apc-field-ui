using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 메인 화면: 작업 지시 스캔 → 작업자 스캔 → 생산 진행(판정판·카드) → 불량 입력 → 시간대별 실적 → 마감.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int ScanWidth = 300;
        private const int NumberWidth = 130;
        private const int ReasonWidth = 260;
        private const int MaxDefectEntry = 9999;
        private const string TypeSeal = "D01 실링 불량", TypePrint = "D03 인쇄 불량", TypeFoil = "D04 호일 찢김";

        private readonly IMainViewSource _source;
        private OrderInfo _pending;   // 지시는 스캔했고 작업자 스캔을 기다리는 중

        private readonly ApcScanBox _woScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _badgeScan = new ApcScanBox { ScanOnly = true };
        private readonly Label _scanHint = Caption("");
        private readonly ApcJudgePanel _judge = new ApcJudgePanel();
        private readonly ApcValueCard _goodCard = new ApcValueCard { Title = "양품", Unit = "블리스터" };
        private readonly ApcValueCard _achieveCard = new ApcValueCard { Title = "달성률", Unit = "%" };
        private readonly ApcValueCard _defectCard = new ApcValueCard { Title = "불량 합계", Unit = "블리스터" };
        private readonly ApcValueCard _speedCard = new ApcValueCard { Title = "기계 속도", Unit = "블리스터/분" };
        private readonly ApcButton _closeButton = Button("실적 마감", ApcButtonVariant.Primary);
        private readonly Label _closeReason = Caption("");
        private readonly ApcInfoStrip _orderStrip = new ApcInfoStrip();
        private readonly ApcComboBox _typeBox = new ApcComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        private readonly ApcNumericBox _qtyBox = new ApcNumericBox { Minimum = -MaxDefectEntry, Maximum = MaxDefectEntry, DecimalPlaces = 0, Increment = 1 };
        private readonly ApcTextBox _reasonBox = new ApcTextBox { MaxLength = 60 };
        private readonly ApcButton _addButton = Button("불량 등록", ApcButtonVariant.Normal);
        private readonly Label _addReason = Caption("");
        private readonly ApcInfoStrip _typeStrip = new ApcInfoStrip();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("PTP 포장 생산 실적")
        {
            _source = source;

            _woScan.Width = S(ScanWidth);
            _badgeScan.Width = S(ScanWidth);
            _woScan.Accepts = c => c.StartsWith("WO-", StringComparison.Ordinal);
            _badgeScan.Accepts = c => c.StartsWith("EMP-", StringComparison.Ordinal);

            _orderStrip.SetItems("제품", "배치 번호", "지시 상태", "시작 시각");
            _typeStrip.SetItems("실링 불량", "포켓 빈칸(비전)", "인쇄 불량", "호일 찢김");
            _orderStrip.Width = Math.Max(_orderStrip.PreferredWidth, S(900));   // 값을 넣은 뒤 Reload에서 다시 맞춘다
            _typeBox.Items.AddRange(new object[] { TypeSeal, TypePrint, TypeFoil });
            _typeBox.Width = S(ScanWidth - 80);
            _qtyBox.Width = S(NumberWidth);
            _reasonBox.Width = S(ReasonWidth);
            _qtyBox.Clear();   // 구독 전에 비운다

            _addButton.Enabled = false;
            _closeButton.Click += (s, e) => CloseJob();
            _addButton.Click += (s, e) => AddDefect();

            _grid.Columns.Add(new ApcLampColumn());
            _grid.Columns.Add("hour", "시간대");
            _grid.Columns.Add("good", "양품(블리스터)");
            _grid.Columns.Add("defect", "불량(블리스터)");
            _grid.Columns.Add("rate", "불량률(%)");
            _grid.Columns.Add("cum", "누계 양품(블리스터)");
            _grid.Columns.Add("note", "비고");
            foreach (DataGridViewColumn c in _grid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            _grid.Columns["note"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["note"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            Reload();

            // 이벤트 구독은 마지막
            _woScan.Scanned += OnWorkOrderScanned;
            _badgeScan.Scanned += OnBadgeScanned;
            _typeBox.SelectedIndexChanged += (s, e) => UpdateAddButton();
            _qtyBox.ValueChanged += (s, e) => UpdateAddButton();
            _reasonBox.TextChanged += (s, e) => UpdateAddButton();
            UpdateAddButton();

            // 도킹: 나중에 추가한 컨트롤이 위. Fill 먼저, 위쪽 줄은 아래에서 위로.
            Body.Controls.Add(Titled("시간대별 실적", _grid));
            Body.Controls.Add(Row(Caption("유형별 누계"), _typeStrip));
            Body.Controls.Add(Row(Caption("유형"), _typeBox, Caption("수량"), _qtyBox, Caption("정정 사유"), _reasonBox, _addButton, _addReason));
            var defectTitle = SectionTitle("불량 입력");
            defectTitle.Dock = DockStyle.Top;
            Body.Controls.Add(defectTitle);
            Body.Controls.Add(Row(_orderStrip));
            Body.Controls.Add(Row(_closeButton, _closeReason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _goodCard, _achieveCard, _defectCard, _speedCard },
                new float[] { 32, 17, 17, 17, 17 }));
            Body.Controls.Add(Row(Caption("작업 지시"), _woScan, Caption("작업자"), _badgeScan, _scanHint));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            _woScan.Attach(form);
            _badgeScan.Attach(form);
        }

        // ---- 스캔 -------------------------------------------------------------

        private void OnWorkOrderScanned(object sender, ScanEventArgs e)
        {
            JobState job = _source.GetJob();
            if (job != null)
            {
                e.Accepted = false;
                WarnAfterScan("진행 중인 작업 지시(" + job.Order.WorkOrder + ")가 있습니다. 먼저 마감하세요.", () => _woScan.Text = job.Order.WorkOrder);
                return;
            }
            if (!Regex.IsMatch(e.Code, PackRules.WorkOrderPattern))
            {
                e.Accepted = false;
                WarnAfterScan("작업 지시 바코드가 아닙니다: " + e.Code, null);
                return;
            }
            OrderLookup found = _source.FindOrder(e.Code);
            if (found.Order == null || found.Order.Status != PackRules.ReleasedStatus)
            {
                e.Accepted = false;
                WarnAfterScan(found.Order == null ? found.Error : "REL(출고됨) 지시만 시작할 수 있습니다. 상태 " + found.Order.Status, null);
                return;
            }
            e.Accepted = true;
            _pending = found.Order;
            _badgeScan.Text = "";
            Reload();
            _badgeScan.Focus();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            JobState job = _source.GetJob();
            if (job == null && _pending == null)
            {
                e.Accepted = false;
                WarnAfterScan("작업 지시를 먼저 스캔하세요.", null);
                return;
            }
            if (!Regex.IsMatch(e.Code, PackRules.BadgePattern) || PackRules.IsQaBadge(e.Code))
            {
                e.Accepted = false;
                WarnAfterScan("작업자 사원증이 아닙니다: " + e.Code, job == null ? (Action)null : () => _badgeScan.Text = job.WorkerBadge);
                return;
            }
            e.Accepted = true;
            if (job == null)
            {
                _source.StartJob(_pending, e.Code);
                _pending = null;
                Reload();
                return;
            }
            string code = e.Code;   // 교대: 확인 뒤 바꾼다(스캔 이벤트 안에서 모달을 열지 않는다)
            BeginInvoke((MethodInvoker)(() =>
            {
                if (ApcDialog.Confirm(FindForm(), "작업자를 " + code + "로 바꿀까요? 교대 기록이 남습니다.", "변경", ApcButtonVariant.Primary))
                    _source.ChangeWorker(code);
                Reload();
            }));
        }

        /// <summary>스캔 처리(빨간 깜빡임)가 끝난 뒤 경고창을 띄우고, 거부된 코드가 칸에 남았으면 되돌린다.</summary>
        private void WarnAfterScan(string message, Action restore)
        {
            BeginInvoke((MethodInvoker)(() =>
            {
                ApcDialog.Warn(FindForm(), message);
                if (restore != null) restore();
            }));
        }

        // ---- 불량 입력 ----------------------------------------------------------

        private static string CodeOf(string type) { return type.Substring(0, 3); }

        private void UpdateAddButton()
        {
            string reason = "";
            if (_source.GetJob() == null) reason = "작업 중이 아님";
            else
            {
                if (_typeBox.SelectedIndex < 0) reason = "유형 선택";
                if (!_qtyBox.HasValue || _qtyBox.Value == 0) reason += (reason.Length > 0 ? " · " : "") + "수량 입력";
                else if (_qtyBox.Value < 0 && _reasonBox.Text.Trim().Length == 0) reason += (reason.Length > 0 ? " · " : "") + "정정 사유 입력";
            }
            _addButton.Enabled = reason.Length == 0;
            _addReason.Text = reason;
        }

        private void AddDefect()
        {
            if (!_qtyBox.HasValue) return;
            int qty = (int)_qtyBox.Value;
            string type = (string)_typeBox.SelectedItem;
            string text = type + " " + (qty > 0 ? "+" : "") + qty + "건을 등록할까요? 등록한 기록은 고치거나 지울 수 없습니다.";
            if (!ApcDialog.Confirm(FindForm(), text, "등록", ApcButtonVariant.Primary)) return;
            _source.AddManualDefect(CodeOf(type), qty, _reasonBox.Text.Trim());
            _typeBox.SelectedIndex = -1;   // 유형·수량은 매번 비운 채로 시작
            _qtyBox.Clear();
            _reasonBox.Text = "";
            Reload();
            UpdateAddButton();
        }

        // ---- 마감 ---------------------------------------------------------------

        private void CloseJob()
        {
            JobState job = _source.GetJob();
            if (job == null) return;
            CounterSnapshot counter = _source.GetCounter();
            DefectCounts defects = _source.GetDefects();
            int good = counter.TotalPunched - defects.Total;
            using (var dlg = new ClosingDialog(job, good, defects, counter.TotalPunched))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                var record = new ResultRecord(job.Order.WorkOrder, job.Order.Batch, good, defects, dlg.WorkerBadge, dlg.QaBadge, job.StartedAt, DateTime.Now);
                bool sent = false;
                for (int i = 0; i < PackRules.SapRetryCount && !sent; i++) sent = _source.SaveResult(record);
                _source.EndJob(sent);
                if (sent) ApcDialog.Alert(FindForm(), "마감했습니다. SAP에 실적을 보냈습니다.");
                else ApcDialog.Warn(FindForm(), "SAP 전송에 " + PackRules.SapRetryCount + "회 실패했습니다. 미전송으로 표시했습니다.");
            }
            Reload();
            UpdateAddButton();
        }

        // ---- 화면 갱신 ------------------------------------------------------------

        private void Reload()
        {
            JobState job = _source.GetJob();
            _woScan.Text = job != null ? job.Order.WorkOrder : (_pending != null ? _pending.WorkOrder : "");
            _badgeScan.Text = job != null ? job.WorkerBadge : "";
            _scanHint.Text = job != null ? "진행 중 · 다른 지시는 마감 후 스캔" : (_pending != null ? "작업자 사원증을 스캔하세요" : "작업 지시 바코드를 스캔하세요");

            OrderInfo order = job != null ? job.Order : _pending;
            _orderStrip.SetValue("제품", order == null ? "" : order.ProductName);
            _orderStrip.SetValue("배치 번호", order == null ? "" : order.Batch);
            _orderStrip.SetValue("지시 상태", order == null ? "" : (order.Status == PackRules.ReleasedStatus ? "출고됨" : order.Status));
            _orderStrip.SetValue("시작 시각", job == null ? "" : job.StartedAt.ToString(job.StartedAt.Date == DateTime.Today ? "HH:mm:ss" : "yyyy-MM-dd HH:mm:ss"));
            _orderStrip.Width = Math.Max(_orderStrip.PreferredWidth, S(900));

            if (job == null) { ShowIdle(); return; }

            CounterSnapshot counter = _source.GetCounter();
            DefectCounts defects = _source.GetDefects();
            int total = counter.TotalPunched;
            int good = total - defects.Total;
            bool over = PackRules.IsOverLimit(defects.Total, total);
            double rate = PackRules.RatePercent(defects.Total, total);
            ShowJudge(counter.Running, over, rate);

            _goodCard.Value = PackRules.Count(good);
            _goodCard.Footer = PackRules.Count(good * job.Order.TabletsPerBlister) + " 정";
            _goodCard.Status = StatusKind.Run;
            _achieveCard.Value = PackRules.Pct(good * (double)job.Order.TabletsPerBlister * 100.0 / job.Order.TargetTablets);
            _achieveCard.Footer = "목표 " + PackRules.Count(job.Order.TargetTablets) + " 정";
            _achieveCard.Status = StatusKind.Run;
            _defectCard.Value = PackRules.Count(defects.Total);
            _defectCard.Footer = "총 펀칭 " + PackRules.Count(total);
            _defectCard.Status = StatusKind.Run;
            _defectCard.ValueStatus = over ? StatusKind.Warn : (StatusKind?)null;

            bool slow = counter.Running && PackRules.IsSlow(counter.SpeedPerMinute, counter.LowSpeedMinutes);
            _speedCard.Value = PackRules.Count(counter.SpeedPerMinute);
            _speedCard.Status = !counter.Running ? StatusKind.Stop : (slow ? StatusKind.Warn : StatusKind.Run);
            _speedCard.Footer = !counter.Running ? "정지 · 정상 " + PackRules.SpeedNormal
                : (slow ? "정상 " + PackRules.SpeedNormal + " · " + counter.LowSpeedMinutes + "분째 저속" : "정상 " + PackRules.SpeedNormal);

            _closeButton.Enabled = !counter.Running;
            _closeReason.Text = counter.Running ? "포장기 운전 중 · 정지 후 마감" : "";

            _typeStrip.SetValue("실링 불량", PackRules.Count(defects.Seal));
            _typeStrip.SetValue("포켓 빈칸(비전)", PackRules.Count(defects.PocketEmpty));
            _typeStrip.SetValue("인쇄 불량", PackRules.Count(defects.Print));
            _typeStrip.SetValue("호일 찢김", PackRules.Count(defects.FoilTear));
            _typeStrip.Width = Math.Max(_typeStrip.PreferredWidth, S(700));

            FillHours();
        }

        private void ShowJudge(bool running, bool over, double rate)
        {
            string rateText = "불량률 " + PackRules.Pct(rate) + " %";
            if (over)
            {
                _judge.Status = StatusKind.Warn; _judge.Text = "불량률 초과";
                _judge.SubText = rateText + " (한도 " + PackRules.DefectLimitText + ") · 마감 시 QA 승인";
            }
            else if (!running)
            {
                _judge.Status = StatusKind.Stop; _judge.Text = "포장기 정지";
                _judge.SubText = rateText + " · 마감할 수 있습니다";
            }
            else
            {
                _judge.Status = StatusKind.Run; _judge.Text = "생산 중";
                _judge.SubText = rateText + " · 한도 " + PackRules.DefectLimitText + " % 이하";
            }
        }

        private void ShowIdle()
        {
            _judge.Status = StatusKind.Stop;
            _judge.Text = _pending == null ? "작업 지시 대기" : "시작 대기";
            _judge.SubText = _pending == null ? "작업 지시 바코드를 스캔하세요" : "작업자 사원증을 스캔하세요";
            foreach (ApcValueCard c in new[] { _goodCard, _achieveCard, _defectCard, _speedCard })
            { c.Value = ""; c.Footer = ""; c.Status = StatusKind.Stop; c.ValueStatus = null; }
            _closeButton.Enabled = false;
            _closeReason.Text = "작업 중인 지시 없음";
            foreach (string n in new[] { "실링 불량", "포켓 빈칸(비전)", "인쇄 불량", "호일 찢김" }) _typeStrip.SetValue(n, "");
            _grid.Rows.Clear();
        }

        private void FillHours()
        {
            _grid.Rows.Clear();
            int cum = 0;
            foreach (HourRow h in _source.GetHourly())
            {
                cum += h.Good;
                int defects = h.Defects.Total;
                int total = h.Good + defects;
                bool over = PackRules.IsOverLimit(defects, total);
                bool pocket = h.Defects.PocketEmpty > 0;
                string note = pocket ? "포켓 빈칸 " + h.Defects.PocketEmpty + "건" : "";
                if (over) note += (note.Length > 0 ? " · " : "") + "불량률 초과";
                int i = _grid.Rows.Add(over || pocket ? StatusKind.Warn : StatusKind.Run, PackRules.HourLabel(h.Start, h.End),
                    PackRules.Count(h.Good), PackRules.Count(defects), PackRules.Pct(PackRules.RatePercent(defects, total)), PackRules.Count(cum), note);
                DataGridViewRow row = _grid.Rows[i];
                if (over) EmphasizeCell(row.Cells["rate"], StatusKind.Warn);
                if (pocket) EmphasizeCell(row.Cells["note"], StatusKind.Warn);
            }
        }

        private static void EmphasizeCell(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }
    }
}
