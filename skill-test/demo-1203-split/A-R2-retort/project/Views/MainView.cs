using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;

namespace RetortBatchRecorder.Views
{
    /// <summary>
    /// 메인 화면. 위에서부터: 라인 전체 판정판(가장 나쁜 살균기) → 스캔 줄(카트 스캔 + [배치 시작]) → 살균기 4대 타일(선택)
    /// → 선택 살균기의 현재 배치(카드·추이, 왼쪽) · 투입 카트(오른쪽, 스캔한 카트가 쌓이는 곳).
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed partial class MainView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly RetortState[] _retorts;
        private readonly Dictionary<int, List<CartInfo>> _staged = new Dictionary<int, List<CartInfo>>();
        private int _selected;   // 0~3

        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[4];
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcTextBox _target = new ApcTextBox { ReadOnly = true, Width = S(110) };
        private readonly ApcScanBox _scan = new ApcScanBox { Width = S(300) };
        private readonly ApcButton _start = Button("배치 시작", ApcButtonVariant.Primary, 130);
        private readonly Label _startReason = Caption("");

        private readonly ApcInfoStrip _batchStrip = new ApcInfoStrip();
        private readonly ApcValueCard _pv1 = Card("온도 PV 1", "℃");
        private readonly ApcValueCard _pv2 = Card("냉점 온도 PV 2", "℃");
        private readonly ApcValueCard _pressure = Card("압력", "kgf/cm²");
        private readonly ApcValueCard _f0 = Card("F0 누적", "분");
        private readonly ApcValueCard _remain = Card("유지 남은 시간", "");
        private readonly ApcValueCard _deviation = Card("온도 편차 누적", "초");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcTrendChart _f0Chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = 0 };
        private readonly Panel _detailCell;
        private readonly Label _qaReason = Caption("");
        private readonly ApcButton _qa = Button("QA 판정", ApcButtonVariant.Normal, 130);

        private readonly ApcGrid _cartGrid = new ApcGrid { ReadOnly = true, ClearInitialSelection = true, Dock = DockStyle.Top };
        private readonly ApcInfoStrip _productStrip = new ApcInfoStrip();
        private readonly ApcInfoStrip _condStrip = new ApcInfoStrip();
        private readonly Panel _cartCell;
        private readonly ApcGrid _eventGrid = new ApcGrid { ReadOnly = true, Dock = DockStyle.Fill };
        private readonly Label _removeReason = Caption("");
        private readonly ApcButton _remove = Button("선택 카트 빼기", ApcButtonVariant.Normal, 150);

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("레토르트 살균 배치 기록")
        {
            _source = source;
            _retorts = source.GetRetorts();
            for (int n = 1; n <= _retorts.Length; n++)
                _staged[n] = source.GetPendingCarts(n).Select(source.LookupCart).Where(c => c != null).ToList();

            _batchStrip.SetItems("배치 번호", "시작", "카트 수", "수량");
            _productStrip.SetItems("제품");
            _condStrip.SetItems("살균 조건");
            _cartGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _cartGrid.Columns.Add("cart", "카트");
            _cartGrid.Columns.Add("lot", "생산 Lot");
            _cartGrid.Columns.Add("code", "살균 조건");
            _cartGrid.Columns.Add("qty", "수량");
            _cartGrid.Columns.Add("elapsed", "충전 후(mm:ss)");
            foreach (DataGridViewColumn c in _cartGrid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _cartGrid.Height = ApcGrid.HeightForRows(RetortRules.MaxCarts);

            for (int i = 0; i < _tiles.Length; i++)
            {
                int index = i;
                var tile = new ApcStatusTile { Dock = DockStyle.Fill };
                tile.Click += (s, e) => Select(index);
                tile.DoubleClick += (s, e) => { Select(index); if (_qa.Enabled) OpenQa(); };
                _tiles[i] = tile;
            }

            _scan.Scanned += (s, e) => e.Accepted = OnScan(e.Code);
            _start.Click += (s, e) => StartBatch();
            _qa.Click += (s, e) => OpenQa();
            _remove.Click += (s, e) => RemoveSelectedCart();
            var history = Button("배치 기록 조회", ApcButtonVariant.Normal, 150);
            history.Click += (s, e) => { using (var f = new BatchHistoryForm(_source)) f.ShowDialog(FindForm()); };

            var detail = new Panel { Dock = DockStyle.Fill };
            detail.Controls.Add(FillColumns(new Control[] { Titled("냉점 온도 (℃)", _tempChart), Titled("F0 누적 (분)", _f0Chart) }));
            detail.Controls.Add(Columns(S(120), new Control[] { _pv1, _pv2, _pressure, _f0, _remain, _deviation }));
            detail.Controls.Add(Row(_batchStrip));
            _detailCell = Titled("", detail, _qaReason, _qa, history);

            var carts = new Panel { Dock = DockStyle.Fill };
            carts.Controls.Add(Row(_condStrip));
            carts.Controls.Add(Row(_productStrip));
            carts.Controls.Add(_cartGrid);
            _cartCell = Titled("", carts, _removeReason, _remove);
            BuildEventGrid();

            // 오른쪽 열: 최근 이벤트(Fill) 위에 투입 카트(고정 높이: 표 4행 + 제품·조건 줄 둘)
            var rightColumn = new Panel { Dock = DockStyle.Fill };
            rightColumn.Controls.Add(Titled("최근 이벤트", _eventGrid));
            int cartContentHeight = ApcGrid.HeightForRows(RetortRules.MaxCarts) + 2 * (S(ApcLayout.FieldHeight) + S(ApcLayout.RowGap));
            rightColumn.Controls.Add(Columns(TitledHeight(cartContentHeight, true), new Control[] { _cartCell }));

            // Top 도킹은 나중에 Add한 것이 위 → 아래(Fill) 먼저
            Body.Controls.Add(FillColumns(new Control[] { _detailCell, rightColumn }, new[] { 62f, 38f }));
            Body.Controls.Add(Columns(S(96), _tiles));
            Body.Controls.Add(Row(Caption("투입 호기"), _target, Caption("카트"), _scan, _start, _startReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            _selected = WorstRetortIndex();
            Reload();
            _cartGrid.SelectionChanged += (s, e) => ShowRemoveState();   // 이벤트는 마지막에 구독
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // 처음 열 때 선택: 가장 나쁜 살균기(알람 → 주의 → 첫 번째). 원인이 바로 카드·그래프에 보이게.
        private int WorstRetortIndex()
        {
            for (int i = 0; i < _retorts.Length; i++) if (JudgeOf(_retorts[i]).Status == StatusKind.Alarm) return i;
            for (int i = 0; i < _retorts.Length; i++) if (JudgeOf(_retorts[i]).Status == StatusKind.Warn) return i;
            return 0;
        }

        private Verdict JudgeOf(RetortState r) { return RetortRules.JudgeRetort(r, ConditionOf(r)); }

        private void BuildEventGrid()
        {
            _eventGrid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _eventGrid.Columns.Add("start", "시작");
            _eventGrid.Columns.Add("end", "종료");
            _eventGrid.Columns.Add("retort", "호기");
            _eventGrid.Columns.Add("item", "내용");
            _eventGrid.Columns.Add("value", "값");
            foreach (DataGridViewColumn c in _eventGrid.Columns)
                if (!(c is ApcLampColumn) && c.Name != "item") c.Width = S(c.Name == "start" ? 190 : c.Name == "end" ? 100 : 80);
            _eventGrid.Columns["item"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;   // 긴 글 열 하나만 Fill
            _eventGrid.Columns["item"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private void ShowEvents()
        {
            _eventGrid.Rows.Clear();
            foreach (RetortEvent e in _source.GetRecentEvents())
            {
                _eventGrid.Rows.Add(e.IsAlarm ? StatusKind.Alarm : StatusKind.Info, e.Start.ToString("yyyy-MM-dd HH:mm:ss"), e.IsOngoing ? "진행 중" : e.End.ToString("HH:mm:ss"),
                    e.Retort + "호기", e.Item, double.IsNaN(e.Extreme) ? "" : e.Extreme.ToString(e.Decimals == 1 ? "0.0" : "0.00"));
            }
        }

        private RetortState Current { get { return _retorts[_selected]; } }

        private SterCondition ConditionOf(RetortState r) { return r.SterCode == null ? null : _source.GetCondition(r.SterCode); }

        private void Select(int index)
        {
            _selected = index;
            Reload();
        }

        // ---- 화면 갱신 (선택·스캔·시작·판정 뒤에 한 번에) ----

        private void Reload()
        {
            ShowTilesAndJudge();
            ShowEvents();
            RetortState r = Current;
            SterCondition cond = ConditionOf(r);
            Verdict v = cond == null ? RetortRules.JudgeRetort(r, null) : RetortRules.JudgeRetort(r, cond);
            ShowDetail(r, cond, v);
            ShowCarts(r);
            ShowStartState();
            ShowQaState(r);
            ShowRemoveState();
        }

        private void ShowTilesAndJudge()
        {
            var verdicts = new List<KeyValuePair<RetortState, Verdict>>();
            for (int i = 0; i < _retorts.Length; i++)
            {
                RetortState r = _retorts[i];
                Verdict v = RetortRules.JudgeRetort(r, ConditionOf(r));
                string word = RetortRules.StageWord(r.Stage) + (r.Stage == RetortStage.Done && (v.Word == "주의" || v.Word == "보류") ? " · " + v.Word : "");
                _tiles[i].Text = r.Number + "호기  " + word;
                _tiles[i].Status = v.Status;
                _tiles[i].Selected = i == _selected;
                verdicts.Add(new KeyValuePair<RetortState, Verdict>(r, v));
            }
            ShowLineJudge(verdicts);
        }

        // 판정판은 라인 전체: 가장 나쁜 살균기를 이름과 함께. 같은 등급이 여러 대면 건수 + 앞의 두 대.
        private void ShowLineJudge(List<KeyValuePair<RetortState, Verdict>> all)
        {
            StatusKind worst = all.Any(p => p.Value.Status == StatusKind.Alarm) ? StatusKind.Alarm
                : all.Any(p => p.Value.Status == StatusKind.Warn) ? StatusKind.Warn : StatusKind.Run;
            var worstOnes = all.Where(p => p.Value.Status == worst).ToList();
            _judge.Status = worst;
            if (worst == StatusKind.Run)
            {
                _judge.Text = "정상";
                int busy = all.Count(p => RetortRules.IsBusy(p.Key.Stage));
                _judge.SubText = "가동 " + busy + "대 · 대기 " + all.Count(p => p.Key.Stage == RetortStage.Idle) + "대";
            }
            else if (worstOnes.Count == 1)
            {
                _judge.Text = worstOnes[0].Key.Number + "호기 " + worstOnes[0].Value.Word;
                _judge.SubText = worstOnes[0].Value.Reason;
            }
            else
            {
                _judge.Text = (worst == StatusKind.Alarm ? "알람 " : "주의 ") + worstOnes.Count + "건";
                _judge.SubText = string.Join(" · ", worstOnes.Take(2).Select(p => p.Key.Number + "호기 " + p.Value.Word).ToArray());
            }
        }

        private void ShowDetail(RetortState r, SterCondition cond, Verdict v)
        {
            _detailCell.Text = r.Number + "호기 현재 배치";
            bool has = r.Stage != RetortStage.Idle;
            _batchStrip.SetValue("배치 번호", has ? r.BatchNo : "");
            _batchStrip.SetValue("시작", has ? r.StartTime.ToString("HH:mm:ss") : "");
            _batchStrip.SetValue("카트 수", has ? r.Carts.Length + "대" : "");
            _batchStrip.SetValue("수량", has ? r.Qty.ToString("#,0") : "");
            _batchStrip.Width = _batchStrip.PreferredWidth;

            bool hold = r.Stage == RetortStage.Holding;
            bool deviating = cond != null && RetortRules.IsDeviating(r, cond);
            ShowCard(_pv1, has, r.Pv1.ToString("0.0"), cond == null ? "" : "살균 온도 " + cond.Temp.ToString("0.0"), deviating ? StatusKind.Alarm : StatusKind.Run, hold);
            ShowCard(_pv2, has, r.Pv2.ToString("0.0"), "", StatusKind.Run, false);
            bool coolingLow = RetortRules.IsPressureLow(r);
            ShowCard(_pressure, has, r.Pressure.ToString("0.00"), r.Stage == RetortStage.Cooling ? "냉각 하한 " + RetortRules.CoolingPressureMin.ToString("0.00") : "",
                coolingLow ? StatusKind.Alarm : StatusKind.Run, r.Stage == RetortStage.Cooling);
            StatusKind f0Status = r.Stage == RetortStage.Done && cond != null ? RetortRules.JudgeF0(r.F0, cond).Status : StatusKind.Run;
            ShowCard(_f0, has, r.F0.ToString("0.0"), cond == null ? "" : "최소 " + cond.MinF0.ToString("0.0") + " · 목표 " + cond.TargetF0.ToString("0.0"), f0Status, r.Stage == RetortStage.Done);

            bool remainKnown = has && r.Stage != RetortStage.Heating && cond != null;
            int remain = hold ? cond.HoldMinutes * 60 - r.HoldElapsedSec : 0;
            ShowCard(_remain, remainKnown, RetortRules.Mmss(remain), hold ? "경과 " + RetortRules.Mmss(r.HoldElapsedSec) : "", StatusKind.Run, false);
            StatusKind devStatus = r.DeviationSec >= RetortRules.DeviationHoldSeconds ? StatusKind.Alarm : r.DeviationSec > 0 ? StatusKind.Warn : StatusKind.Run;
            ShowCard(_deviation, has, r.DeviationSec.ToString(), "보류 기준 " + RetortRules.DeviationHoldSeconds, devStatus, has);

            _tempChart.Reference = cond == null ? (double?)null : cond.Temp;
            _tempChart.XLabels = r.XLabels;
            _tempChart.SetValues(r.TempSeries);
            _f0Chart.Reference = cond == null ? (double?)null : cond.TargetF0;
            _f0Chart.LowerLimit = cond == null ? (double?)null : cond.MinF0;
            _f0Chart.XLabels = r.XLabels;
            _f0Chart.SetValues(r.F0Series);
        }

        // 값이 없으면(대기·통신 전) 비우고 Stop, 판정 없는 값은 Run(진행 중) — 빨강은 이상인 대상에만
        private static void ShowCard(ApcValueCard card, bool hasValue, string value, string footer, StatusKind status, bool showLamp)
        {
            card.Value = hasValue ? value : "";
            card.Footer = hasValue ? footer : "";
            card.Status = hasValue ? status : StatusKind.Stop;
            card.ShowLamp = hasValue && showLamp;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }
    }
}
