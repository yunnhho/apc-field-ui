using System;
using System.Windows.Forms;
using APC.UI.Controls;
using CaliperMES.Data;

namespace CaliperMES.Dialogs
{
    /// <summary>작업 시작 점검: 사원증 스캔 + 점검 5항목 확인 → [작업 시작]. 체결 공구 교정일이 30일을 넘으면 그 항목은 체크할 수 없다.</summary>
    internal sealed class StartCheckDialog : MesDialog
    {
        private static readonly string[] Captions = { "압입 지그", "체결 공구", "누설 시험기", "작업 표준서", "잔여 자재" };
        private static readonly string[] Sentences =
        {
            "압입 지그 원점을 확인했습니다", "체결 공구 교정이 유효합니다", "누설 시험기 마스터 시험이 OK입니다",
            "작업 표준서가 게시되어 있습니다", "이전 작업지시 잔여 자재를 회수했습니다",
        };
        private const int ToolIndex = 1;

        private readonly ApcCheckBox[] _checks = new ApcCheckBox[Captions.Length];
        private readonly ApcScanBox _badge;
        private readonly ApcButton _start = Primary("작업 시작");
        private readonly Label _note;
        private readonly bool _toolExpired;

        // 샘플: 아직 아무것도 확인하지 않았고, 체결 공구 교정일이 34일 지나 그 항목이 잠긴 상태
        public StartCheckDialog() : this(new WorkOrderRow("WO-261203-008", "58180-L1000", "프런트 캘리퍼 LH", 240, new DateTime(2026, 12, 3), "대기", ""),
            new DateTime(2026, 10, 30), new DateTime(2026, 12, 3)) { }

        public StartCheckDialog(WorkOrderRow order, DateTime toolCalibrated, DateTime now)
        {
            SetupDialog("작업 시작 점검", 760);
            int days = (now.Date - toolCalibrated.Date).Days;
            _toolExpired = days > Rules.CalibrationDays;

            AddContent(Strip(new[] { "작업지시", "품번" }, new[] { order.Id, order.PartNo + " · " + order.PartName }));

            AddContent(SectionTitle("작업자"));
            _badge = BadgeBox(c => c.StartsWith(Rules.BadgePrefix, StringComparison.Ordinal));
            _badge.Scanned += OnBadge;
            AddFieldRow("사원증 스캔", _badge);

            AddContent(SectionTitle("시작 점검 (5항목 모두 확인)"));
            for (int i = 0; i < _checks.Length; i++)
            {
                _checks[i] = new ApcCheckBox { Text = Sentences[i] };
                _checks[i].CheckedChanged += (s, e) => UpdateState();
                if (i == ToolIndex)
                {
                    _checks[i].Enabled = !_toolExpired;
                    _checks[i].Width = _checks[i].PreferredWidth;
                    AddFieldRow(Captions[i], _checks[i], Hint("교정일 " + Rules.Date(toolCalibrated) + " · " + days + "일 경과" + (_toolExpired ? " (30일 초과)" : "")));
                }
                else AddFieldRow(Captions[i], _checks[i]);
            }

            SetFooter(NewCancel(), _start);
            _note = SetFooterNote();
            _start.Click += (s, e) => { DialogResult = DialogResult.OK; };
            UpdateState();
        }

        public string Badge { get { return _badge.Text; } }

        private void OnBadge(object sender, ScanEventArgs e)
        {
            if (!Rules.IsBadge(e.Code)) { e.Accepted = false; WarnAfterScan("사원증 형식이 아닙니다 · " + e.Code); return; }
            UpdateState();
        }

        // 맞지 않는 조건을 모두 문구로 보이고, 다 맞아야 시작 버튼이 켜진다. (이름이 Control.Refresh와 겹치지 않게 UpdateState)
        private void UpdateState()
        {
            int done = 0;
            foreach (var c in _checks) if (c != null && c.Checked) done++;
            string toolText = _toolExpired ? "교정 만료" : "";
            string reason = Unmet(done < _checks.Length ? "시작 점검 " + done + "/" + _checks.Length : "", toolText,
                Rules.IsBadge(CodeOf(_badge)) ? "" : "사원증 스캔 필요");
            _start.Enabled = reason.Length == 0;
            if (_note != null) _note.Text = reason;
        }
    }
}
