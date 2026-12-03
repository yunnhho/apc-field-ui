using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ShipPalletCheck.Data;

namespace ShipPalletCheck.Dialogs
{
    /// <summary>
    /// 출하 마감 dialog: 지시·납품처·팔레트 수·마감까지 남은 시간·품목별 박스(지시/출하)를 읽기 전용으로 보여 준다.
    /// 열린 팔레트가 있으면 마감 불가, 부분 출하(지시 수량 미달)면 반장 사원증(EMP-8) 필요. 막힌 이유는 전부 마감 버튼 왼쪽에 적는다.
    /// 앞 단계(팔레트 마감, 부분 출하)의 상태는 화면이 넘긴 값 — 여기서 바꿀 수 없다.
    /// 매개변수 없는 생성자는 render용 샘플 — 열린 팔레트 + 부분 출하 + 사원증 없음 상태로 시작.
    /// </summary>
    internal sealed class ShipCloseDialog : ApcForm
    {
        private const int DialogWidth = 880;
        private readonly ShipCloseInfo _info;
        private readonly bool _partial;
        private readonly Func<string, string, ActionResult> _close;
        private readonly ApcScanBox _worker = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _foreman = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "출하 마감", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public ShipCloseDialog() : this(new SampleMainViewSource()) { }

        private ShipCloseDialog(IMainViewSource s) : this(s.GetShipCloseInfo(), s.CloseShipment) { }

        public ShipCloseDialog(ShipCloseInfo info, Func<string, string, ActionResult> close)
        {
            _info = info; _close = close;
            ShipOrder order = info.Order;
            _partial = order.Items.Any(i => i.ScannedBoxes < i.OrderBoxes);
            SetupDialog("출하 마감", DialogWidth);

            StatusKind status; bool late;
            string remaining = ShipRules.Remaining(info.Now, order.DueTime, out status, out late);
            var head = new ApcInfoStrip();
            head.SetItems("출하 지시", "납품처", "팔레트", late ? "마감 지연" : "남은 시간");
            head.SetValue("출하 지시", order.OrderNo);
            head.SetValue("납품처", order.CustomerName);
            head.SetValue("팔레트", info.PalletCount + "개");
            head.SetValue(late ? "마감 지연" : "남은 시간", remaining + " · 마감 " + order.DueTime.ToString("HH:mm"));

            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(order.Items.Count) };
            grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            grid.Columns.Add("part", "품번");
            grid.Columns.Add("name", "품명");
            grid.Columns.Add("order", "지시 박스");
            grid.Columns.Add("done", "출하 박스");
            grid.Columns.Add("short", "부족 박스");
            grid.Columns["name"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["name"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.Columns["name"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (ShipItem i in order.Items)
            {
                var state = i.RemainingBoxes == 0 ? new ApcLampValue(StatusKind.Run, "충족") : new ApcLampValue(StatusKind.Warn, "부족");
                grid.Rows.Add(state, i.PartNo, i.Name, ShipRules.Count(i.OrderBoxes), ShipRules.Count(i.ScannedBoxes), ShipRules.Count(i.RemainingBoxes));
            }

            AddContent(head);
            AddContent(SectionTitle("품목별 박스 (지시 / 출하)"));
            AddContent(grid);
            _worker.Accepts = ShipRules.IsWorker;
            _foreman.Accepts = ShipRules.IsForeman;
            _worker.Attach(this);
            _foreman.Attach(this);
            _foreman.Enabled = _partial && ShipRules.PartialShipAllowed;
            AddFieldRow("작업자 사원증", _worker);
            AddFieldRow("반장 사원증", _foreman);

            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            UpdateBlocks();

            _worker.Scanned += OnBadgeScanned;
            _foreman.Scanned += OnBadgeScanned;
            _confirm.Click += (s, e) => Confirm();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            var box = (ApcScanBox)sender;
            e.Accepted = box.Accepts(e.Code);
            if (!e.Accepted) BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "사원증이 맞지 않습니다: " + e.Code)));
            UpdateBlocks();
        }

        /// <summary>안 맞는 조건을 전부 적는다.</summary>
        private void UpdateBlocks()
        {
            var reasons = new List<string>();
            if (_info.OpenPalletNo != null) reasons.Add("열린 팔레트 " + _info.OpenPalletNo + " 마감 필요");
            if (_partial && _foreman.Text.Length == 0) reasons.Add("부분 출하 · 반장 사원증 필요");
            if (_worker.Text.Length == 0) reasons.Add("작업자 사원증 필요");
            _confirm.Enabled = reasons.Count == 0;
            _note.Text = string.Join(" · ", reasons.ToArray());
            _note.ForeColor = _info.OpenPalletNo != null ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void Confirm()
        {
            if (!ApcDialog.Confirm(this, _info.Order.OrderNo + " 출하를 마감할까요?", "마감", ApcButtonVariant.Primary)) return;
            ActionResult r = _close(_worker.Text, _foreman.Text);
            if (!r.Applied) { ApcDialog.Warn(this, r.Message); return; }
            if (r.Ok) ApcDialog.Alert(this, "출하 마감 완료 · " + r.Message);
            else ApcDialog.Warn(this, "ERP 전송 실패(3회 재시도) · 미전송으로 저장했습니다. 출하 이력에서 재전송하세요.");
            DialogResult = DialogResult.OK;
        }
    }
}
