using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// PTP 포장 라인 생산 실적·불량 관리. 위에서부터: 작업 지시·작업자 → 판정판 + 달성률·불량률 → 실적 마감 →
    /// 속도 경고 → 지시·수량 → 불량 입력·유형별 수량 → 시간대별 실적. 데이터는 IMainViewSource에서만 받는다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly string[] ManualCodes = { "D01", "D03", "D04" };
        private static readonly string[] ManualNames = { "D01 실링 불량", "D03 인쇄 불량", "D04 호일 찢김" };

        private readonly IMainViewSource _source;
        private readonly ApcScanBox _orderScan = new ApcScanBox { Width = S(300), Enabled = false };
        private readonly ApcScanBox _badgeScan = new ApcScanBox { Width = S(200), ScanOnly = true, Enabled = false };
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcValueCard _achieve = Card("달성률", "%", "");
        private readonly ApcValueCard _rate = Card("불량률", "%", "");
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Primary, 150);
        private readonly Label _closeReason = Caption("");
        private readonly ApcNoticeBar _speedBar = new ApcNoticeBar { Status = StatusKind.Warn };
        private readonly ApcInfoStrip _orderStrip = new ApcInfoStrip();
        private readonly ApcInfoStrip _qtyStrip = new ApcInfoStrip();
        private readonly ApcComboBox _type = new ApcComboBox { Width = S(180) };
        private readonly ApcNumericBox _qty = new ApcNumericBox { Minimum = 1, Maximum = 9999, Width = S(130) };
        private readonly ApcButton _add = Button("불량 입력", ApcButtonVariant.Normal, 130);
        private readonly Label _addReason = Caption("");
        private readonly ApcGrid _defects = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ScrollBars = ScrollBars.None };
        private readonly ApcGrid _hourly = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("포장 실적 · PKG-03")
        {
            _source = source;
            _type.Items.AddRange(ManualNames);   // 선택은 비워 둔다 — 작업자가 정한다
            _qty.Clear();

            _orderStrip.SetItems("제품", "배치", "시작");
            _qtyStrip.SetItems("목표(블리스터)", "총 펀칭", "양품", "불량 합계", "양품(정)");

            _defects.Columns.Add("d01", "D01 실링 불량");
            _defects.Columns.Add("d02", "D02 포켓 빈칸 (비전 자동)");
            _defects.Columns.Add("d03", "D03 인쇄 불량");
            _defects.Columns.Add("d04", "D04 호일 찢김");
            _defects.Columns.Add("sum", "불량 합계");
            _hourly.Columns.Add("slot", "시간대");
            _hourly.Columns.Add("good", "양품");
            _hourly.Columns.Add("bad", "불량");
            _hourly.Columns.Add("rate", "불량률(%)");
            _hourly.Columns.Add("cum", "누계 양품");
            _hourly.Columns.Add(new ApcLampColumn { HeaderText = "상태", Name = "state" });
            foreach (DataGridViewColumn c in _defects.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (DataGridViewColumn c in _hourly.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _close.Click += (s, e) => OpenClose();
            _add.Click += (s, e) => AddDefect();

            var scanRow = Row(Caption("작업 지시"), _orderScan, Caption("작업자"), _badgeScan, Caption("진행 중 · 새 지시는 마감 후 스캔"));
            var closeRow = Row(_close, _closeReason);
            var inputRow = Row(Caption("불량 유형"), _type, Caption("수량"), _qty, _add, _addReason);

            // 도킹: Fill 먼저, 그다음 화면 아래쪽 줄부터
            Body.Controls.Add(Titled("시간대별 실적 (블리스터)", _hourly));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(1)), new Control[] { Titled("불량 유형별 수량 (블리스터)", _defects) }));
            Body.Controls.Add(inputRow);
            Body.Controls.Add(Columns(_qtyStrip.Height, new Control[] { _qtyStrip }));
            Body.Controls.Add(Columns(_orderStrip.Height, new Control[] { _orderStrip }));
            Body.Controls.Add(Columns(_speedBar.Height, new Control[] { _speedBar }));
            Body.Controls.Add(closeRow);
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _achieve, _rate }, new[] { 50f, 25f, 25f }));
            Body.Controls.Add(scanRow);

            _type.SelectedIndexChanged += (s, e) => UpdateAddState();   // 이벤트는 마지막에 연결
            _qty.ValueChanged += (s, e) => UpdateAddState();
            Reload();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            _orderScan.Attach(form);   // 비활성 상태로 스캔을 삼켜 스캐너 Enter가 버튼을 누르지 못하게 한다
            _badgeScan.Attach(form);
        }

        /// <summary>데이터 소스에서 다시 읽어 화면을 갱신한다(Refresh는 Control 멤버라 쓰지 않는다).</summary>
        private void Reload()
        {
            var order = _source.GetOrder();
            var c = _source.GetCounters();
            bool over = PackRules.IsOverLimit(c.DefectTotal, c.Punch);
            double rate = PackRules.RatePercent(c.DefectTotal, c.Punch);

            _orderScan.Text = order.OrderNo;
            _badgeScan.Text = order.WorkerId;

            _judge.Status = over ? StatusKind.Warn : StatusKind.Run;
            _judge.Text = over ? "불량률 초과" : "정상 생산";
            _judge.SubText = "불량률 " + PackRules.Percent(rate) + " % (한도 " + PackRules.Percent(PackRules.DefectRateLimitPercent) + ")"
                + (over ? " · 마감 시 QA 승인" : "");
            _achieve.Value = PackRules.Percent(PackRules.AchievePercent(c.Good, order.TargetBlisters));
            _achieve.Footer = PackRules.Count(c.Good) + " / " + PackRules.Count(order.TargetBlisters) + " 블리스터";
            _rate.Value = PackRules.Percent(rate);
            _rate.Status = over ? StatusKind.Warn : StatusKind.Run;
            _rate.Footer = "불량 " + PackRules.Count(c.DefectTotal) + " / 펀칭 " + PackRules.Count(c.Punch);

            bool running = _source.IsMachineRunning();
            _close.Enabled = !running;
            _closeReason.Text = running ? "포장기 운전 중 · 정지 후 마감" : "";

            var speed = _source.GetSpeed();
            bool slow = PackRules.IsSpeedWarning(speed);
            _speedBar.Visible = slow;
            _speedBar.Text = "기계 속도 저하";
            _speedBar.Detail = PackRules.Count(speed.Current) + " 블리스터/분 · 정상 " + PackRules.Count(speed.Normal) + "의 80 % 미만 "
                + speed.LowMinutes + "분째";

            _orderStrip.SetValue("제품", order.MaterialCode + " " + order.MaterialName);
            _orderStrip.SetValue("배치", order.Batch);
            _orderStrip.SetValue("시작", order.StartedAt.ToString("HH:mm:ss"));
            _qtyStrip.SetValue("목표(블리스터)", PackRules.Count(order.TargetBlisters));
            _qtyStrip.SetValue("총 펀칭", PackRules.Count(c.Punch));
            _qtyStrip.SetValue("양품", PackRules.Count(c.Good));
            _qtyStrip.SetValue("불량 합계", PackRules.Count(c.DefectTotal));
            _qtyStrip.SetValue("양품(정)", PackRules.Count((long)c.Good * order.TabletsPerBlister));

            _defects.Rows.Clear();
            _defects.Rows.Add(PackRules.Count(c.Sealing), PackRules.Count(c.VisionReject), PackRules.Count(c.Printing),
                PackRules.Count(c.Foil), PackRules.Count(c.DefectTotal));

            ReloadHourly();
            UpdateAddState();
        }

        private void ReloadHourly()
        {
            _hourly.Rows.Clear();
            long cumulative = 0;
            foreach (HourSlot h in _source.GetHourly())
            {
                cumulative += h.Good;
                bool over = PackRules.IsOverLimit(h.Defects, h.Punch);
                bool vision = h.VisionRejects > 0;
                int row = _hourly.Rows.Add(h.Label, PackRules.Count(h.Good), PackRules.Count(h.Defects),
                    PackRules.Percent(PackRules.RatePercent(h.Defects, h.Punch)), PackRules.Count(cumulative), StateOf(h, over, vision));
                if (over) Emphasize(_hourly.Rows[row].Cells["rate"], StatusKind.Warn);
                if (vision) Emphasize(_hourly.Rows[row].Cells["slot"], StatusKind.Warn);   // 포켓 빈칸이 있는 시간대 강조
            }
        }

        private static ApcLampValue StateOf(HourSlot h, bool over, bool vision)
        {
            var words = new List<string>();
            if (over) words.Add("불량률 초과");
            if (vision) words.Add("포켓 빈칸 " + h.VisionRejects + "건");
            return words.Count == 0 ? new ApcLampValue(StatusKind.Run, "정상") : new ApcLampValue(StatusKind.Warn, string.Join(" · ", words.ToArray()));
        }

        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }

        private void UpdateAddState()
        {
            bool ready = _type.SelectedIndex >= 0 && _qty.HasValue;
            _add.Enabled = ready;
            _addReason.Text = ready ? "" : (_type.SelectedIndex < 0 ? "불량 유형 선택 필요" : "수량 입력 필요");
        }

        private void AddDefect()
        {
            if (_type.SelectedIndex < 0 || !_qty.HasValue) return;
            int qty = (int)_qty.Value;
            string name = ManualNames[_type.SelectedIndex];
            if (!ApcDialog.Confirm(FindForm(), name + " " + qty + "건을 입력합니다. 입력한 불량은 수정할 수 없습니다.", "입력", ApcButtonVariant.Primary)) return;
            _source.AddManualDefect(ManualCodes[_type.SelectedIndex], qty);
            _type.SelectedIndex = -1;
            _qty.Clear();
            Reload();
        }

        private void OpenClose()
        {
            using (var dlg = new CloseDialog(_source, _source.IsMachineRunning()))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.CloseOrder(dlg.WorkerId, dlg.QaId);
                ApcDialog.Alert(FindForm(), "실적을 마감했습니다.");
            }
        }

        private static ApcValueCard Card(string title, string unit, string footer)
        {
            return new ApcValueCard { Title = title, Unit = unit, Footer = footer, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
