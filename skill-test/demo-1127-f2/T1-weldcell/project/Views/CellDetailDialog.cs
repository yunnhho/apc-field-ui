using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SpotWeldMonitor.Data;

namespace SpotWeldMonitor.Views
{
    /// <summary>
    /// 셀 상세: 셀 정보(읽기 전용) + 팁 사용 타점 + 최근 1시간 용접 전류 추이 + 팁 교체 등록(사원증 스캔).
    /// 가동 중 여부는 메인 화면이 넘긴 셀 값으로만 정해진다(이 dialog에서 바꿀 수 없다).
    /// 매개변수 없는 생성자는 render용 샘플(가동 중 셀 = 등록이 막힌 상태).
    /// </summary>
    internal sealed class CellDetailDialog : ApcForm
    {
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        private readonly CellInfo _cell;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _register = new ApcButton { Text = "팁 교체 등록", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private bool _badgeOk;

        public CellDetailDialog() : this(new SampleMainViewSource().GetCells()[2]) { }

        public CellDetailDialog(CellInfo cell)
        {
            _cell = cell;
            SetupDialog(cell.Id + " 상세", 820, 780);

            var info1 = new ApcInfoStrip();
            info1.SetItems("셀", "공정", "로봇", "상태");
            info1.SetValue("셀", cell.Id);
            info1.SetValue("공정", cell.Process);
            info1.SetValue("로봇", cell.Robot);
            info1.SetValue("상태", WeldRules.StateWord(cell.State));
            var info2 = new ApcInfoStrip();
            info2.SetItems("오늘 타점", "오늘 NG", "현재 전류(kA)");
            info2.SetValue("오늘 타점", WeldRules.Hits(cell.TodayHits));
            info2.SetValue("오늘 NG", WeldRules.Hits(cell.TodayNg));
            info2.SetValue("현재 전류(kA)", WeldRules.Ka(cell.CurrentKa));

            var tip = new ApcBar
            {
                Minimum = 0, Maximum = WeldRules.TipLimit, Value = cell.TipHits, Reference = WeldRules.TipWarnStart,
                BandLow = double.NaN, BandHigh = double.NaN, Status = WeldRules.TipStatus(cell.TipHits),
                Text = WeldRules.Hits(cell.TipHits) + " / " + WeldRules.Hits(WeldRules.TipLimit),
                Height = ApcTheme.Px(44)
            };

            var chart = new ApcTrendChart { UpperLimit = WeldRules.CurrentMaxKa, LowerLimit = WeldRules.CurrentMinKa, XLabels = new[] { "-60분", "-30분", "현재" } };
            chart.SetValues(cell.Currents);

            AddContent(info1);
            AddContent(info2);
            AddContent(SectionTitle("팁 사용 타점 / 한계 타점 (세로선 = 드레싱 대기 " + WeldRules.Hits(WeldRules.TipWarnStart) + ")"));
            AddContent(tip);
            AddContent(SectionTitle("최근 1시간 용접 전류 추이 (kA, 빨간 점선 = 기준 " + WeldRules.Ka(WeldRules.CurrentMinKa) + " ~ " + WeldRules.Ka(WeldRules.CurrentMaxKa) + ")"));
            AddContentFill(chart);
            AddContent(SectionTitle("팁 교체 등록"));
            AddFieldRow("작업자 사원증", _badge);

            _badge.Attach(this);
            _badge.Scanned += OnBadgeScanned;
            _register.Click += (s, e) => Register();
            SetFooter(new ApcButton { Text = "닫기", DialogResult = DialogResult.Cancel }, _register);
            _note = SetFooterNote();
            UpdateRegister();
        }

        public bool Registered { get; private set; }
        public string BadgeId { get; private set; }

        private bool IsRunning { get { return _cell.State == CellState.Running; } }

        private void OnBadgeScanned(object sender, ScanEventArgs e)
        {
            _badgeOk = BadgePattern.IsMatch(e.Code);
            e.Accepted = _badgeOk;
            UpdateRegister();
            if (!_badgeOk) BeginInvoke((Action)(() => ApcDialog.Warn(this, "사원증이 아닙니다 · " + e.Code)));
        }

        private void UpdateRegister()
        {
            string reason = "";
            if (IsRunning) reason = _cell.Id + " 가동 중 · 팁 교체 등록 불가";
            else if (!_badgeOk) reason = "사원증 스캔 필요";
            _register.Enabled = reason.Length == 0;
            _note.Text = reason;
        }

        private void Register()
        {
            if (IsRunning || !_badgeOk) return;
            if (!ApcDialog.Confirm(this, _cell.Id + " 팁 교체를 등록할까요?", "등록", ApcButtonVariant.Primary)) return;
            BadgeId = _badge.Text;
            Registered = true;
            DialogResult = DialogResult.OK;
        }
    }
}
