using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using FinalTestYieldMonitor.Data;

namespace FinalTestYieldMonitor.Views
{
    /// <summary>
    /// Final Test 수율·Bin 모니터링. 판정판(라인 전체 최악 테스터) + 수율 카드 → [미달 Lot 처리] → 테스터 타일 →
    /// 선택 테스터의 Lot 정보 → Hard Bin · Soft Bin 상위 5 · 수율 추이 → Lot 결과 이력.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int BinRows = 4;

        private readonly IMainViewSource _source;
        private readonly IList<TesterInfo> _testers;
        private IList<LotResult> _lots;
        private readonly ApcStatusTile[] _tiles;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _first = new ApcValueCard { Title = "최초 수율", Unit = "%", Dock = DockStyle.Fill };
        private readonly ApcValueCard _final = new ApcValueCard { Title = "최종 수율", Unit = "%", Dock = DockStyle.Fill };
        private readonly ApcButton _open = Button("미달 Lot 처리", ApcButtonVariant.Primary, 200);
        private readonly Label _openReason = Caption("");
        private readonly ApcInfoStrip _lotInfo = new ApcInfoStrip { Dock = DockStyle.Fill };
        private readonly ApcGrid _hard = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcGrid _soft = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcTrendChart _trend = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly ApcGrid _history = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private Panel _trendCell;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("Final Test 수율·Bin 모니터링")
        {
            _source = source;
            _testers = source.GetTesters();
            _lots = source.GetLotResults();

            _tiles = new ApcStatusTile[_testers.Count];
            var tileCells = new Control[_testers.Count];
            for (int i = 0; i < _tiles.Length; i++)
            {
                _tiles[i] = new ApcStatusTile { Dock = DockStyle.Fill };
                tileCells[i] = _tiles[i];
            }

            _lotInfo.SetItems("Lot ID", "고객", "제품", "프로그램", "온도(℃)", "투입(개)", "진행(개)");
            BuildBinGrids();
            BuildHistoryColumns();

            _trend.LowerLimit = (double)YieldRule.MinFinalYield;
            _trend.XLabels = new[] { "10 Lot 전", "5 Lot 전", "최근" };
            _trendCell = Titled("최근 Lot 수율 추이 (%)", _trend);
            int binHeight = TitledHeight(ApcGrid.HeightForRows(BinRows));
            var binRow = Columns(binHeight, new Control[] { Titled("Hard Bin 분포 (Bin 1 양품)", _hard), Titled("Soft Bin 상위 5", _soft), _trendCell },
                new[] { 40f, 28f, 32f });

            // Top 도킹은 나중에 Add한 것이 위 → 이력(Fill) 먼저, 그다음 아래 줄부터
            Body.Controls.Add(Titled("Lot 결과 이력", _history));
            Body.Controls.Add(binRow);
            Body.Controls.Add(Columns(_lotInfo.Height, new Control[] { _lotInfo }));
            Body.Controls.Add(Columns(S(96), tileCells));
            Body.Controls.Add(Row(_open, _openReason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _first, _final }, new[] { 52f, 24f, 24f }));

            ShowLineJudge();
            ShowHistory(null);
            SelectTester(WorstTesterIndex());
            SelectFirstActionableLot();

