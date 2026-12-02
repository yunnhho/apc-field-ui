using System;
using System.Windows.Forms;
using APC.UI.Controls;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>투입 처리: 도금조 선택 → 랙 스캔 → Lot 스캔(1~3) → [투입 확인]. 막는 이유는 버튼 옆에 글로 보인다.</summary>
    internal sealed partial class MainView
    {
        private void OnRackScanned(object sender, ScanEventArgs e)
        {
            if (!PlatingRules.IsRackCode(e.Code))
            {
                RejectScan(e, (ApcScanBox)sender, _rackCode, PlatingRules.IsLotCode(e.Code)
                    ? "Lot은 랙당 최대 " + PlatingRules.RackMaxLots + "개 · " + e.Code : "랙 바코드가 아닙니다 · " + e.Code);
                return;
            }
            _rackCode = e.Code;
            UpdateStartState();
            FocusNextEmpty();
        }

        private void OnLotScanned(object sender, ScanEventArgs e)
        {
            var box = (ApcScanBox)sender;
            int index = Array.IndexOf(_lotBoxes, box);
            string previous = index < _lots.Count ? _lots[index].LotNo : "";
            if (!PlatingRules.IsLotCode(e.Code)) { RejectScan(e, box, previous, "Lot 바코드가 아닙니다 · " + e.Code); return; }
            if (!_comm.SapOnline) { RejectScan(e, box, previous, "SAP 응답 없음 · Lot 정보를 받을 수 없습니다"); return; }
            var lot = _source.FindLot(e.Code);
            if (lot == null) { RejectScan(e, box, previous, "SAP에 없는 Lot · " + e.Code); return; }
            string reason = PlatingRules.CheckLotForRack(_lots, lot, _source.FindRunningTank(e.Code));
            if (reason != null) { RejectScan(e, box, previous, reason); return; }

            _lots.Add(lot);
            UpdateStartState();
            FocusNextEmpty();
        }

        // 거부한 코드가 이미 채워진 칸에 들어갔으면 원래 값으로 되돌리고, 빈 칸이면 선택된 채 둔다(다음 스캔이 덮어쓴다).
        private void RejectScan(ScanEventArgs e, ApcScanBox box, string previousValue, string message)
        {
            e.Accepted = false;
            if (previousValue.Length > 0) box.Text = previousValue;
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));   // 스캔 이벤트 처리가 끝난 뒤에 띄운다
        }

        private void FocusNextEmpty()
        {
            if (_rackCode.Length == 0) { _rackBox.Focus(); return; }
            if (_lots.Count < _lotBoxes.Length) { _lotBoxes[_lots.Count].Focus(); return; }
            _startButton.Focus();
        }

        private void ClearInput()
        {
            _rackCode = "";
            _lots.Clear();
            _rackBox.Text = "";
            foreach (var box in _lotBoxes) box.Text = "";
            UpdateStartState();
            _rackBox.Focus();
        }

        private void ShowPlan(PlatingPlan plan)
        {
            _planStrip.Visible = plan != null;
            _planStrip.SetValue("동두께 사양", plan == null ? "" : plan.Spec.Name);
            _planStrip.SetValue("전류 SV (A)", plan == null ? "" : plan.SvA.ToString());
            _planStrip.SetValue("도금 시간 (분)", plan == null ? "" : plan.Spec.Minutes.ToString());
        }

        private void UpdateStartState()
        {
            if (_tanks == null || _selected < 1) return;
            ShowPlan(PlatingRules.Plan(_lots));
            string reason = PlatingRules.CheckStart(_tanks[_selected - 1], _comm, _rackCode, _lots);
            _startButton.Enabled = reason == null;
            _startReason.Text = reason ?? "";
        }

        private void StartPlating()
        {
            var tank = _tanks[_selected - 1];
            string reason = PlatingRules.CheckStart(tank, _comm, _rackCode, _lots);   // 버튼이 막혀 있어도 한 번 더 확인
            if (reason != null) { ApcDialog.Warn(FindForm(), reason); return; }
            _source.StartPlating(tank.No, _rackCode, _lots.ToArray());
            ClearInput();
            ReloadData();
        }
    }
}
