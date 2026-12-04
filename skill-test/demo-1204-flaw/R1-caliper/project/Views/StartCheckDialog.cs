using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// 작업 시작 점검: 점검 5항목(마지막은 자재 투입 상태를 읽어 보여 주는 읽기 전용) + 작업자 사원증.
    /// 5항목 + 사원증이 갖춰져야 [작업 시작]이 켜진다. 막힌 조건은 모두 글로 보인다.
    /// </summary>
    internal sealed class StartCheckDialog : ApcForm
    {
        private const int TotalChecks = 5;
        private readonly ApcCheckBox _jig = Check("압입 지그 원점 복귀 확인"), _tool = Check("체결 공구 교정 확인"),
            _master = Check("누설 시험기 마스터 시험 OK 확인"), _sop = Check("작업 표준서 게시 확인");
        private readonly ApcScanBox _badge = new ApcScanBox();
        private readonly ApcButton _start = new ApcButton { Text = "작업 시작", Variant = ApcButtonVariant.Primary };
        private readonly Label _note, _title;
        private readonly bool _materialsReady, _toolValid;

        public StartCheckDialog() : this(new SampleMainViewSource().CurrentOrder, new DateTime(2026, 11, 12), new DateTime(2026, 12, 3), 4, 4) { }

        public StartCheckDialog(WorkOrderInfo order, DateTime toolCalibrated, DateTime today, int loadedMaterials, int bomCount)
        {
            SetupDialog("작업 시작 점검", 640);
            _materialsReady = loadedMaterials >= bomCount;
            _toolValid = Judges.CalibrationValid(toolCalibrated, today);

            var strip = new ApcInfoStrip();
            strip.SetItems("작업지시", "품번", "지시(EA)");
            strip.SetValue("작업지시", order.No);
            strip.SetValue("품번", order.PartNo);
            strip.SetValue("지시(EA)", Judges.Qty(order.Qty));
            AddContent(strip);

            _title = SectionTitle("시작 점검");
            AddContent(_title);
            AddFieldRow("압입 지그", _jig);
            int days = (int)(today.Date - toolCalibrated.Date).TotalDays;
            var calib = FieldCaption("교정일 " + Judges.Date(toolCalibrated) + " · " + days + "일 경과" + (_toolValid ? "" : " · 30일 초과, 점검 불가"));
            if (!_toolValid) { calib.ForeColor = ApcTheme.StatusText(StatusKind.Alarm); _tool.Enabled = false; }
            AddFieldRow("체결 공구", _tool, calib);
            AddFieldRow("누설 시험기", _master);
            AddFieldRow("작업 표준서", _sop);
            var bom = new ApcTextBox { ReadOnly = true, Text = loadedMaterials + "/" + bomCount + " 투입" + (_materialsReady ? " 완료" : " · 자재 투입 화면에서 투입") };
            AddFieldRow("BOM 자재 4종", bom);

            AddContent(SectionTitle("작업자"));
            AddFieldRow("작업자 사원증", _badge);

            _badge.Attach(this);
            _badge.Scanned += OnBadge;
            _jig.Checked = true;                       // 샘플: 3/5에서 막힌 상태로 시작
            if (_toolValid) _tool.Checked = true;
            foreach (var c in new[] { _jig, _tool, _master, _sop }) c.CheckedChanged += (s, e) => ShowState();

            _start.Click += (s, e) => Start();
            _note = SetFooterNote();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _start);
            ShowState();
        }

        public string Worker { get; private set; }

        private static ApcCheckBox Check(string text) { return new ApcCheckBox { Text = text }; }

        private int Done()
        {
            int n = _materialsReady ? 1 : 0;
            foreach (var c in new[] { _jig, _tool, _master, _sop }) if (c.Checked) n++;
            return n;
        }

        private void OnBadge(object sender, ScanEventArgs e)
        {
            bool ok = Judges.ValidBadge(e.Code.Trim());
            e.Accepted = ok;
            Worker = ok ? e.Code.Trim() : null;
            if (ok) _badge.Text = e.Code.Trim();
            ShowState();
        }

        private void ShowState()
        {
            int done = Done();
            _title.Text = "시작 점검 " + done + "/" + TotalChecks;
            string note = "";
            if (done < TotalChecks) note = "시작 점검 " + done + "/" + TotalChecks;
            if (Worker == null) note += (note.Length > 0 ? " · " : "") + "사원증 스캔 전";
            _note.Text = note;
            _start.Enabled = note.Length == 0;
        }

        private void Start()
        {
            if (!ApcDialog.Confirm(this, "작업을 시작할까요?", "작업 시작", ApcButtonVariant.Primary)) return;
            DialogResult = DialogResult.OK;
        }
    }
}
