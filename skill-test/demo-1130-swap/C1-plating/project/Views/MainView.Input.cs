using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>Lot 투입 처리: 도금조 선택 → 랙 스캔 → Lot 스캔(1~3개) → [투입 확인].</summary>
    internal sealed partial class MainView
    {
        private static readonly Regex RackPattern = new Regex(@"^RK-\d{3}$");
        private static readonly Regex LotPattern = new Regex(@"^P\d{11}$");

        private readonly ApcComboBox _tankCombo = new ApcComboBox();
        private readonly ApcScanBox _rack = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _lot = new ApcScanBox { ScanOnly = true };
        private readonly ApcGrid _lotGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
        private readonly ApcInfoStrip _preview = new ApcInfoStrip();
        private ApcButton _confirm;
        private ApcButton _clear;
        private readonly Label _blockReason = Caption("");
        private string _rackCode;
        private readonly List<LotInfo> _scannedLots = new List<LotInfo>();

        private void BuildInputControls()
        {
            for (int i = 1; i <= PlatingRules.TankCount; i++) _tankCombo.Items.Add(i + "조");
            _tankCombo.SelectedIndex = 0;
            _tankCombo.Width = S(100);
            _rack.Width = S(170);
            _rack.Accepts = c => c.StartsWith("RK-");
            _lot.Width = S(200);
            _lot.Accepts = c => c.StartsWith("P");
            _lotGrid.Columns.Add(new ApcLampColumn { HeaderText = "확인" });
            _lotGrid.Columns.Add("lot", "Lot No.");
            _lotGrid.Columns.Add("code", "제품 코드");
            _lotGrid.Columns.Add("spec", "사양");
            _lotGrid.Columns.Add("panels", "판넬 수");
            foreach (DataGridViewColumn c in _lotGrid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _preview.SetItems("사양", "판넬 (장)", "면적 (dm²)", "전류 SV (A)", "시간 (분)");
            _preview.Width = _preview.PreferredWidth;
            _confirm = Button("투입 확인", ApcButtonVariant.Primary, 130);
            _clear = Button("입력 지우기", ApcButtonVariant.Normal, 120);
        }

        /// <summary>투입 줄: 판정판 바로 아래 한 줄(투입 조 · 랙 · Lot 스캔 · 지우기 · [투입 확인] + 막힌 이유).</summary>
        private FlowLayoutPanel BuildInputRow()
        {
            return Row(Caption("투입 조"), _tankCombo, Caption("랙"), _rack, Caption("Lot (최대 3개)"), _lot, _clear, _confirm, _blockReason);
        }

        /// <summary>오른쪽 그룹: 계산 미리보기 + 스캔한 Lot 확인 표(남는 높이를 채운다).</summary>
        private ApcGroup BuildInputGroup()
        {
            var group = new ApcGroup { Text = "투입 Lot 확인", Dock = DockStyle.Fill };
            group.Controls.Add(_lotGrid);
            group.Controls.Add(Row(_preview));
            return group;
        }

        private void WireInputEvents()
        {
            _rack.Scanned += (s, e) => OnRackScanned(e);
            _lot.Scanned += (s, e) => OnLotScanned(e);
            _clear.Click += (s, e) => ClearInput();
            _confirm.Click += (s, e) => ConfirmInsert();
        }

        private void OnRackScanned(ScanEventArgs e)
        {
            if (!RackPattern.IsMatch(e.Code)) { Reject(e, "랙 바코드가 아닙니다 · " + e.Code); return; }
            _rackCode = e.Code;
            ShowInsertState();
        }

        private void OnLotScanned(ScanEventArgs e)
        {
            if (!LotPattern.IsMatch(e.Code)) { Reject(e, "Lot 바코드가 아닙니다 · " + e.Code); return; }
            if (_scannedLots.Exists(l => l.LotNo == e.Code)) { Reject(e, "이미 스캔한 Lot입니다 · " + e.Code); return; }
            if (_scannedLots.Count >= PlatingRules.MaxLotsPerRack) { Reject(e, "랙 하나에 Lot은 최대 " + PlatingRules.MaxLotsPerRack + "개입니다"); return; }
            LotInfo lot = _source.FindLot(e.Code);
            if (lot == null) { Reject(e, "SAP에 없는 Lot입니다 · " + e.Code); return; }
            _scannedLots.Add(lot);
            ShowInsertState();
        }

        /// <summary>잘못된 스캔은 실패 표시 후 경고창(스캔 처리 뒤에 띄운다).</summary>
        private void Reject(ScanEventArgs e, string message)
        {
            e.Accepted = false;
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void ClearInput()
        {
            _rackCode = null;
            _rack.Text = "";
            _lot.Text = "";
            _scannedLots.Clear();
            ShowInsertState();
        }

        private void ShowInsertState()
        {
            if (_tanks == null) return;
            TankState tank = _tanks[_selected];
            ShowLotTable();
            ShowPreview();
            string reason = PlatingRules.InsertBlockReason(tank, _source.Now, _rackCode, _scannedLots, _tanks);
            _confirm.Enabled = reason == null;
            _blockReason.Text = reason ?? "";
        }

        private void ShowLotTable()
        {
            _lotGrid.Rows.Clear();
            foreach (var l in _scannedLots)
            {
                string issue = PlatingRules.LotIssue(l, _tanks);
                if (issue == null && l.Spec != _scannedLots[0].Spec) issue = "사양 다름";
                var state = new ApcLampValue(issue == null ? StatusKind.Run : StatusKind.Alarm, issue ?? "가능");
                _lotGrid.Rows.Add(state, l.LotNo, l.ProductCode, l.Spec, l.Panels);
            }
        }

        /// <summary>스캔한 Lot으로 계산한 도금 조건(막힌 경우에도 계산값은 보여 준다).</summary>
        private void ShowPreview()
        {
            double asd = 0; int minutes = 0;
            bool known = _scannedLots.Count > 0 && PlatingRules.TryCondition(_scannedLots[0].Spec, out asd, out minutes);
            double area = PlatingRules.AreaDm2(_scannedLots);
            int panels = 0;
            foreach (var l in _scannedLots) panels += l.Panels;
            _preview.SetValue("사양", _scannedLots.Count > 0 ? _scannedLots[0].Spec : "");
            _preview.SetValue("판넬 (장)", _scannedLots.Count > 0 ? panels.ToString() : "");
            _preview.SetValue("면적 (dm²)", _scannedLots.Count > 0 ? area.ToString("0.00") : "");
            _preview.SetValue("전류 SV (A)", known ? PlatingRules.CurrentSv(asd, area).ToString("#,0") : "");
            _preview.SetValue("시간 (분)", known ? minutes.ToString() : "");
        }

        private void ConfirmInsert()
        {
            TankState tank = _tanks[_selected];
            string reason = PlatingRules.InsertBlockReason(tank, _source.Now, _rackCode, _scannedLots, _tanks);
            if (reason != null) { ApcDialog.Warn(FindForm(), reason); return; }
            _source.StartPlating(tank.No, _rackCode, _scannedLots.ToArray());
            ClearInput();
            Reload();
        }
    }
}
