using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>
    /// 작업 시작 점검: 점검 5항목 + 작업자 사원증. 교정 30일 초과 항목은 체크할 수 없고(이유 표시),
    /// 자재 투입 항목은 자재 투입 화면의 데이터로 정해져 여기서 바꿀 수 없다. 처음 상태 = 막힌 상태.
    /// </summary>
    internal sealed class StartCheckDialog : ApcForm
    {
        private const int CheckCount = 5;

        private readonly ApcCheckBox _jig = new ApcCheckBox(), _tool = new ApcCheckBox(), _master = new ApcCheckBox(),
            _standard = new ApcCheckBox(), _material = new ApcCheckBox();
        private readonly ApcScanBox _badge = new ApcScanBox();
        private readonly ApcButton _start = new ApcButton { Text = "작업 시작", Variant = ApcButtonVariant.Primary };
        private readonly Label _section, _note;
        private readonly bool _toolValid;
        private readonly bool _materialsLoaded;

        public StartCheckDialog() : this(new SampleMainViewSource()) { }

        private StartCheckDialog(SampleMainViewSource s) : this(s.WorkOrders()[4], s.ToolCalibrationDate(), s.Now, s.Bom()) { }

        public StartCheckDialog(WorkOrderInfo order, DateTime toolCalibration, DateTime now, IList<BomLine> bom)
        {
            SetupDialog("작업 시작 점검", 780);

            int days = (int)(now.Date - toolCalibration.Date).TotalDays;
            _toolValid = days <= Spec.CalibrationDays;
            _materialsLoaded = bom.Count > 0 && bom.All(b => b.Lot.Length > 0 && b.Remain > 0);

            AddFieldRow("작업지시", new ApcTextBox { ReadOnly = true, Text = order.No + " · " + order.Part + " " + order.Name });
            _section = SectionTitle("");
            AddContent(_section);

            _jig.Text = "압입 지그 원점 확인";
            _tool.Text = _toolValid ? "체결 공구 교정 유효 · 교정일 " + toolCalibration.ToString("yyyy-MM-dd") + " (" + days + "일 경과)"
                : "체결 공구 교정 유효 · 교정일 " + toolCalibration.ToString("yyyy-MM-dd") + " (" + days + "일 경과 · " + Spec.CalibrationDays + "일 이내만 가능)";
            _tool.Enabled = _toolValid;
            _master.Text = "누설 시험기 마스터 시험 OK";
            _standard.Text = "작업 표준서 게시";
            _material.Text = "BOM 자재 " + bom.Count + "종 투입 완료 (자재 투입 화면에서 투입)";
            _material.Checked = _materialsLoaded;
            _material.Enabled = false;   // 선행 단계는 데이터로 정해진다 — 여기서 바꿀 수 없다
            _jig.Checked = true; _master.Checked = true;   // 샘플: 작업 표준서 확인 전, 교정 만료

            AddFieldRow("점검 1", _jig);
            AddFieldRow("점검 2", _tool);
            AddFieldRow("점검 3", _master);
            AddFieldRow("점검 4", _standard);
            AddFieldRow("점검 5", _material);

            AddContent(SectionTitle("작업자"));
            AddFieldRow("작업자 사원증", _badge);

            _badge.Accepts = c => c.StartsWith("EMP-");
            _badge.Attach(this);
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _start);

            foreach (ApcCheckBox c in new[] { _jig, _tool, _master, _standard, _material }) c.CheckedChanged += (s, e) => ShowState();
            _badge.Scanned += (s, e) =>
            {
                if (!Spec.IsBadge(e.Code)) { e.Accepted = false; ApcDialog.Warn(this, "사원증이 아닙니다 · " + e.Code); }
                else Worker = e.Code;
                ShowState();
            };
            _start.Click += (s, e) => DialogResult = DialogResult.OK;
            ShowState();
        }

        /// <summary>스캔한 작업자 사원증.</summary>
        public string Worker { get; private set; }

        private int CheckedCount
        {
            get { int n = 0; foreach (ApcCheckBox c in new[] { _jig, _tool, _master, _standard, _material }) if (c.Checked) n++; return n; }
        }

        private void ShowState()
        {
            int n = CheckedCount;
            _section.Text = "시작 점검 " + n + "/" + CheckCount;
            var unmet = new List<string>();
            if (n < CheckCount) unmet.Add("시작 점검 " + n + "/" + CheckCount);
            if (!_toolValid) unmet.Add("교정 " + Spec.CalibrationDays + "일 초과");
            if (!_materialsLoaded) unmet.Add("자재 미투입");
            if (string.IsNullOrEmpty(Worker)) unmet.Add("사원증 미스캔");
            _start.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
        }
    }
}
