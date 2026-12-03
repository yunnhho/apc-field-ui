using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;
using RetortBatchRecorder.Logic;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 살균기 4대 현황 + 선택 호기 상세 + 배치 투입.
    /// 위에서부터: 판정판(전체 라인에서 가장 나쁜 호기) → 왼쪽 [배치 투입(스캔·시작·카트 목록) / 최근 이벤트], 오른쪽 [호기 타일 / 선택 호기 값·추이].
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed partial class MainView : ApcTemplateView
    {
        private const int TileCount = 4;

        private readonly IMainViewSource _source;
        private readonly IList<UnitSnapshot> _units;
        private int _selected;   // 상세에 보이는 호기 (0부터)

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[TileCount];
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcValueCard _tempRef = Card("기준 온도 (PV1)", "℃");
        private readonly ApcValueCard _tempCore = Card("냉점 온도 (PV2)", "℃");
        private readonly ApcValueCard _pressure = Card("압력", "kgf/cm²");
        private readonly ApcValueCard _f0 = Card("F0 누적", "분");
        private readonly ApcValueCard _holdLeft = Card("유지 남은 시간", "");
        private readonly ApcValueCard _deviation = Card("온도 편차 누적", "초");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly Label _qaReason = Caption("");
        private readonly ApcButton _qaButton = Button("QA 출고 판정", ApcButtonVariant.Normal, 160);

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("레토르트 살균 배치 기록")
        {
            _source = source;
            _units = source.GetUnits();
            _selected = WorstUnitIndex();

            for (int i = 0; i < TileCount; i++)
            {
                int index = i;
                _tiles[i] = new ApcStatusTile { Dock = DockStyle.Fill };
                _tiles[i].Click += (s, e) => SelectUnit(index);
                _tiles[i].DoubleClick += (s, e) => { SelectUnit(index); OpenQaDialog(); };
            }
            _strip.SetItems("배치", "제품", "단계", "카트 · 수량");
            _qaButton.Click += (s, e) => OpenQaDialog();

            Control left = BuildLeft();
            Control right = BuildRight();
            Body.Controls.Add(FillColumns(new[] { left, right }, new[] { 40f, 60f }));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            ShowAll();
            LoadStaged();
            UpdateInputState();
            // 이벤트 연결은 컨트롤을 다 만든 뒤
            _target.SelectedIndexChanged += (s, e) => { LoadStaged(); UpdateInputState(); };
            _scan.Scanned += OnCartScanned;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
            if (_scan.Enabled) _scan.Focus();
        }

        // ---------------- 오른쪽: 호기 타일 + 선택 호기 ----------------

        private Control BuildRight()
        {
            var panel = new Panel { Dock = DockStyle.Fill };
            var tempTitled = Titled("온도 추이 (냉점 PV2, ℃)", _tempChart);
            var f0Titled = Titled("F0 누적 추이 (분)", _f0Chart, _qaReason, _qaButton);
            panel.Controls.Add(FillColumns(new Control[] { tempTitled, f0Titled }));
            panel.Controls.Add(Columns(S(120), new Control[] { _tempRef, _tempCore, _pressure, _f0, _holdLeft, _deviation }));
            panel.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));
            panel.Controls.Add(Columns(S(80), _tiles));
            return panel;
        }

        private void SelectUnit(int index)
        {
            _selected = index;
            ShowAll();
        }

        private int WorstUnitIndex()
        {
            int best = 0, bestRank = -1;
            for (int i = 0; i < _units.Count; i++)
            {
                StatusKind k; string t, r;
                BatchRules.Assess(_units[i], _source.GetCondition(_units[i].SterCode), out k, out t, out r);
                int rank = Rank(k);
                if (rank > bestRank) { best = i; bestRank = rank; }
            }
            return best;
        }

        private static int Rank(StatusKind k)
        {
            return k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : k == StatusKind.Run ? 1 : 0;
        }

        private void ShowAll()
        {
            ShowJudge();
            ShowTiles();
            ShowDetail(_units[_selected]);
            RefreshTargetItems();
            UpdateInputState();
        }

        private void ShowTiles()
        {
            for (int i = 0; i < TileCount; i++)
            {
                UnitSnapshot u = _units[i];
                StatusKind k; string t, r;
                BatchRules.Assess(u, _source.GetCondition(u.SterCode), out k, out t, out r);
                _tiles[i].Status = k;
                _tiles[i].Text = u.Unit + "호기  " + BatchRules.StageText(u.Stage);
                _tiles[i].Selected = i == _selected;
            }
        }

        // 판정판 = 라인 전체에서 가장 나쁜 호기(타일 선택과 무관). 사유는 여기 한 곳에만.
        private void ShowJudge()
        {
            var worst = new List<string>();
            var reasons = new List<string>();
            StatusKind level = StatusKind.Stop;
            int running = 0, standby = 0;
            foreach (UnitSnapshot u in _units)
            {
                StatusKind k; string t, r;
                BatchRules.Assess(u, _source.GetCondition(u.SterCode), out k, out t, out r);
                if (u.Stage == Stage.Standby) standby++; else running++;
                if (Rank(k) < 2) continue;
                if (Rank(k) > Rank(level)) { level = k; worst.Clear(); reasons.Clear(); }
                if (k == level) { worst.Add(u.Unit + "호기 " + t); reasons.Add(r); }
            }
            if (worst.Count == 0)
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "전체 정상";
                _judge.SubText = "살균 " + running + "대 · 대기 " + standby + "대";
            }
            else if (worst.Count == 1)
            {
                _judge.Status = level;
                _judge.Text = worst[0];
                _judge.SubText = reasons[0];
            }
            else
            {
                _judge.Status = level;
                _judge.Text = (level == StatusKind.Alarm ? "알람 " : "주의 ") + worst.Count + "건";
                _judge.SubText = worst[0] + " · " + worst[1];
            }
        }

        // 선택 호기: 값 카드 + 정보 줄 + 추이 + QA 판정 버튼
        private void ShowDetail(UnitSnapshot u)
        {
            SterCondition cond = _source.GetCondition(u.SterCode);
            bool standby = u.Stage == Stage.Standby;
            StatusKind unitKind; string t, r;
            BatchRules.Assess(u, cond, out unitKind, out t, out r);
            bool deviating = cond != null && BatchRules.IsDeviation(u.Stage, u.TempRef, cond.Temp);

            _strip.SetValue("배치", u.BatchNo);
            _strip.SetValue("제품", u.ProductName);
            _strip.SetValue("단계", BatchRules.StageText(u.Stage));
            _strip.SetValue("카트 · 수량", standby ? "" : u.CartCount + "대 · " + BatchRules.Qty(u.Qty));

            StatusKind live = standby ? StatusKind.Stop : StatusKind.Run;
            SetCard(_tempRef, u.TempRef, BatchRules.Temp, deviating ? StatusKind.Alarm : live, cond == null ? "" : "살균 온도 " + BatchRules.Temp(cond.Temp));
            SetCard(_tempCore, u.TempCore, BatchRules.Temp, live, standby ? "" : "F0 계산 기준");
            bool lowPressure = u.Stage == Stage.Cooling && u.Pressure.HasValue && u.Pressure.Value < BatchRules.CoolingPressureMin;
            SetCard(_pressure, u.Pressure, BatchRules.Pressure, lowPressure ? StatusKind.Alarm : live, standby ? "" : "냉각 하한 " + BatchRules.Pressure(BatchRules.CoolingPressureMin));
            ShowF0(u, cond, standby);
            ShowHold(u, cond, standby);
            ShowDeviation(u, standby, deviating);
            ShowCharts(u, cond);
            ShowQaButton(u);
        }

        private void ShowF0(UnitSnapshot u, SterCondition cond, bool standby)
        {
            if (standby || cond == null) { SetCard(_f0, null, BatchRules.F0, StatusKind.Stop, ""); return; }
            StatusKind k = StatusKind.Run;
            if (u.Stage == Stage.Done)
            {
                BatchStatus b = BatchRules.JudgeBatch(u.F0, cond.MinF0, cond.TargetF0, u.DeviationSec, false);
                k = b == BatchStatus.Normal ? StatusKind.Run : BatchRules.ToKind(b);
            }
            SetCard(_f0, u.F0, BatchRules.F0, k, "목표 " + BatchRules.F0(cond.TargetF0) + " · 최소 " + BatchRules.F0(cond.MinF0));
        }

        private void ShowHold(UnitSnapshot u, SterCondition cond, bool standby)
        {
            _holdLeft.Status = standby ? StatusKind.Stop : StatusKind.Run;
            if (standby || cond == null || u.Stage == Stage.Heating) { _holdLeft.Value = ""; _holdLeft.Footer = ""; return; }
            int left = cond.HoldMinutes * 60 - u.HoldElapsedSec;
            _holdLeft.Value = BatchRules.Mmss(left);
            _holdLeft.Footer = "경과 " + BatchRules.Mmss(u.HoldElapsedSec);
        }

        private void ShowDeviation(UnitSnapshot u, bool standby, bool deviating)
        {
            if (standby) { _deviation.Value = ""; _deviation.Footer = ""; _deviation.Status = StatusKind.Stop; return; }
            _deviation.Value = u.DeviationSec.ToString();
            _deviation.Footer = "보류 기준 " + BatchRules.HoldDeviationLimitSec + "초";
            _deviation.Status = u.DeviationSec >= BatchRules.HoldDeviationLimitSec || deviating ? StatusKind.Alarm
                : u.DeviationSec > 0 ? StatusKind.Warn : StatusKind.Run;
        }

        private void ShowCharts(UnitSnapshot u, SterCondition cond)
        {
            bool has = u.TempTrend != null && cond != null;
            _tempChart.Reference = has ? (double?)cond.Temp : null;
            _tempChart.XLabels = has ? u.TrendLabels : new string[0];
            _tempChart.SetValues(has ? u.TempTrend : new double[0]);
            _f0Chart.Reference = has ? (double?)cond.TargetF0 : null;
            _f0Chart.LowerLimit = has ? (double?)cond.MinF0 : null;
            _f0Chart.XLabels = has ? u.TrendLabels : new string[0];
            _f0Chart.SetValues(has ? u.F0Trend : new double[0]);
        }

        private void ShowQaButton(UnitSnapshot u)
        {
            BatchRecord b = u.Stage == Stage.Done ? _source.GetBatch(u.BatchNo) : null;
            bool pending = b != null && b.Verdict.Length == 0;
            _qaButton.Enabled = pending;
            if (pending) _qaReason.Text = "";
            else if (u.Stage == Stage.Standby) _qaReason.Text = "배치 없음";
            else if (b != null) _qaReason.Text = "판정 완료 · " + b.Verdict;
            else _qaReason.Text = u.Unit + "호기 " + BatchRules.StageText(u.Stage) + " 중 · 완료 후 판정";
        }

        private void OpenQaDialog()
        {
            UnitSnapshot u = _units[_selected];
            BatchRecord b = u.Stage == Stage.Done ? _source.GetBatch(u.BatchNo) : null;
            if (b == null || b.Verdict.Length > 0) return;   // 막힌 동작: 버튼과 같은 조건
            using (var dlg = new QaJudgeDialog(b, _source.CheckQaBadge))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                string error = _source.SaveVerdict(b.BatchNo, dlg.Verdict, dlg.Remark, dlg.QaBadge, _source.Now);
                if (error != null) { ApcDialog.Warn(FindForm(), error); return; }
                ShowAll();
            }
        }

        private void OpenHistory()
        {
            using (var form = new HistoryForm(_source)) form.ShowDialog(FindForm());
            ShowAll();   // 조회 창에서 본 사이 판정이 바뀌었을 수 있다
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, ShowLamp = true };
        }

        // 값이 없으면 빈 문자열(램프는 Stop) — 0이나 '-'를 쓰지 않는다
        private static void SetCard(ApcValueCard card, double? value, Func<double, string> format, StatusKind status, string footer)
        {
            card.Value = value.HasValue ? format(value.Value) : "";
            card.Status = value.HasValue ? status : StatusKind.Stop;
            card.Footer = footer;
        }
    }
}
