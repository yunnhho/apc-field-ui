using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>투입 처리: 도금조(표에서 선택) → 랙 스캔 → Lot 스캔 1~3개 → [투입 확인]. 막는 조건은 CheckInsert 한 곳.</summary>
    internal sealed partial class MainView
    {
        private readonly ApcTextBox _tankBox = new ApcTextBox { ReadOnly = true };
        private readonly ApcScanBox _rack = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox[] _lotBoxes = { new ApcScanBox { ScanOnly = true }, new ApcScanBox { ScanOnly = true }, new ApcScanBox { ScanOnly = true } };
        private readonly LotInfo[] _lotInfos = new LotInfo[PlatingRules.MaxLotsPerRack];
        private string _rackCode;   // 받아들인 랙 코드(거부된 코드는 칸에 남아도 null)
        private readonly ApcButton _confirm = Button("투입 확인", ApcButtonVariant.Primary, 110);
        private readonly ApcButton _clear = Button("입력 지움", ApcButtonVariant.Normal, 110);
        private readonly Label _confirmReason = Caption("");

        private Control BuildInputRow()
        {
            _tankBox.Width = S(70);
            _rack.Width = S(130);
            foreach (var b in _lotBoxes) b.Width = S(150);
            _rack.Accepts = c => c.StartsWith("RK-");
            foreach (var b in _lotBoxes) b.Accepts = c => c.StartsWith("P");
            return Row(Caption("투입 도금조"), _tankBox, Caption("랙"), _rack, Caption("Lot"), _lotBoxes[0], _lotBoxes[1], _lotBoxes[2],
                _clear, _confirm, _confirmReason);
        }

        private void WireInput()
        {
            _rack.Scanned += OnRackScanned;
            foreach (var b in _lotBoxes) b.Scanned += OnLotScanned;
            _clear.Click += (s, e) => ClearInput();
            _confirm.Click += (s, e) => ConfirmInsert();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;   // 생성자 시점엔 폼이 없다
            _rack.Attach(form);
            foreach (var b in _lotBoxes) b.Attach(form);
        }

        private void OnRackScanned(object sender, ScanEventArgs e)
        {
            _rackCode = null;
            if (!PlatingRules.IsRackCode(e.Code))
            {
                e.Accepted = false;
                WarnAfterScan("랙 바코드가 아닙니다 · " + e.Code);
            }
            else
            {
                e.Accepted = true;
                _rackCode = e.Code;
                FocusNextEmptyLot();
            }
            EvaluateInput();
        }

        private void OnLotScanned(object sender, ScanEventArgs e)
        {
            int idx = Array.IndexOf(_lotBoxes, (ApcScanBox)sender);
            _lotInfos[idx] = null;
            string problem = null;
            LotInfo info = null;
            if (!PlatingRules.IsLotCode(e.Code)) problem = "Lot 바코드가 아닙니다 · " + e.Code;
            else
            {
                for (int i = 0; i < _lotInfos.Length; i++)
                    if (i != idx && _lotInfos[i] != null && _lotInfos[i].Code == e.Code) problem = "이미 스캔한 Lot입니다 · " + e.Code;
                info = _source.FindLot(e.Code);
                if (problem == null && info == null) problem = "SAP에 없는 Lot입니다 · " + e.Code;
            }
            e.Accepted = problem == null;
            if (problem != null) WarnAfterScan(problem);
            else
            {
                _lotInfos[idx] = info;
                FocusNextEmptyLot();
            }
            EvaluateInput();
        }

        private void FocusNextEmptyLot()
        {
            if (_rackCode == null) { _rack.Focus(); return; }
            for (int i = 0; i < _lotBoxes.Length; i++)
                if (_lotInfos[i] == null) { _lotBoxes[i].Focus(); return; }
        }

        // 스캔 이벤트 중에는 경고창을 바로 띄우지 않고 처리 뒤에 띄운다
        private void WarnAfterScan(string message)
        {
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));
        }

        private List<LotInfo> ScannedLots()
        {
            var lots = new List<LotInfo>();
            foreach (var l in _lotInfos) if (l != null) lots.Add(l);
            return lots;
        }

        private void EvaluateInput()
        {
            var tank = SelectedTank;
            var lots = ScannedLots();
            _tankBox.Text = tank.No + "조";
            string reason = PlatingRules.CheckInsert(tank, _rackCode, lots, _source.GetLotTank);
            _confirm.Enabled = reason == null;
            _confirmReason.Text = reason ?? "";

            bool has = lots.Count > 0;
            _planStrip.SetValue("투입 판넬 (장)", has ? PlatingRules.Panels(lots).ToString() : "");
            _planStrip.SetValue("면적 (dm²)", has ? PlatingRules.F2(PlatingRules.AreaDm2(lots)) : "");
            _planStrip.SetValue("전류 SV (A)", has ? PlatingRules.F0(PlatingRules.CurrentSv(lots)) : "");
            _planStrip.SetValue("도금 시간 (분)", has ? PlatingRules.Minutes(lots[0].CopperSpec).ToString() : "");
        }

        private void ClearInput()
        {
            _rack.Text = "";
            _rackCode = null;
            for (int i = 0; i < _lotBoxes.Length; i++) { _lotBoxes[i].Text = ""; _lotInfos[i] = null; }
            EvaluateInput();
            _rack.Focus();
        }

        private void ConfirmInsert()
        {
            var tank = SelectedTank;
            var lots = ScannedLots();
            string reason = PlatingRules.CheckInsert(tank, _rackCode, lots, _source.GetLotTank);
            if (reason != null) { ApcDialog.Warn(FindForm(), reason); return; }   // 버튼이 막혀 있지만 한 번 더 확인
            string msg = tank.No + "조에 " + _rackCode + " · Lot " + lots.Count + "건을 투입할까요?\n전류 SV " +
                PlatingRules.F0(PlatingRules.CurrentSv(lots)) + " A · 도금 시간 " + PlatingRules.Minutes(lots[0].CopperSpec) + "분";
            if (!ApcDialog.Confirm(FindForm(), msg, "투입", ApcButtonVariant.Primary)) return;
            _source.StartPlating(tank.No, _rackCode, lots);
            ClearInput();
            LoadAll();
            EvaluateInput();
        }
    }
}
