using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BumperPaintBoothMonitor.Data;

namespace BumperPaintBoothMonitor.Views
{
    /// <summary>
    /// 도장 라인 부스 환경 모니터링. 라인 전체 판정판 + 선택 부스 현재값 카드 → 이탈 조치 버튼·투입 정보 → 부스 타일 → 추이·이탈 이력.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int InitialBooth = PaintSpec.Clear;
        private const string Unregistered = "미등록", NoEffect = "영향 없음";

        private readonly IMainViewSource _source;
        private readonly ApcStatusTile[] _tiles = new ApcStatusTile[PaintSpec.BoothNames.Length];
        private readonly ApcValueCard[] _cards = new ApcValueCard[4];
        private readonly ApcJudgePanel _panel = new ApcJudgePanel();
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcButton _register = Button("이탈 조치 등록", ApcButtonVariant.Primary, 170);
        private readonly Label _registerReason = Caption("");
        private readonly ApcTrendChart _tempChart = new ApcTrendChart(), _humiChart = new ApcTrendChart();
        private readonly Panel _tempTitled, _humiTitled;
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };

        private IList<BoothReading> _booths;
        private IList<Deviation> _deviations;
        private int _selected = InitialBooth;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("도장 라인 부스 환경 모니터링")
        {
            _source = source;
            _booths = source.GetBooths();
            _deviations = source.GetDeviations();

            for (int i = 0; i < _tiles.Length; i++) _tiles[i] = new ApcStatusTile { Dock = DockStyle.Fill };
            for (int i = 0; i < _cards.Length; i++) _cards[i] = new ApcValueCard { Dock = DockStyle.Fill, ShowLamp = true };
            _panel.Dock = DockStyle.Fill;

            _strip.SetItems("투입 행거", "도료 Lot", "색상 코드");
            LineInput input = source.GetLineInput();
            _strip.SetValue("투입 행거", input.Hanger);
            _strip.SetValue("도료 Lot", input.PaintLot);
            _strip.SetValue("색상 코드", input.ColorCode);
            _strip.Dock = DockStyle.None;
            _strip.Width = _strip.PreferredWidth;
            _strip.Margin = new Padding(S(24), 0, 0, 0);

            BuildGrid();
            _tempTitled = Titled("온도 추이", _tempChart);
            _humiTitled = Titled("습도 추이", _humiChart);

            var cells = new Control[1 + _cards.Length];
            cells[0] = _panel;
            Array.Copy(_cards, 0, cells, 1, _cards.Length);

            Body.Controls.Add(FillColumns(new Control[] { _tempTitled, _humiTitled, Titled("환경 이탈 이력", _grid) }, new float[] { 21, 21, 58 }));
            Body.Controls.Add(Columns(S(96), _tiles));
            Body.Controls.Add(Row(_register, _registerReason, _strip));
            Body.Controls.Add(Columns(S(220), cells, new float[] { 36, 16, 16, 16, 16 }));

            ShowAll();
            SelectFirstGridRow();
            UpdateRegisterButton();

            // 이벤트는 마지막에 연결한다(위 구성 중 발생 방지)
            for (int i = 0; i < _tiles.Length; i++)
            {
                int booth = i;
                _tiles[i].Click += (s, e) => { _selected = booth; ShowSelection(); };
            }
            _grid.SelectionChanged += (s, e) => UpdateRegisterButton();
            _register.Click += (s, e) => OpenActionDialog();
        }

        // ---- 표 ----
        private void BuildGrid()
        {
            _grid.Columns.Add("booth", "부스");
            _grid.Columns.Add("item", "항목");
            _grid.Columns.Add("start", "시작");
            _grid.Columns.Add("end", "종료");
            _grid.Columns.Add("dur", "지속 시간");
            _grid.Columns.Add("max", "최대값");
            _grid.Columns.Add("hanger", "영향 행거");
            _grid.Columns.Add("action", "조치");
            _grid.Columns.Add("who", "확인자");
            foreach (string name in new[] { "booth", "start", "end", "dur", "max", "action", "who" }) _grid.Columns[name].Width = S(86);
            _grid.Columns["item"].Width = S(104);
            _grid.Columns["hanger"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["hanger"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            FillGridRows();
        }

        private void FillGridRows()
        {
            _grid.Rows.Clear();
            foreach (Deviation d in _deviations)
            {
                TimeSpan length = (d.End ?? _source.Now) - d.Start;
                int row = _grid.Rows.Add(d.BoothName, d.ItemLabel, d.Start.ToString("HH:mm:ss"), d.End.HasValue ? d.End.Value.ToString("HH:mm:ss") : "진행 중",
                    length.ToString(@"hh\:mm\:ss"), PaintSpec.Format(d.Item, d.Worst), d.HangerText,
                    d.Action.Length == 0 ? Unregistered : d.Action, d.Confirmer);
                _grid.Rows[row].Tag = d;
                // 이탈 중 투입된 행거: 조치가 아직 등록되지 않은 행(진행 중 포함)만 굵은 빨강
                if (d.Action.Length == 0) EmphasizeCell(_grid.Rows[row].Cells["hanger"]);
                if (d.Ongoing) EmphasizeCell(_grid.Rows[row].Cells["end"]);
            }
        }

        private static void EmphasizeCell(DataGridViewCell cell)
        {
            cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private void SelectFirstGridRow()
        {
            if (_grid.Rows.Count == 0) return;
            _grid.CurrentCell = _grid.Rows[0].Cells[0];
            _grid.Rows[0].Selected = true;
        }

        private Deviation SelectedDeviation()
        {
            return _grid.CurrentRow == null ? null : _grid.CurrentRow.Tag as Deviation;
        }

        private void UpdateRegisterButton()
        {
            Deviation d = SelectedDeviation();
            string reason = d == null ? "표에서 이탈을 선택" : (d.Action.Length > 0 ? "조치 등록 완료" : "");
            _register.Enabled = reason.Length == 0;
            _registerReason.Text = reason;
        }

        private void OpenActionDialog()
        {
            Deviation d = SelectedDeviation();
            if (d == null || d.Action.Length > 0) return;
            using (var dlg = new ActionDialog(d))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.RegisterAction(d.Id, dlg.Action, dlg.Remark);
            }
            _deviations = _source.GetDeviations();
            int keep = _grid.CurrentRow == null ? 0 : _grid.CurrentRow.Index;
            FillGridRows();
            if (_grid.Rows.Count > 0)
            {
                _grid.CurrentCell = _grid.Rows[Math.Min(keep, _grid.Rows.Count - 1)].Cells[0];
                _grid.Rows[Math.Min(keep, _grid.Rows.Count - 1)].Selected = true;
            }
            UpdateRegisterButton();
        }

        // ---- 판정·표시 ----
        private static int Rank(StatusKind k)
        {
            return k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : k == StatusKind.Run ? 1 : 0;
        }

        private static StatusKind ItemStatus(BoothReading b, int item)
        {
            return b.Values[item].HasValue && !b.Stopped ? PaintSpec.Judge(Array.IndexOf(PaintSpec.BoothNames, b.Name), item, b.Values[item].Value) : StatusKind.Stop;
        }

        private static StatusKind BoothStatus(BoothReading b)
        {
            if (b.Stopped) return StatusKind.Stop;
            StatusKind worst = StatusKind.Run;
            for (int item = 0; item < b.Values.Length; item++)
            {
                StatusKind k = ItemStatus(b, item);
                if (k != StatusKind.Stop && Rank(k) > Rank(worst)) worst = k;
            }
            return worst;
        }

        private void ShowAll()
        {
            for (int i = 0; i < _tiles.Length; i++)
            {
                StatusKind s = BoothStatus(_booths[i]);
                _tiles[i].Status = s;
                _tiles[i].Text = _booths[i].Name + "  " + PaintSpec.StateWord(s);
            }
            ShowPanel();
            ShowSelection();
        }

        private void ShowSelection()
        {
            for (int i = 0; i < _tiles.Length; i++) _tiles[i].Selected = i == _selected;
            BoothReading b = _booths[_selected];
            for (int item = 0; item < _cards.Length; item++)
            {
                ApcValueCard c = _cards[item];
                double? v = b.Values[item];
                c.Title = b.Name + " " + PaintSpec.ItemNames[item];
                c.Unit = PaintSpec.Units[item];
                c.Value = v.HasValue ? PaintSpec.Format(item, v.Value) : "";
                c.Status = ItemStatus(b, item);
                c.Footer = PaintSpec.RangeText(_selected, item);
            }
            ShowTrend(_tempChart, _tempTitled, PaintSpec.Temp);
            ShowTrend(_humiChart, _humiTitled, PaintSpec.Humi);
        }

        private void ShowTrend(ApcTrendChart chart, Panel titled, int item)
        {
            Range r = PaintSpec.GetRange(_selected, item);
            string title = _booths[_selected].Name + " " + PaintSpec.ItemNames[item] + " 추이 (" + PaintSpec.Units[item] + ")";
            DateTime now = _source.Now;
            chart.XLabels = new[] { now.AddHours(-8).ToString("HH:mm"), now.AddHours(-6).ToString("HH:mm"), now.AddHours(-4).ToString("HH:mm"), now.AddHours(-2).ToString("HH:mm"), now.ToString("HH:mm") };
            chart.Reference = r == null ? (double?)null : (r.Lo + r.Hi) / 2;
            chart.LowerLimit = r == null ? (double?)null : r.Lo;
            chart.UpperLimit = r == null ? (double?)null : r.Hi;
            chart.SetValues(_source.GetTrend(_selected, item));
            titled.Text = r == null ? title + " · 관리 안 함" : title;
        }

        /// <summary>판정판 = 라인 전체의 가장 나쁜 상태(선택 부스와 무관).</summary>
        private void ShowPanel()
        {
            var alarms = new List<string>();
            var warns = new List<string>();
            Deviation firstAlarmDev = null;
            bool advice = false;
            for (int b = 0; b < _booths.Count; b++)
            {
                for (int item = 0; item < _booths[b].Values.Length; item++)
                {
                    StatusKind k = ItemStatus(_booths[b], item);
                    string text = _booths[b].Name + " " + PaintSpec.ItemNames[item] + " " + PaintSpec.Format(item, _booths[b].Values[item].GetValueOrDefault()) + " " + PaintSpec.Units[item];
                    if (k == StatusKind.Warn) warns.Add(text);
                    if (k != StatusKind.Alarm) continue;
                    alarms.Add(text);
                    Deviation dev = OngoingDeviation(b, item);
                    if (dev != null && _source.Now - dev.Start >= PaintSpec.StopAdviceAfter) advice = true;
                    if (firstAlarmDev == null) firstAlarmDev = dev;
                }
            }

            if (alarms.Count > 0)
            {
                _panel.Status = StatusKind.Alarm;
                _panel.Text = advice ? "투입 정지 권고" : "환경 이탈";
                string second = alarms.Count > 1 ? "외 " + (alarms.Count - 1) + "건"
                    : (firstAlarmDev == null ? "" : (_source.Now - firstAlarmDev.Start).ToString(@"hh\:mm\:ss") + " 지속");
                _panel.SubText = alarms[0] + (second.Length > 0 ? " · " + second : "");
            }
            else if (warns.Count > 0)
            {
                _panel.Status = StatusKind.Warn;
                _panel.Text = "주의";
                _panel.SubText = warns[0] + (warns.Count > 1 ? " · 외 " + (warns.Count - 1) + "건" : "");
            }
            else
            {
                _panel.Status = StatusKind.Run;
                _panel.Text = "정상";
                _panel.SubText = "전 부스 관리 범위 안";
            }
        }

        private Deviation OngoingDeviation(int booth, int item)
        {
            foreach (Deviation d in _deviations) if (d.Ongoing && d.Booth == booth && d.Item == item) return d;
            return null;
        }
    }
}
