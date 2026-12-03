using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>메인 화면의 투입(스캔 → 카트 목록 → 배치 시작)과 QA 판정 호출.</summary>
    internal sealed partial class MainView
    {
        private List<CartInfo> StagedCarts { get { return _staged[Current.Number]; } }

        private static int ElapsedSeconds(CartInfo cart, DateTime at) { return (int)(at - cart.FillEnd).TotalSeconds; }

        private static bool IsExpired(CartInfo cart, DateTime at)
        {
            return ElapsedSeconds(cart, at) > RetortRules.FillToStartLimitMinutes * 60;
        }

        // 카트 한 대의 판정: 90분 초과 → 첫 카트와 살균 조건이 다름 → 적합
        private StatusKind CartStatus(CartInfo cart, CartInfo first, DateTime at, out string word)
        {
            if (IsExpired(cart, at)) { word = RetortRules.FillToStartLimitMinutes + "분 초과"; return StatusKind.Alarm; }
            if (cart.SterCode != first.SterCode) { word = "조건 불일치"; return StatusKind.Alarm; }
            word = "적합";
            return StatusKind.Run;
        }

        // 배치 시작을 막는 이유(스캔 줄 옆에 글로 보인다). 비어 있으면 시작할 수 있다.
        private string BlockReason()
        {
            RetortState r = Current;
            if (r.Stage == RetortStage.Done) return r.Number + "호기 완료 · 배출 후 투입 가능";
            if (RetortRules.IsBusy(r.Stage)) return r.Number + "호기 " + RetortRules.StageWord(r.Stage) + " 중 · 투입 불가";
            List<CartInfo> list = StagedCarts;
            if (list.Count == 0) return "카트 스캔 필요";
            DateTime now = _source.Now();
            foreach (CartInfo cart in list)
            {
                string word;
                if (CartStatus(cart, list[0], now, out word) == StatusKind.Run) continue;
                return cart.SterCode != list[0].SterCode && !IsExpired(cart, now)
                    ? "조건 불일치 · " + cart.Cart + " (" + cart.SterCode + ") ≠ " + list[0].SterCode
                    : RetortRules.FillToStartLimitMinutes + "분 초과 · " + cart.Cart + " (충전 후 " + RetortRules.Mmss(ElapsedSeconds(cart, now)) + ")";
            }
            return "";
        }

        private void ShowStartState()
        {
            RetortState r = Current;
            string reason = BlockReason();
            _target.Text = r.Number + "호기";
            _scan.Enabled = r.Stage == RetortStage.Idle;
            _start.Enabled = reason.Length == 0;
            _startReason.Text = reason;
        }

        private void ShowCarts(RetortState r)
        {
            bool input = r.Stage == RetortStage.Idle;
            DateTime now = _source.Now();
            _cartGrid.Rows.Clear();
            if (input)
            {
                List<CartInfo> list = StagedCarts;
                _cartCell.Text = r.Number + "호기 투입 카트 (" + list.Count + "/" + RetortRules.MaxCarts + ")";
                foreach (CartInfo cart in list)
                {
                    string word;
                    StatusKind kind = CartStatus(cart, list[0], now, out word);
                    int i = _cartGrid.Rows.Add(new ApcLampValue(kind, word), cart.Cart, cart.Lot, cart.SterCode, cart.Qty.ToString("#,0"), RetortRules.Mmss(ElapsedSeconds(cart, now)));
                    _cartGrid.Rows[i].Tag = cart;
                }
                ShowCartInfo(list.Count == 0 ? null : list[0].ProductName, list.Count == 0 ? null : _source.GetCondition(list[0].SterCode));
                return;
            }
            _cartCell.Text = r.Number + "호기 배치 카트 (" + r.Carts.Length + "대)";
            foreach (string code in r.Carts)
            {
                CartInfo cart = _source.LookupCart(code);
                _cartGrid.Rows.Add(new ApcLampValue(StatusKind.Run, "투입됨"), cart.Cart, cart.Lot, cart.SterCode, cart.Qty.ToString("#,0"),
                    RetortRules.Mmss(ElapsedSeconds(cart, r.StartTime)));
            }
            ShowCartInfo(r.ProductName, ConditionOf(r));
        }

        private void ShowCartInfo(string product, SterCondition cond)
        {
            _productStrip.SetValue("제품", product ?? "");
            _condStrip.SetValue("살균 조건", cond == null ? "" : cond.Code + " · " + cond.Temp.ToString("0.0") + " ℃ · " + cond.HoldMinutes + "분");
            _productStrip.Width = _productStrip.PreferredWidth;
            _condStrip.Width = _condStrip.PreferredWidth;
        }

        private void ShowRemoveState()
        {
            bool input = Current.Stage == RetortStage.Idle;
            bool picked = _cartGrid.CurrentRow != null && _cartGrid.CurrentRow.Tag is CartInfo;
            _remove.Enabled = input && picked;
            _removeReason.Text = input && !picked && StagedCarts.Count > 0 ? "빼려면 카트 선택" : "";
        }

        private void ShowQaState(RetortState r)
        {
            bool pending = r.Stage == RetortStage.Done && _source.GetPendingBatch(r.Number) != null;
            _qa.Enabled = pending;
            _qaReason.Text = pending ? "" : r.Stage == RetortStage.Done ? "판정 완료" : "완료 후 판정 가능";
        }

        // ---- 동작 ----

        // 스캔 한 건: 목록에 넣을 수 있으면 true. 거부 사유는 경고창(스캔 처리가 끝난 뒤 띄운다).
        private bool OnScan(string code)
        {
            string problem = CheckScan(code);
            if (problem != null)
            {
                BeginInvoke((Action)(() => ApcDialog.Warn(FindForm(), problem)));
                return false;
            }
            StagedCarts.Add(_source.LookupCart(code));
            Reload();
            return true;
        }

        private string CheckScan(string code)
        {
            if (Current.Stage != RetortStage.Idle) return BlockReason();
            if (code.Length != 7 || !code.StartsWith("CT-") || !code.Substring(3).All(char.IsDigit)) return "카트 바코드가 아닙니다 · " + code;
            if (StagedCarts.Count >= RetortRules.MaxCarts) return "한 배치는 카트 " + RetortRules.MaxCarts + "대까지입니다 · " + code;
            if (StagedCarts.Any(c => c.Cart == code)) return "이미 스캔한 카트입니다 · " + code;
            CartInfo cart = _source.LookupCart(code);
            if (cart == null) return "Lot 정보가 없는 카트입니다 · " + code;
            if (cart.UsedBatch != null) return "이미 살균한 카트입니다 · " + code + " (" + cart.UsedBatch + ")";
            DateTime now = _source.Now();
            if (IsExpired(cart, now))
                return "충전 완료 후 " + RetortRules.FillToStartLimitMinutes + "분 초과 · " + code + " (충전 후 " + RetortRules.Mmss(ElapsedSeconds(cart, now)) + ")";
            return null;
        }

        private void RemoveSelectedCart()
        {
            var cart = _cartGrid.CurrentRow == null ? null : _cartGrid.CurrentRow.Tag as CartInfo;
            if (cart == null) return;
            StagedCarts.Remove(cart);
            Reload();
        }

        private void StartBatch()
        {
            string reason = BlockReason();   // 스캔 뒤 시간이 지났을 수 있어 시작 때 다시 확인
            if (reason.Length > 0) { ApcDialog.Warn(FindForm(), reason); Reload(); return; }
            RetortState r = Current;
            List<CartInfo> list = StagedCarts;
            if (!ApcDialog.Confirm(FindForm(), r.Number + "호기에 카트 " + list.Count + "대로 배치를 시작할까요?", "시작", ApcButtonVariant.Primary)) return;
            _source.StartBatch(r.Number, list.Select(c => c.Cart).ToArray());
            list.Clear();
            Reload();
        }

        private void OpenQa()
        {
            RetortState r = Current;
            BatchRecord batch = _source.GetPendingBatch(r.Number);
            if (batch == null) return;
            using (var dlg = new QaJudgeDialog(batch, _source.GetCondition(batch.SterCode), _source.IsQaBadge))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.SubmitJudgement(batch.BatchNo, dlg.ResultVerdict, dlg.ResultRemark, dlg.ResultBadge, _source.Now());
            }
            Reload();
        }
    }
}
