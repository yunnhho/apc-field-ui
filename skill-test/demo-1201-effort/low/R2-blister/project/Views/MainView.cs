using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// PTP 포장 실적 화면: 스캔(지시·사원증) → 판정판 → 마감 버튼 → 속도 저하 알림 → 지시 정보 → 집계 카드 → 불량 유형·입력 → 시간대별 실적.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const string OrderPrefix = "WO-";
        private const string BadgePrefix = "EMP-";
        private const string QaPrefix = "EMP-7";
        private const int CorrectionLimit = 99999;

        private readonly IMainViewSource _source;
        private string _pendingOrder = "";

        private readonly ApcScanBox _order = new ApcScanBox { ScanOnly = true, Width = S(250) };
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true, Width = S(250) };
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _achieve = Card("달성률", "%");
        private readonly ApcValueCard _punched = Card("총 펀칭 (블리스터)", "");
        private readonly ApcValueCard _good = Card("양품 (블리스터)", "");
        private readonly ApcValueCard _defect = Card("불량 합계 (블리스터)", "");
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Primary);
        private readonly Label _closeReason = Caption("");
        private readonly ApcNoticeBar _slow = new ApcNoticeBar { Status = StatusKind.Warn };
        private TableLayoutPanel _slowRow;
        private readonly ApcNoticeBar _unsent = new ApcNoticeBar { Status = StatusKind.Alarm };
        private TableLayoutPanel _unsentRow;
        private readonly ApcInfoStrip _info = new ApcInfoStrip();
        private readonly ApcComboBox _type = new ApcComboBox { Width = S(200) };
        private readonly ApcNumericBox _qty = new ApcNumericBox { Width = S(130), Minimum = -CorrectionLimit, Maximum = CorrectionLimit, DecimalPlaces = 0 };
        private readonly ApcTextBox _reason = new ApcTextBox { Width = S(300) };
        private readonly ApcButton _add = Button("불량 입력", ApcButtonVariant.Normal, 130);
        private readonly Label _addReason = Caption("");
        private readonly ApcGrid _types = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
        private readonly ApcGrid _hours = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private Snapshot _snap;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("PTP 포장 실적 · PKG-03")
        {
            _source = source;
            foreach (DefectType t in DefectType.All) if (!t.Auto) _type.Items.Add(t.Display);
            _type.SelectedIndex = 0;
            _qty.Clear();
            _order.Accepts = c => c.StartsWith(OrderPrefix);
            _badge.Accepts = c => c.StartsWith(BadgePrefix);

            _judge.Margin = new Padding(0, 0, S(12), 0);
            _info.SetItems("제품", "배치", "운전", "속도(블리스터/분)");
            _info.Dock = DockStyle.None;
            _info.Width = S(1100);

            _types.Columns.Add("code", "코드");
            _types.Columns.Add("name", "불량 유형");
            _types.Columns.Add("input", "입력");
            _types.Columns.Add("qty", "수량(블리스터)");
            foreach (DataGridViewColumn c in _types.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _hours.Columns.Add(new ApcLampColumn());
            _hours.Columns.Add("slot", "시간대");
            _hours.Columns.Add("good", "양품(블리스터)");
            _hours.Columns.Add("def", "불량(블리스터)");
            _hours.Columns.Add("rate", "불량률(%)");
            _hours.Columns.Add("cum", "누계 양품(블리스터)");
            _hours.Columns.Add("note", "내용");
            for (int i = 1; i < 6; i++) _hours.Columns[i].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            _hours.Columns[6].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _hours.Columns[6].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            _close.Click += (s, e) => CloseOrder();
            _add.Click += (s, e) => AddDefect();
            _slowRow = Columns(S(44), new Control[] { _slow });
            _unsentRow = Columns(S(44), new Control[] { _unsent });

            var inputPanel = new Panel { Dock = DockStyle.Fill };
            inputPanel.Controls.Add(Row(_addReason));
            inputPanel.Controls.Add(Row(Caption("정정 사유"), _reason, _add));
            inputPanel.Controls.Add(Row(Caption("유형"), _type, Caption("수량 (정정은 음수)"), _qty));
            foreach (Control c in inputPanel.Controls) c.Dock = DockStyle.Top;
            inputPanel.Controls.SetChildIndex(inputPanel.Controls[0], 2);   // 첫 줄이 맨 위

            Reload();

            // Fill(시간대 표) 먼저, 위 줄은 아래쪽 것부터
            Body.Controls.Add(Titled("시간대별 실적", _hours));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4)),
                new Control[] { Titled("불량 유형별 수량", _types), Titled("불량 입력 (정정 불가 · 기록 남김)", inputPanel) }, new[] { 50f, 50f }));
            Body.Controls.Add(Row(_info));
            Body.Controls.Add(_unsentRow);
            Body.Controls.Add(_slowRow);
            Body.Controls.Add(Row(_close, _closeReason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _achieve, _punched, _good, _defect }, new[] { 36f, 16f, 16f, 16f, 16f }));
            Body.Controls.Add(Row(Caption("작업 지시"), _order, Caption("작업자"), _badge));
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            _order.Attach(form);
            _badge.Attach(form);
            _order.Scanned += OnOrderScanned;   // Attach 뒤 한 번만 구독
            _badge.Scanned += OnBadgeScanned;
        }

        private void OnOrderScanned(object sender, ScanEventArgs e)
        {
            string error = _source.CheckOrder(e.Code);
            if (error != null) { e.Accepted = false; WarnAfterScan(error); return; }
            _pendingOrder = e.Code;
            Reload();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string error = null;
            if (_snap.Order != null) error = "작업 중에는 사원증을 스캔할 수 없습니다. 작업자는 마감 때 스캔합니다.";
            else if (_pendingOrder.Length == 0) error = "먼저 작업 지시 바코드를 스캔하세요.";
            else if (e.Code.StartsWith(QaPrefix)) error = "QA 사원증은 작업자로 쓸 수 없습니다.";
            else error = _source.StartOrder(_pendingOrder, e.Code);
            if (error != null) { e.Accepted = false; WarnAfterScan(error); return; }
            _pendingOrder = "";
            Reload();
        }

        /// <summary>스캔 처리(빨간 깜빡임)가 끝난 뒤 경고창을 띄우고 칸을 현재 값으로 되돌린다.</summary>
        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => { ApcDialog.Warn(FindForm(), message); Reload(); }));
        }

        private void AddDefect()
        {
            _qty.Commit();
            if (!_qty.HasValue || _qty.Value == 0) { ApcDialog.Warn(FindForm(), "불량 수량을 입력하세요."); _qty.Focus(); return; }
            if (_qty.Value < 0 && _reason.Text.Trim().Length == 0) { ApcDialog.Warn(FindForm(), "음수 정정에는 사유가 필요합니다."); _reason.Focus(); return; }
            string code = _type.SelectedItem.ToString().Substring(0, 3);
            int qty = (int)_qty.Value;
            string text = _type.SelectedItem + " " + (qty > 0 ? "+" : "") + qty + " 블리스터를 입력할까요? 저장 후 수정할 수 없습니다.";
            if (!ApcDialog.Confirm(FindForm(), text, "입력", ApcButtonVariant.Primary)) return;
            string error = _source.AddDefect(code, qty, _reason.Text.Trim());
            if (error != null) { ApcDialog.Warn(FindForm(), error); return; }
            _qty.Clear();
            _reason.Text = "";
            Reload();
        }

        private void CloseOrder()
        {
            using (var dlg = new CloseDialog(_snap, _snap.Running))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                string error = _source.CloseOrder(dlg.Worker, dlg.Qa);
                if (error != null) ApcDialog.Warn(FindForm(), error);
                else ApcDialog.Alert(FindForm(), "실적을 마감하고 SAP로 전송했습니다.");
            }
            Reload();
        }

        private void Reload()
        {
            _snap = _source.GetSnapshot();
            WorkOrder o = _snap.Order;
            _order.Text = o != null ? o.OrderNo : _pendingOrder;
            _badge.Text = o != null ? _snap.Worker : "";
            ShowJudge();
            ShowCards();
            ShowButtons();
            ShowInfo();
            ShowTables();
        }

        private void ShowJudge()
        {
            WorkOrder o = _snap.Order;
            if (o == null)
            {
                bool pending = _pendingOrder.Length > 0;
                _judge.Status = StatusKind.Stop;
                _judge.Text = pending ? "사원증 스캔 대기" : "작업 지시 대기";
                _judge.SubText = pending ? _pendingOrder + " · 작업자 사원증을 스캔하세요" : "작업 지시 바코드를 스캔하세요";
                return;
            }
            int punched = _snap.Punched, defects = _snap.DefectTotal, pocket = _snap.DefectOf(1);
            bool over = Judgement.OverLimit(defects, punched);
            string limit = "한도 " + Judgement.Pct(Judgement.RateLimitPercent) + " %";
            _judge.Status = over ? StatusKind.Warn : StatusKind.Run;
            _judge.Text = "불량률 " + Judgement.Pct(Judgement.Rate(defects, punched)) + " %";
            _judge.SubText = (over ? limit + " 초과" : limit + " 이내") + (pocket > 0 ? " · 포켓 빈칸 " + pocket + "건" : "");
        }

        private void ShowCards()
        {
            WorkOrder o = _snap.Order;
            if (o == null)
            {
                foreach (ApcValueCard c in new[] { _achieve, _punched, _good, _defect }) { c.Value = ""; c.Footer = ""; c.Status = StatusKind.Stop; c.ValueStatus = null; }
                return;
            }
            int punched = _snap.Punched, good = _snap.Good, defects = _snap.DefectTotal, pocket = _snap.DefectOf(1);
            _achieve.Value = Judgement.Pct(100.0 * good / o.TargetBlisters);
            _achieve.Footer = "목표 " + Judgement.Qty(o.TargetTablets) + " 정";
            _punched.Value = Judgement.Qty(punched);
            _punched.Footer = Judgement.Qty(punched * o.TabletsPerBlister) + " 정";
            _good.Value = Judgement.Qty(good);
            _good.Footer = Judgement.Qty(good * o.TabletsPerBlister) + " 정";
            _defect.Value = Judgement.Qty(defects);
            _defect.Footer = "수동 " + Judgement.Qty(defects - pocket) + " · 비전 " + Judgement.Qty(pocket);
            foreach (ApcValueCard c in new[] { _achieve, _punched, _good, _defect }) c.Status = _snap.Running ? StatusKind.Run : StatusKind.Stop;
            _defect.ValueStatus = Judgement.OverLimit(defects, punched) ? StatusKind.Warn : (StatusKind?)null;
        }

        private void ShowButtons()
        {
            string closeReason = _snap.Order == null ? "진행 중인 작업 지시 없음"
                               : _snap.Running ? "포장기 운전 중 · 정지 후 마감" : "";
            _close.Enabled = closeReason.Length == 0;
            _closeReason.Text = closeReason;

            bool active = _snap.Order != null;
            _add.Enabled = active;
            _addReason.Text = active ? "" : "작업 시작 전 · 불량 입력 불가";
        }

        private void ShowInfo()
        {
            WorkOrder o = _snap.Order;
            _info.SetValue("제품", o == null ? "" : o.Material + " " + o.ProductName);
            _info.SetValue("배치", o == null ? "" : o.Batch);
            _info.SetValue("운전", o == null ? "" : (_snap.Running ? "운전 중" : "정지"));
            _info.SetValue("속도(블리스터/분)", o == null ? "" : _snap.SpeedPerMin.ToString());
            bool unsent = _snap.UnsentOrderNo.Length > 0;
            _unsentRow.Visible = unsent;
            _unsent.Text = "미전송 실적 " + _snap.UnsentOrderNo;
            _unsent.Detail = "SAP 전송 실패 · 재시도 3회 후 미전송 처리";
            _info.Width = Math.Max(_info.PreferredWidth, S(1100));

            bool slow = o != null && _snap.Running && Judgement.IsSlow(_snap.SpeedPerMin, _snap.SlowMinutes);
            _slowRow.Visible = slow;
            if (!slow) return;
            _slow.Text = "기계 속도 저하 " + _snap.SpeedPerMin + " 블리스터/분";
            _slow.Detail = "정상 " + Judgement.NormalSpeed + "의 80 % 미만 · " + _snap.SlowMinutes + "분째";
        }

        private void ShowTables()
        {
            _types.Rows.Clear();
            for (int i = 0; i < DefectType.All.Length; i++)
            {
                DefectType t = DefectType.All[i];
                _types.Rows.Add(t.Code, t.Name, t.Auto ? "비전 자동" : "작업자", _snap.Order == null ? "" : Judgement.Qty(_snap.DefectOf(i)));
            }

            _hours.Rows.Clear();
            int cum = 0;
            foreach (HourSlot s in _snap.Slots)
            {
                cum += s.Good;
                bool over = Judgement.OverLimit(s.DefectTotal, s.Punched);
                bool pocket = s.PocketEmpty > 0;
                string note = pocket && over ? "포켓 빈칸 " + s.PocketEmpty + "건 · 불량률 초과"
                            : pocket ? "포켓 빈칸 " + s.PocketEmpty + "건"
                            : over ? "불량률 초과" : "정상";
                int row = _hours.Rows.Add(over || pocket ? StatusKind.Warn : StatusKind.Run, s.Label, Judgement.Qty(s.Good), Judgement.Qty(s.DefectTotal),
                    s.Punched == 0 ? "" : Judgement.Pct(Judgement.Rate(s.DefectTotal, s.Punched)), Judgement.Qty(cum), note);
                if (!over && !pocket) continue;
                var style = _hours.Rows[row].Cells[6].Style;
                style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
                style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
            }
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
