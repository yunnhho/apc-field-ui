using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CrimpCellOps.Data;

namespace CrimpCellOps.Views
{
    /// <summary>불량 등록: 불량 유형 · 수량 · 작업자 사원증 스캔. 셋이 모두 채워져야 [등록]이 켜진다. 결과는 속성으로 읽는다.</summary>
    internal sealed class DefectDialog : ApcForm
    {
        private const int DialogWidth = 600, MaxQuantity = 9999, QuantityWidth = 140;
        private static readonly string[] DefectTypes = { "압착 높이 NG", "피복 물림", "단자 변형", "전선 절단 불량" };

        private readonly ApcComboBox _type = new ApcComboBox();
        private readonly ApcNumericBox _quantity = new ApcNumericBox { Minimum = 1, Maximum = MaxQuantity, DecimalPlaces = 0, Increment = 1 };
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _confirm = new ApcButton { Text = "등록", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        public DefectDialog() : this("WO-261203-002", "도어 하네스 FR-LH") { }

        public DefectDialog(string orderNo, string product)
        {
            SetupDialog("불량 등록", DialogWidth);

            var strip = new ApcInfoStrip();
            strip.SetItems("지시", "제품");
            strip.SetValue("지시", orderNo);
            strip.SetValue("제품", product);
            AddContent(strip);

            _type.Items.AddRange(DefectTypes);   // 선택 없이 시작: 작업자가 정한다
            _quantity.Clear();                   // 비어 있는 채로 시작
            _quantity.Width = ApcTheme.Px(QuantityWidth);
            _badge.Accepts = CrimpRules.IsBadge;
            _badge.Attach(this);
            _badge.Scanned += (s, e) => { e.Accepted = CrimpRules.IsBadge(e.Code); UpdateConfirm(); };

            AddFieldRow("불량 유형", _type);
            AddFieldRow("수량 (EA)", _quantity);
            AddFieldRow("작업자 사원증", _badge);

            _confirm.Click += (s, e) => { _quantity.Commit(); if (!UpdateConfirm()) return; DialogResult = DialogResult.OK; };
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);
            _note = SetFooterNote("");
            _type.SelectedIndexChanged += (s, e) => UpdateConfirm();
            _quantity.ValueChanged += (s, e) => UpdateConfirm();
            UpdateConfirm();
        }

        public string DefectType { get { return _type.SelectedItem == null ? "" : (string)_type.SelectedItem; } }
        public int Quantity { get { return _quantity.HasValue ? (int)_quantity.Value : 0; } }
        public string OperatorId { get { return _badge.Text; } }

        /// <summary>채워지지 않은 조건을 모두 알리고, 모두 채워졌을 때만 [등록]을 켠다.</summary>
        private bool UpdateConfirm()
        {
            var unmet = new List<string>();
            if (_type.SelectedItem == null) unmet.Add("불량 유형 선택");
            if (!_quantity.HasValue) unmet.Add("수량 입력");
            if (!CrimpRules.IsBadge(_badge.Text)) unmet.Add("사원증 스캔");
            _confirm.Enabled = unmet.Count == 0;
            if (_note != null) _note.Text = string.Join(" · ", unmet.ToArray());
            return unmet.Count == 0;
        }
    }
}