            // 이벤트는 모든 컨트롤을 만든 뒤 마지막에 연결
            for (int i = 0; i < _tiles.Length; i++)
            {
                int index = i;
                _tiles[i].Click += (s, e) => SelectTester(index);
            }
            _history.SelectionChanged += (s, e) => UpdateAction();
            _open.Click += (s, e) => OpenOcap();
        }

        // ---------- 판정판 ----------

        private int WorstTesterIndex()
        {
            for (int i = 0; i < _testers.Count; i++) if (_testers[i].Status == StatusKind.Alarm) return i;
            return 0;
        }

        // 판정판은 라인 전체를 말한다(타일 선택과 무관): 알람 테스터가 있으면 그 이름과 원인, 없으면 정상.
        private void ShowLineJudge()
        {
            var alarms = new List<TesterInfo>();
            foreach (var t in _testers) if (t.Status == StatusKind.Alarm) alarms.Add(t);
            if (alarms.Count == 0)
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "정상";
                _judge.SubText = "수율 기준 " + YieldRule.Fmt(YieldRule.MinFinalYield) + " % 이상";
                return;
            }
            _judge.Status = StatusKind.Alarm;
            if (alarms.Count == 1)
            {
                var t = alarms[0];
                _judge.Text = t.Id + " 알람";
                string cause = t.CauseNote.Length > 0 ? t.CauseNote : "Lot " + t.LotId;
                _judge.SubText = "수율 " + YieldRule.Fmt(t.FinalYield) + " % · " + cause;
            }
            else
            {
                _judge.Text = "수율 미달 " + alarms.Count + "대";
                _judge.SubText = alarms[0].Id + " " + YieldRule.Fmt(alarms[0].FinalYield) + " % · " + alarms[1].Id + " " + YieldRule.Fmt(alarms[1].FinalYield) + " %";
            }
        }

        // ---------- 선택 테스터 ----------

        private void SelectTester(int index)
        {
            for (int i = 0; i < _tiles.Length; i++)
            {
                var t = _testers[i];
                _tiles[i].Text = t.Id + "  " + t.StateWord + (t.HasLot ? " " + YieldRule.Fmt(t.FinalYield) + " %" : "");
                _tiles[i].Status = t.Status;
                _tiles[i].Selected = i == index;
            }
            var sel = _testers[index];
            ShowLotInfo(sel);
            ShowYieldCards(sel);
            ShowHardBins(sel);
            ShowSoftBins(sel);
            _trend.SetValues(ToDoubles(sel.Trend));
        }

        private void ShowLotInfo(TesterInfo t)
        {
            _lotInfo.SetValue("Lot ID", t.LotId);
            _lotInfo.SetValue("고객", t.Customer);
            _lotInfo.SetValue("제품", t.Product);
            _lotInfo.SetValue("프로그램", t.ProgramVersion);
            _lotInfo.SetValue("온도(℃)", t.HasLot ? t.Temperature.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) : "");
            _lotInfo.SetValue("투입(개)", t.HasLot ? YieldRule.Count(t.Input) : "");
            _lotInfo.SetValue("진행(개)", t.HasLot ? YieldRule.Count(t.Tested) : "");
        }

        private void ShowYieldCards(TesterInfo t)
        {
            _first.Value = t.HasLot ? YieldRule.Fmt(t.FirstYield) : "";
            _first.Footer = t.HasLot ? "재테스트 전 · 양품 " + YieldRule.Count(t.GoodFirst) : "";
            _first.Status = t.HasLot ? StatusKind.Run : StatusKind.Stop;   // 최초 수율은 기준 없음
            _final.Value = t.HasLot ? YieldRule.Fmt(t.FinalYield) : "";
            _final.Footer = t.HasLot ? "재테스트 후 · 양품 " + YieldRule.Count(t.GoodFinal) : "";
            _final.Status = t.HasLot ? YieldRule.Judge(t.FinalYield) : StatusKind.Stop;
        }

        // ---------- Bin 표(가로: 분류가 열, 항목이 행) ----------

        private void BuildBinGrids()
        {
            _hard.Columns.Add("item", "항목");
            for (int b = 1; b <= 8; b++) _hard.Columns.Add("b" + b, "Bin " + b);
            _soft.Columns.Add("item", "항목");
            for (int r = 1; r <= 5; r++) _soft.Columns.Add("r" + r, r + "위");
            foreach (DataGridViewColumn c in _hard.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (DataGridViewColumn c in _soft.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            FixWidth(_hard.Columns["item"], ItemColumnPx + 30);
            FixWidth(_soft.Columns["item"], ItemColumnPx);
        }

        private const int ItemColumnPx = 110, TimeColumnPx = 190;

        private static void FixWidth(DataGridViewColumn column, int px)
        {
            column.AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            column.Width = ApcTheme.Px(px);
        }

        private void ShowHardBins(TesterInfo t)
        {
            var kind = new object[9]; var count = new object[9]; var pct = new object[9]; var share = new object[9];
            kind[0] = "구분"; count[0] = "수량(개)"; pct[0] = "비율(%)"; share[0] = "불량 중 비중(%)";
            int fail = t.Tested - t.GoodFinal;
            for (int b = 0; b < 8; b++)
            {
                kind[b + 1] = b == 0 ? "양품" : "불량";
                count[b + 1] = t.HasLot ? YieldRule.Count(t.HardBins[b]) : "";
                pct[b + 1] = t.HasLot ? YieldRule.Fmt(YieldRule.Pct(t.HardBins[b], t.Tested)) : "";
                share[b + 1] = t.HasLot && b > 0 ? YieldRule.Fmt(YieldRule.Pct(t.HardBins[b], fail)) : "";
            }
            _hard.Rows.Clear();
            _hard.Rows.Add(kind); _hard.Rows.Add(count); _hard.Rows.Add(pct); _hard.Rows.Add(share);
        }

        private void ShowSoftBins(TesterInfo t)
        {
            var name = new object[6]; var hard = new object[6]; var count = new object[6]; var pct = new object[6];
            name[0] = "Soft Bin"; hard[0] = "Hard Bin"; count[0] = "수량(개)"; pct[0] = "비율(%)";
            for (int r = 0; r < 5; r++)
            {
                bool has = r < t.SoftTop.Length;
                name[r + 1] = has ? t.SoftTop[r].Name : "";
                hard[r + 1] = has ? "Bin " + t.SoftTop[r].HardBin : "";
                count[r + 1] = has ? YieldRule.Count(t.SoftTop[r].Count) : "";
                pct[r + 1] = has ? YieldRule.Fmt(YieldRule.Pct(t.SoftTop[r].Count, t.Tested)) : "";
            }
            _soft.Rows.Clear();
            _soft.Rows.Add(name); _soft.Rows.Add(hard); _soft.Rows.Add(count); _soft.Rows.Add(pct);
        }

        private static double[] ToDoubles(decimal[] values)
        {
            var d = new double[values.Length];
            for (int i = 0; i < d.Length; i++) d[i] = (double)values[i];
            return d;
        }

        // ---------- Lot 결과 이력 ----------

        private void BuildHistoryColumns()
        {
            _history.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _history.Columns.Add("end", "종료 시각");
            _history.Columns.Add("lot", "Lot ID");
            _history.Columns.Add("tester", "테스터");
            _history.Columns.Add("cust", "고객");
            _history.Columns.Add("product", "제품");
            _history.Columns.Add("input", "투입(개)");
            _history.Columns.Add("first", "최초 수율(%)");
            _history.Columns.Add("final", "최종 수율(%)");
            _history.Columns.Add("soft", "주요 Soft Bin");
            _history.Columns.Add("softpct", "비율(%)");
            _history.Columns.Add("disp", "처리");
            foreach (DataGridViewColumn c in _history.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            FixWidth(_history.Columns["end"], TimeColumnPx);
        }

        private void ShowHistory(string keepLotId)
        {
            _history.Rows.Clear();
            foreach (var l in _lots)
            {
                StatusKind verdict = YieldRule.Judge(l.FinalYield);
                int row = _history.Rows.Add(new ApcLampValue(verdict, l.IsBelow ? "미달" : "통과"),
                    l.EndTime.HasValue ? l.EndTime.Value.ToString("yyyy-MM-dd HH:mm:ss") : "",
                    l.LotId, l.Tester, l.Customer, l.Product, YieldRule.Count(l.Input),
                    YieldRule.Fmt(l.FirstYield), YieldRule.Fmt(l.FinalYield), l.SoftBin, YieldRule.Fmt(l.SoftBinPct), l.Disposition);
                if (l.IsBelow)
                {
                    var cell = _history.Rows[row].Cells["final"];
                    cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                    cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
                }
                if (keepLotId != null && l.LotId == keepLotId) SelectHistoryRow(row);
            }
        }

        private void SelectHistoryRow(int row)
        {
            _history.ClearSelection();
            _history.Rows[row].Selected = true;
            _history.CurrentCell = _history.Rows[row].Cells["lot"];
        }

        private void SelectFirstActionableLot()
        {
            for (int i = 0; i < _lots.Count; i++) if (_lots[i].NeedsAction) { SelectHistoryRow(i); break; }
            UpdateAction();
        }

        private LotResult SelectedLot()
        {
            var row = _history.CurrentRow;
            return row == null || row.Index >= _lots.Count ? null : _lots[row.Index];
        }

        // ---------- 처리 버튼 ----------

        private void UpdateAction()
        {
            var lot = SelectedLot();
            string reason = lot == null ? "기준 미달 Lot을 선택하세요"
                : !lot.IsBelow ? "기준 미달 Lot이 아닙니다"
                : !lot.NeedsAction ? "처리 완료된 Lot입니다" : "";
            _open.Enabled = reason.Length == 0;
            _openReason.Text = reason;
        }

        private void OpenOcap()
        {
            var lot = SelectedLot();
            if (lot == null || !lot.NeedsAction) return;
            using (var dlg = new OcapDialog(_source.GetOcapCase(lot.LotId)))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.RecordDisposition(lot.LotId, dlg.Decision, dlg.Reason);
            }
            _lots = _source.GetLotResults();
            ShowHistory(lot.LotId);
            UpdateAction();
        }
    }
}
