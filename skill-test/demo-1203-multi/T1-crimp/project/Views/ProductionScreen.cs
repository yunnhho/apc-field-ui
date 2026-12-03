using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CrimpCellOps.Data;

namespace CrimpCellOps.Views
{
    /// <summary>생산 진행: 양품·불량·달성률(가장 크게) + 판정판, 압착 높이 추이, 어플리케이터 수명, 시간대별 실적. 불량 등록·작업 종료 dialog를 연다.</summary>
    internal sealed class ProductionScreen : ScreenBase
    {
        private const int RecentRows = 8;
        private const int ChartPoints = 30;

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _good = Card("양품", "EA");
        private readonly ApcValueCard _bad = Card("불량", "EA");
        private readonly ApcValueCard _achieve = Card("달성률", "%");
        private readonly ApcButton _defect = Button("불량 등록", ApcButtonVariant.Primary, 150);
        private readonly ApcButton _end = Button("작업 종료", ApcButtonVariant.Normal, 150);
        private readonly Label _reason = Caption("");
        private readonly ApcTrendChart _chart = new ApcTrendChart { Dock = DockStyle.Fill, YMin = null };
        private readonly ApcGrid _recent = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcValueCard _life = Card("어플리케이터", "%");
        private readonly ApcBar _lifeBar = new ApcBar { Dock = DockStyle.Bottom, Minimum = 0, Maximum = CrimpRules.ApplicatorLife };
        private readonly ApcGrid _hourly = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public event EventHandler WorkEnded;

        public ProductionScreen() : this(new SampleMainViewSource(true)) { }

        public ProductionScreen(IMainViewSource source) : base("생산 진행")
        {
            _source = source;
            _chart.Reference = (double)CrimpRules.HeightNominal;
            _chart.UpperLimit = (double)(CrimpRules.HeightNominal + CrimpRules.HeightTolerance);
            _chart.LowerLimit = (double)(CrimpRules.HeightNominal - CrimpRules.HeightTolerance);

            _recent.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _recent.Columns.Add("time", "시각");
            _recent.Columns.Add("height", "C/H (mm)");
            FillColumns(_recent);
            _hourly.Columns.Add("hour", "시간대");
            _hourly.Columns.Add("good", "양품");
            _hourly.Columns.Add("bad", "불량");
            _hourly.Columns.Add("rate", "불량률 (%)");
            FillColumns(_hourly);

            var lifePanel = new Panel { Dock = DockStyle.Fill };
            lifePanel.Controls.Add(_life);
            lifePanel.Controls.Add(_lifeBar);
            _lifeBar.Height = S(40);
            _lifeBar.Margin = new Padding(0);

            _defect.Click += (s, e) => OpenDefectDialog();
            _end.Click += (s, e) => OpenEndDialog();

            // 도킹: Fill(시간대 표) 먼저, 아래 줄부터 위로
            Body.Controls.Add(Titled("시간대별 실적", _hourly));
            int midHeight = TitledHeight(ApcGrid.HeightForRows(RecentRows));
            Body.Controls.Add(Columns(midHeight, new Control[]
            {
                Titled("압착 높이 (C/H) 최근 " + ChartPoints + "회 · 기준 1.200 ± 0.030 mm", _chart),
                Titled("최근 측정", _recent),
                Titled("어플리케이터 누적 타수", lifePanel)
            }, new[] { 50f, 25f, 25f }));
            Body.Controls.Add(Row(_defect, _end, _reason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _good, _bad, _achieve }, new[] { 40f, 20f, 20f, 20f }));
            Reload();
        }

