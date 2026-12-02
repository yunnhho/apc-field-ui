using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>메인 화면. 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).</summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly string[] InputCodes = { "D01", "D03", "D04" };   // D02는 비전 자동
        private static readonly string[] CorrectionReasons = { "수량 입력 착오", "유형 선택 착오", "중복 입력" };

        private readonly IMainViewSource _source;
        private readonly ApcScanBox _scanOrder = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("WO-") };
        private readonly ApcScanBox _scanBadge = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("EMP-") };
        private readonly ApcInfoStrip _orderInfo = new ApcInfoStrip();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _good = Card("양품 (블리스터)", "");
        private readonly ApcValueCard _rate = Card("불량률", "%");
        private readonly ApcValueCard _achieve = Card("달성률", "%");
        private readonly ApcValueCard _speed = Card("기계 속도 (블리스터/분)", "");
        private readonly ApcComboBox _type = new ApcComboBox();
        private readonly ApcNumericBox _qty = new ApcNumericBox { Minimum = -9999, Maximum = 9999, Increment = 1 };
        private readonly ApcComboBox _reason = new ApcComboBox();
        private readonly ApcButton _register = Button("불량 등록", ApcButtonVariant.Primary);
        private readonly Label _registerNote = Caption("");
        private readonly ApcInfoStrip _typeCounts = new ApcInfoStrip();
        private readonly ApcGrid _grid = new ApcGrid { ReadOnly = true };
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Normal);
        private readonly Label _closeNote = Caption("");
        private WorkOrder _pending;   // 지시는 스캔했고 사원증을 기다리는 중

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("PTP 포장 생산 실적")
        {
            _source = source;
            _scanOrder.Width = S(220);
            _scanBadge.Width = S(180);
            foreach (string code in InputCodes) _type.Items.Add(code + " " + DefectCodes.NameOf(code));
            _type.SelectedIndex = 0;
            _type.Width = S(170);
            _qty.Width = S(130);
            _qty.Clear();
            _reason.Items.AddRange(CorrectionReasons);
            _reason.Width = S(190);
            _reason.Enabled = false;
            _typeCounts.SetItems("실링 불량", "포켓 빈칸(비전)", "인쇄 불량", "호일 찢김");
            _orderInfo.SetItems("제품", "배치");

            _grid.Columns.Add("hour", "시간대");
            _grid.Columns.Add("good", "양품(블리스터)");
            _grid.Columns.Add("bad", "불량(블리스터)");
            _grid.Columns.Add("rate", "불량률(%)");
            _grid.Columns.Add("cum", "누계 양품(블리스터)");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            var closeTitled = Titled("시간대별 실적", _grid, _closeNote, _close);
            Body.Controls.Add(closeTitled);
            Body.Controls.Add(Row(Caption("불량 유형별(블리스터)"), _typeCounts));
            Body.Controls.Add(Row(Caption("유형"), _type, Caption("수량(블리스터, 정정은 −)"), _qty, Caption("정정 사유"), _reason, _register, _registerNote));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge, _good, _rate, _achieve, _speed }, new[] { 33f, 19f, 14f, 14f, 20f }));
            Body.Controls.Add(Row(Caption("작업 지시"), _scanOrder, Caption("사원증"), _scanBadge, _orderInfo));

            _scanOrder.Scanned += OnOrderScanned;
            _scanBadge.Scanned += OnBadgeScanned;
            _qty.ValueChanged += (s, e) => UpdateRegister();
            _type.SelectedIndexChanged += (s, e) => UpdateRegister();
            _reason.SelectedIndexChanged += (s, e) => UpdateRegister();
            _register.Click += (s, e) => RegisterDefect();
            _close.Click += (s, e) => CloseWork();
            Reload();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            _scanOrder.Attach(form);
            _scanBadge.Attach(form);
        }

        // ---- 스캔 -------------------------------------------------------------

        private void OnOrderScanned(object sender, ScanEventArgs e)
        {
            string error = null;
            WorkOrder order = null;
            if (_source.GetSession() != null) error = "진행 중인 작업 지시가 있습니다. 먼저 마감하세요.";
            else if (!PackRules.IsOrderCode(e.Code)) error = "작업 지시 바코드 형식이 아닙니다: " + e.Code;
            else order = _source.FindOrder(e.Code, out error);
            if (order == null) { e.Accepted = false; WarnAfterScan(error); return; }
            _pending = order;
            Reload();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            string error = null;
            var session = _source.GetSession();
            if (session == null && _pending == null) error = "작업 지시를 먼저 스캔하세요.";
            else if (!PackRules.IsBadge(e.Code)) error = "사원증 바코드 형식이 아닙니다: " + e.Code;
            if (error != null) { e.Accepted = false; WarnAfterScan(error); return; }
            if (session != null) { ChangeOperatorAfterScan(session, e.Code); return; }   // 교대: 진행 중에도 새 사원증으로 작업자 변경
            _source.StartWork(_pending, e.Code);
            _pending = null;
            Reload();
        }

        /// <summary>교대 시 작업자 변경: 확인창 한 번(스캔 처리가 끝난 뒤). 취소하면 기존 작업자로 되돌린다. 이력은 데이터 쪽이 남긴다.</summary>
        private void ChangeOperatorAfterScan(WorkSession session, string badge)
        {
            if (badge == session.OperatorBadge) return;
            BeginInvoke((MethodInvoker)(() =>
            {
                if (ApcDialog.Confirm(FindForm(), "작업자를 " + session.OperatorBadge + "에서 " + badge + "(으)로 바꿀까요?", "변경", ApcButtonVariant.Primary))
                    _source.ChangeOperator(badge);
                Reload();
            }));
        }

        /// <summary>스캔 처리가 끝난 뒤 경고창을 띄운다 — 스캔 이벤트 안에서 모달을 열지 않는다.</summary>
        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        // ---- 불량 입력 --------------------------------------------------------

        private string SelectedCode { get { return InputCodes[_type.SelectedIndex]; } }

        /// <summary>등록을 막는 이유. 막을 것이 없으면 null.</summary>
        private string RegisterBlock()
        {
            if (_source.GetSession() == null) return "작업 시작 전 · 지시와 사원증 스캔";
            if (!_qty.HasValue) return "수량 입력 필요";
            if (_qty.Value == 0) return "0은 등록할 수 없음";
            if (_qty.Value > 0) return null;
            if (_reason.SelectedIndex < 0) return "정정 사유 선택 필요";
            int current = _source.GetTotals().Defect(SelectedCode);
            if (-_qty.Value > current) return "정정 수량이 누계 " + PackRules.Count(current) + " 초과";
            return null;
        }

        private void UpdateRegister()
        {
            bool negative = _qty.HasValue && _qty.Value < 0;
            _reason.Enabled = negative;
            if (!negative) _reason.SelectedIndex = -1;
            string block = RegisterBlock();
            _register.Enabled = block == null;
            _registerNote.Text = block ?? "";
        }

        private void RegisterDefect()
        {
            if (RegisterBlock() != null) return;
            int qty = (int)_qty.Value;
            string reason = qty < 0 ? (string)_reason.SelectedItem : "";
            string text = DefectCodes.NameOf(SelectedCode) + " " + PackRules.Count(qty) + " 블리스터를 등록할까요? 등록 후에는 수정할 수 없습니다.";
            if (!ApcDialog.Confirm(FindForm(), text)) return;
            _source.AddDefect(SelectedCode, qty, reason);
            _qty.Clear();
            Reload();
        }

        // ---- 마감 -------------------------------------------------------------

        private void CloseWork()
        {
            var session = _source.GetSession();
            var machine = _source.ReadMachine();
            if (session == null || machine.Running) return;
            var totals = _source.GetTotals();
            using (var dlg = new CloseResultDialog(session, totals, machine.Running))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                bool sent = _source.SubmitResult(dlg.WorkerBadge, dlg.QaBadge);
                if (sent) ApcDialog.Alert(FindForm(), "실적을 SAP에 저장했습니다.");
                else ApcDialog.Warn(FindForm(), "SAP 저장에 실패했습니다(" + PackRules.SubmitRetries + "회 재시도). 미전송으로 남겼습니다.");
            }
            Reload();
        }

        // ---- 화면 갱신 --------------------------------------------------------

        private void Reload()
        {
            var session = _source.GetSession();
            var machine = _source.ReadMachine();
            var totals = _source.GetTotals();
            ShowOrder(session);
            ShowJudge(session, totals);
            ShowCards(session, machine, totals);
            ShowHours(session);
            ShowTypeCounts(session, totals);
            ShowClose(session, machine);
            UpdateRegister();
        }

        private void ShowOrder(WorkSession session)
        {
            WorkOrder order = session != null ? session.Order : _pending;
            if (session == null && _pending == null) { _scanOrder.Clear(); _scanBadge.Clear(); }
            else if (session != null) { _scanOrder.Text = order.OrderNo; _scanBadge.Text = session.OperatorBadge; }
            else _scanOrder.Text = order.OrderNo;
            _orderInfo.SetValue("제품", order != null ? order.Maktx : "");
            _orderInfo.SetValue("배치", order != null ? order.Charg : "");
            _orderInfo.Width = _orderInfo.PreferredWidth;
        }

        private void ShowJudge(WorkSession session, ProductionTotals totals)
        {
            if (session == null)
            {
                _judge.Text = "READY";
                _judge.Status = StatusKind.Stop;
                _judge.SubText = _pending == null ? "작업 지시를 스캔하세요" : "작업자 사원증을 스캔하세요";
                return;
            }
            bool over = PackRules.IsOverLimit(totals.DefectTotal, totals.Punched);
            string head = "불량률 " + PackRules.FormatRate(totals.DefectTotal, totals.Punched) + " % (한도 " + PackRules.DefectLimitPercent.ToString("0.0") + ")";
            string cause = PocketBlankHour();
            _judge.Text = over ? "경고" : "정상";
            _judge.Status = over ? StatusKind.Warn : StatusKind.Run;
            _judge.SubText = cause != null ? head + " · 포켓 빈칸 " + cause : head;
        }

        /// <summary>포켓 빈칸이 가장 많은 시간대(없으면 null) — 이물·결품 추적용.</summary>
        private string PocketBlankHour()
        {
            string label = null; int max = 0;
            foreach (HourRow h in _source.GetHourly()) if (h.PocketBlank > max) { max = h.PocketBlank; label = h.Label; }
            return label;
        }

        private void ShowCards(WorkSession session, MachineStatus machine, ProductionTotals totals)
        {
            if (session == null)
            {
                foreach (var c in new[] { _good, _rate, _achieve, _speed }) { c.Value = ""; c.Footer = ""; c.Status = StatusKind.Stop; }
                return;
            }
            WorkOrder order = session.Order;
            StatusKind progress = machine.Running ? StatusKind.Run : StatusKind.Stop;
            _good.Value = PackRules.Count(totals.Good);
            _good.Footer = PackRules.Count(totals.Good * order.TabletsPerBlister) + " 정";
            _good.Status = progress;
            bool over = PackRules.IsOverLimit(totals.DefectTotal, totals.Punched);
            _rate.Value = PackRules.FormatRate(totals.DefectTotal, totals.Punched);
            _rate.Footer = "불량 " + PackRules.Count(totals.DefectTotal) + " 블리스터";
            _rate.Status = over ? StatusKind.Warn : StatusKind.Run;
            _achieve.Value = (totals.Good * 100m / order.TargetBlisters).ToString("0.0");
            _achieve.Footer = "목표 " + PackRules.Count(order.TargetTablets) + " 정";
            _achieve.Status = progress;
            _speed.Value = machine.Running ? machine.SpeedPerMinute.ToString() : "";
            _speed.Footer = PackRules.IsSlowWarning(machine) ? "정상의 80 % 미만 · " + machine.SlowMinutes + "분째" : "정상 " + PackRules.NormalSpeed;
            _speed.Status = !machine.Running ? StatusKind.Stop : PackRules.IsSlowWarning(machine) ? StatusKind.Warn : StatusKind.Run;
        }

        private void ShowHours(WorkSession session)
        {
            _grid.Rows.Clear();
            if (session == null) return;
            foreach (HourRow h in _source.GetHourly())
            {
                bool over = PackRules.IsOverLimit(h.Defect, h.Punched);
                StatusKind kind = h.PocketBlank > 0 || over ? StatusKind.Warn : StatusKind.Run;
                string word = h.PocketBlank > 0 ? "포켓 빈칸 " + PackRules.Count(h.PocketBlank) + "건" : over ? "불량률 한도 초과" : "정상";
                int row = _grid.Rows.Add(h.Label, PackRules.Count(h.Good), PackRules.Count(h.Defect), PackRules.FormatRate(h.Defect, h.Punched),
                    PackRules.Count(h.CumulativeGood), new ApcLampValue(kind, word));
                if (over) Emphasize(_grid.Rows[row].Cells[3], StatusKind.Warn);
                if (h.PocketBlank > 0) Emphasize(_grid.Rows[row].Cells[2], StatusKind.Warn);
            }
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }

        private void ShowTypeCounts(WorkSession session, ProductionTotals totals)
        {
            string[] names = { "실링 불량", "포켓 빈칸(비전)", "인쇄 불량", "호일 찢김" };
            for (int i = 0; i < names.Length; i++)
                _typeCounts.SetValue(names[i], session == null ? "" : PackRules.Count(totals.Defect(DefectCodes.All[i])));
            _typeCounts.Width = _typeCounts.PreferredWidth;
        }

        private void ShowClose(WorkSession session, MachineStatus machine)
        {
            _close.Enabled = session != null && !machine.Running;
            _closeNote.Text = session == null ? "진행 중인 지시 없음" : machine.Running ? "포장기 운전 중 · 정지 후 마감" : "";
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
