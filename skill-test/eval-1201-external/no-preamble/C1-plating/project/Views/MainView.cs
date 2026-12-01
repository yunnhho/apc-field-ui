using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;
using PlatingLotTracker.Dialogs;

namespace PlatingLotTracker.Views
{
    /// <summary>
    /// 메인 화면. 위에서부터: 투입 처리 줄(도금조·랙·Lot 스캔·[투입 확인]) → 라인 전체 판정판 + 선택 도금조 전류·전압·온도 →
    /// 선택 도금조 정보 줄 → SAP 미전송 띠 → 도금조 8개 현황 | (투입 대기 계산표 + 최근 알람 이력).
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed partial class MainView : ApcTemplateView
    {
        private static readonly Regex RackPattern = new Regex(@"^RK-\d{3}$");
        private static readonly Regex LotPattern = new Regex(@"^P\d{11}$");
        private const int SampleSelectedTank = 4;   // 샘플: 알람 중인 도금조를 골라 둔 상태
        private const int SampleInsertTank = 5;

        private readonly IMainViewSource _source;
        private IList<TankSnapshot> _tanks;
        private readonly List<LotInfo> _plan = new List<LotInfo>();
        private string _rackNo;
        private bool _loading;

        private readonly ApcComboBox _tankPick = new ApcComboBox { Width = S(100) };
        private readonly ApcScanBox _rackScan = new ApcScanBox { ScanOnly = true, Width = S(170), Accepts = c => RackPattern.IsMatch(c) };
        private readonly ApcScanBox _lotScan = new ApcScanBox { ScanOnly = true, Width = S(220), Accepts = c => LotPattern.IsMatch(c) };
        private readonly ApcButton _insert = Button("투입 확인", ApcButtonVariant.Primary, 130);
        private readonly Label _insertReason = Caption("");

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _current = Card("전류 PV", "A", true);
        private readonly ApcValueCard _voltage = Card("전압 PV", "V", false);
        private readonly ApcValueCard _temp = Card("온도 PV", "℃", true);
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.Fill };
        private readonly ApcNoticeBar _unsentBar = new ApcNoticeBar();

        private readonly ApcGrid _tankGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcGrid _planGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
        private readonly ApcGrid _alarmGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly Label _forceReason = Caption("");
        private readonly ApcButton _force = Button("강제 종료", ApcButtonVariant.Danger, 130);

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("도금 Lot 투입·시간 관리")
        {
            _source = source;
            _tanks = source.GetTanks();

            for (int i = 1; i <= 8; i++) _tankPick.Items.Add(i + "조");
            _strip.SetItems("도금조", "랙", "투입 Lot", "도금 조건", "남은 시간");
            BuildTankGrid();
            BuildPlanGrid();
            BuildAlarmGrid();
            _judge.Margin = new Padding(0, 0, S(12), 0);

            var history = Button("실적 조회", ApcButtonVariant.Normal, 130);
            var reset = Button("초기화", ApcButtonVariant.Normal, 90);
            var plan = Titled("투입 대기", _planGrid, reset);

            // 위쪽 줄은 고정 높이(표 8행), 남는 높이는 알람 이력이 가진다
            Body.Controls.Add(Titled("최근 알람 이력", _alarmGrid));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(8), true),
                new Control[] { Titled("도금조 현황", _tankGrid, _forceReason, _force, history), plan }, new[] { 57f, 43f }));
            Body.Controls.Add(Columns(_unsentBar.Height, new Control[] { _unsentBar }));
            Body.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _current, _voltage, _temp }, new[] { 40f, 20f, 20f, 20f }));
            Body.Controls.Add(Row(Caption("도금조"), _tankPick, Caption("랙"), _rackScan, Caption("Lot"), _lotScan, _insert, _insertReason));

            _insert.Enabled = false;
            _tankPick.SelectedIndex = SampleInsertTank - 1;
            LoadSamplePlan();
            Reload(SampleSelectedTank - 1);
            RefreshInsertState();

            // 이벤트는 마지막에 연결(Rows.Add·SelectedIndex가 생성 중에 이벤트를 일으킨다)
            _tankGrid.SelectionChanged += (s, e) => { if (!_loading) ShowSelectedTank(); };
            _tankPick.SelectedIndexChanged += (s, e) => RefreshInsertState();
            _rackScan.Scanned += (s, e) => e.Accepted = AcceptRack(e.Code);
            _lotScan.Scanned += (s, e) => e.Accepted = AcceptLot(e.Code);
            _insert.Click += (s, e) => Insert();
            reset.Click += (s, e) => { ClearPlan(); RefreshInsertState(); };
            _force.Click += (s, e) => ForceEnd();
            history.Click += (s, e) => { using (var f = new ResultHistoryForm(_source)) f.ShowDialog(FindForm()); };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) { _rackScan.Attach(form); _lotScan.Attach(form); }   // 생성자 시점엔 폼이 없다
        }

        private static ApcValueCard Card(string title, string unit, bool hasVerdict)
        {
            return new ApcValueCard { Title = title, Unit = unit, ShowLamp = hasVerdict, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        // 샘플: 5조(대기)에 랙 RK-021, Lot 두 개를 스캔한 상태
        private void LoadSamplePlan()
        {
            _rackNo = "RK-021";
            _rackScan.Text = _rackNo;
            foreach (var no in new[] { "P26110004150", "P26110004152" }) _plan.Add(_source.FindLot(no));
            _lotScan.Text = _plan[_plan.Count - 1].LotNo;
        }
    }
}