        private static void FillColumns(ApcGrid grid)
        {
            foreach (DataGridViewColumn c in grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        /// <summary>데이터 원본에서 다시 읽어 화면을 갱신한다(탭을 열 때, dialog 뒤).</summary>
        public void Reload()
        {
            WorkSnapshot cur = _source.GetCurrent();
            IList<HeightReading> heights = _source.GetRecentHeights();
            ShowChart(heights);
            ShowRecent(heights);
            ShowHourly(_source.GetHourly());
            ShowCards(cur);
            ShowLife(cur);
            int streak = CrimpRules.TrailingNgCount(heights);
            bool required = _source.DefectRegistrationRequired;
            ShowJudge(cur, streak, required);
            ShowButtons(cur, required);
        }

        private void ShowChart(IList<HeightReading> heights)
        {
            var values = new List<double>();
            int first = Math.Max(0, heights.Count - ChartPoints);
            for (int i = first; i < heights.Count; i++) values.Add((double)heights[i].Value);
            _chart.SetValues(values);
            _chart.XLabels = values.Count == 0 ? new string[0]
                : new[] { CrimpRules.Time(heights[first].Time), CrimpRules.Time(heights[heights.Count - 1].Time) };
        }

        private void ShowRecent(IList<HeightReading> heights)
        {
            _recent.Rows.Clear();
            for (int i = heights.Count - 1; i >= 0 && _recent.Rows.Count < RecentRows; i--)
            {
                bool ok = CrimpRules.IsHeightOk(heights[i].Value);
                _recent.Rows.Add(new ApcLampValue(ok ? StatusKind.Run : StatusKind.Alarm, ok ? "OK" : "NG"),
                    CrimpRules.Time(heights[i].Time), CrimpRules.Height(heights[i].Value));
                if (!ok) EmphasizeNg(_recent.Rows[_recent.Rows.Count - 1].Cells[2]);
            }
        }

        private static void EmphasizeNg(DataGridViewCell cell)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
        }

        private void ShowHourly(IList<HourlyRow> rows)
        {
            _hourly.Rows.Clear();
            for (int i = rows.Count - 1; i >= 0; i--)   // 현재 시간대가 맨 위
            {
                HourlyRow r = rows[i];
                _hourly.Rows.Add(CrimpRules.HourRange(r.HourStart), CrimpRules.Qty(r.Good), CrimpRules.Qty(r.Bad),
                    r.Good + r.Bad == 0 ? "" : CrimpRules.Percent(CrimpRules.DefectRatePercent(r.Good, r.Bad)));
                if (CrimpRules.IsDefectRateOver(r.Good, r.Bad)) EmphasizeNg(_hourly.Rows[_hourly.Rows.Count - 1].Cells[3]);
            }
        }

        private void ShowCards(WorkSnapshot cur)
        {
            foreach (var card in new[] { _good, _bad, _achieve }) { card.Status = cur == null ? StatusKind.Stop : StatusKind.Run; card.ValueStatus = null; card.FooterStatus = null; }
            if (cur == null)
            {
                _good.Value = _bad.Value = _achieve.Value = "";
                _good.Footer = _bad.Footer = _achieve.Footer = "";
                return;
            }
            bool over = CrimpRules.IsDefectRateOver(cur.Good, cur.Bad);
            _good.Value = CrimpRules.Qty(cur.Good);
            _good.Footer = "목표 " + CrimpRules.Qty(cur.TargetQty);
            _bad.Value = CrimpRules.Qty(cur.Bad);
            _bad.ValueStatus = cur.Bad > 0 ? StatusKind.Alarm : (StatusKind?)null;
            _bad.Footer = "불량률 " + CrimpRules.Percent(CrimpRules.DefectRatePercent(cur.Good, cur.Bad)) + " % · 한도 " + CrimpRules.Percent(CrimpRules.DefectRateLimitPercent);
            _bad.FooterStatus = over ? StatusKind.Alarm : (StatusKind?)null;
            _achieve.Value = CrimpRules.Percent(CrimpRules.AchievementPercent(cur.Good, cur.TargetQty));
            _achieve.Footer = "잔여 " + CrimpRules.Qty(Math.Max(0, cur.TargetQty - cur.Good)) + " EA";
        }

        private void ShowLife(WorkSnapshot cur)
        {
            if (cur == null || cur.ApplicatorHits < 0)
            {
                _life.Value = _life.Footer = "";
                _life.Status = StatusKind.Stop;
                _lifeBar.Value = double.NaN;
                _lifeBar.Reference = double.NaN;
                return;
            }
            StatusKind kind = CrimpRules.JudgeApplicator(cur.ApplicatorHits);
            _life.Title = cur.ApplicatorId + " 수명 사용";
            _life.Value = CrimpRules.Percent(CrimpRules.ApplicatorPercent(cur.ApplicatorHits));
            _life.Footer = CrimpRules.Qty(cur.ApplicatorHits) + " / " + CrimpRules.Qty(CrimpRules.ApplicatorLife) + " 타";
            _life.Status = kind;
            _lifeBar.Value = cur.ApplicatorHits;
            _lifeBar.Status = kind == StatusKind.Run ? StatusKind.Run : kind;
            _lifeBar.Reference = CrimpRules.ApplicatorLife * CrimpRules.ApplicatorWarnPercent / 100.0;   // 경고 시작선
            _lifeBar.Text = "";
        }

        private void ShowJudge(WorkSnapshot cur, int streak, bool registrationRequired)
        {
            if (cur == null) { Set(StatusKind.Stop, "진행 중 지시 없음", "작업 시작 화면에서 지시를 스캔하세요"); return; }
            if (streak >= CrimpRules.NgStreakLimit)
            {
                Set(StatusKind.Alarm, "압착 높이 연속 NG", streak + "회 연속 · " + (registrationRequired ? "불량 등록 후 종료 가능" : "설비 점검"));
                return;
            }
            if (CrimpRules.IsDefectRateOver(cur.Good, cur.Bad))
            {
                Set(StatusKind.Warn, "불량률 한도 초과", CrimpRules.Percent(CrimpRules.DefectRatePercent(cur.Good, cur.Bad)) + " % · 종료 시 반장 확인");
                return;
            }
            StatusKind life = cur.ApplicatorHits < 0 ? StatusKind.Run : CrimpRules.JudgeApplicator(cur.ApplicatorHits);
            if (life == StatusKind.Alarm) { Set(StatusKind.Alarm, "어플리케이터 수명 초과", cur.ApplicatorId + " · 교체 필요"); return; }
            if (life == StatusKind.Warn) { Set(StatusKind.Warn, "어플리케이터 수명 임박", cur.ApplicatorId + " · 교체 준비"); return; }
            Set(StatusKind.Run, "생산 중", cur.OrderNo + " · " + cur.Product);
        }

        private void Set(StatusKind status, string text, string sub)
        {
            _judge.Status = status;
            _judge.Text = text;
            _judge.SubText = sub;
        }

        private void ShowButtons(WorkSnapshot cur, bool registrationRequired)
        {
            _defect.Enabled = cur != null;
            _end.Enabled = cur != null && !registrationRequired;
            _reason.Text = cur == null ? "진행 중 지시 없음" : registrationRequired ? "C/H 연속 NG · 불량 등록 후 작업 종료 가능" : "";
        }

        private void OpenDefectDialog()
        {
            WorkSnapshot cur = _source.GetCurrent();
            if (cur == null) return;
            using (var dlg = new DefectDialog(cur.OrderNo, cur.Product))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.RegisterDefect(dlg.DefectType, dlg.Quantity, dlg.OperatorId);
            }
            Reload();
        }

        private void OpenEndDialog()
        {
            WorkSnapshot cur = _source.GetCurrent();
            if (cur == null) return;
            using (var dlg = new EndWorkDialog(cur))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.EndWork(dlg.OperatorId, dlg.ForemanId);
            }
            Reload();
            var handler = WorkEnded;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
