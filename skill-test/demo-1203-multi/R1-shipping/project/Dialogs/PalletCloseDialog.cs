using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ShipPalletCheck.Data;

namespace ShipPalletCheck.Dialogs
{
    /// <summary>
    /// 팔레트 마감 dialog: 팔레트·납품처·박스 수·품번별 박스 수·중량을 읽기 전용으로 보여 주고, 사원증 스캔 + 중량 범위 안이면 마감·라벨 발행.
    /// 막힌 이유(중량 밖·저울 불안정·사원증 없음)는 마감 버튼 왼쪽에 전부 적는다.
    /// 값은 화면이 넘긴다. 마감·재발행 동작은 화면이 넘긴 함수로 실행한다(자체 데이터 인터페이스 없음).
    /// 매개변수 없는 생성자는 render용 샘플 — 중량 밖 + 사원증 없음 상태로 시작.
    /// </summary>
    internal sealed class PalletCloseDialog : ApcForm
    {
        private const int DialogWidth = 820;
        private readonly PalletInfo _pallet;
        private readonly ScaleReading _scale;
        private readonly Func<string, ActionResult> _close;
        private readonly Func<ActionResult> _reprint;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "마감·라벨 발행", Variant = ApcButtonVariant.Primary };
        private readonly ApcButton _cancel = new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel };
        private readonly ApcButton _reprintButton = new ApcButton { Text = "라벨 재발행", Visible = false };
        private readonly Label _note;
        private bool _closed;

        public PalletCloseDialog() : this(new SampleMainViewSource()) { }

        private PalletCloseDialog(IMainViewSource s) : this(s.GetOpenPallet(), s.ReadScale(), s.ClosePallet, s.ReprintLabel) { }

        public PalletCloseDialog(PalletInfo pallet, ScaleReading scale, Func<string, ActionResult> close, Func<ActionResult> reprint)
        {
            _pallet = pallet; _scale = scale; _close = close; _reprint = reprint;
            SetupDialog("팔레트 마감", DialogWidth);

            decimal calc = pallet.CalcKg, diff = ShipRules.DiffPercent(scale.Kg, calc);
            var head = new ApcInfoStrip();
            head.SetItems("팔레트", "납품처", "박스 수");
            head.SetValue("팔레트", pallet.PalletNo);
            head.SetValue("납품처", pallet.CustomerName);
            head.SetValue("박스 수", pallet.BoxCount + " / " + ShipRules.MaxBoxesPerPallet);
            var weight = new ApcInfoStrip();
            weight.SetItems("계산 중량(kg)", "실측 중량(kg)", "차이(%)", "허용(%)");
            weight.SetValue("계산 중량(kg)", ShipRules.Kg(calc));
            weight.SetValue("실측 중량(kg)", ShipRules.Kg(scale.Kg));
            weight.SetValue("차이(%)", ShipRules.SignedPct(diff));
            weight.SetValue("허용(%)", ShipRules.Tolerance);

            var parts = pallet.BoxPartNos.GroupBy(p => p).OrderBy(g => g.Key).ToList();
            var grid = new ApcGrid { ReadOnly = true, Height = ApcGrid.HeightForRows(Math.Max(1, parts.Count)) };
            grid.Columns.Add("part", "품번");
            grid.Columns.Add("name", "품명");
            grid.Columns.Add("boxes", "박스 수");
            grid.Columns["name"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns["name"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.Columns["name"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
            foreach (var g in parts) grid.Rows.Add(g.Key, pallet.NameByPart[g.Key], ShipRules.Count(g.Count()));

            AddContent(head);
            AddContent(weight);
            AddContent(SectionTitle("품번별 박스 수"));
            AddContent(grid);
            _badge.Accepts = ShipRules.IsWorker;
            _badge.Attach(this);
            AddFieldRow("작업자 사원증", _badge);

            _note = SetFooterNote("");
            SetFooter(_cancel, _confirm, _reprintButton);
            UpdateBlocks();

            _badge.Scanned += OnBadgeScanned;
            _confirm.Click += (s, e) => Confirm();
            _reprintButton.Click += (s, e) => Reprint();
        }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            e.Accepted = ShipRules.IsWorker(e.Code);
            if (!e.Accepted) BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, "작업자 사원증(EMP-)이 아닙니다: " + e.Code)));
            UpdateBlocks();
        }

        /// <summary>안 맞는 조건을 전부 적는다(첫 번째만이 아니라).</summary>
        private void UpdateBlocks()
        {
            if (_closed) return;
            decimal diff = ShipRules.DiffPercent(_scale.Kg, _pallet.CalcKg);
            bool unstable = !_scale.Stable && _scale.UnstableSeconds >= ShipRules.UnstableSecondsLimit;
            bool weightOk = ShipRules.WeightOk(_scale.Kg, _pallet.CalcKg);
            var reasons = new System.Collections.Generic.List<string>();
            if (unstable) reasons.Add("저울 불안정 " + _scale.UnstableSeconds + "초");
            else if (!weightOk) reasons.Add("중량 차이 " + ShipRules.SignedPct(diff) + " % (허용 " + ShipRules.Tolerance + " %)");
            if (_badge.Text.Length == 0) reasons.Add("사원증 스캔 필요");
            _confirm.Enabled = reasons.Count == 0;
            _note.Text = string.Join(" · ", reasons.ToArray());
            _note.ForeColor = unstable || !weightOk ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void Confirm()
        {
            ActionResult r = _close(_badge.Text);
            if (r.Ok) { DialogResult = DialogResult.OK; return; }
            if (!r.Applied) { ApcDialog.Warn(this, r.Message); return; }
            // 팔레트는 마감됐지만 라벨 프린터 오류 → 재발행
            _closed = true;
            _confirm.Enabled = false;
            _reprintButton.Visible = true;
            _cancel.Text = "닫기";
            _note.Text = "팔레트 마감됨 · " + r.Message + " · 라벨 재발행";
            _note.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
        }

        private void Reprint()
        {
            ActionResult r = _reprint();
            if (r.Ok) DialogResult = DialogResult.OK;
            else _note.Text = "팔레트 마감됨 · " + r.Message + " · 라벨 재발행";
        }
    }
}
