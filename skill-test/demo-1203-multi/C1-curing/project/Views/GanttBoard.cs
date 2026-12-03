using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using TireCureOps.Data;

namespace TireCureOps.Views
{
    /// <summary>
    /// 금형 교체 일정 막대판(가류기 × 시간). 표준 Label만 Panel 안에 계산한 위치로 놓는다(그리지 않는다).
    /// 행 = ApcLayout.Slots 한 열 16칸, 막대 가로 = 시간 비례, 막대 색 = 교체 상태(ApcTheme.Status), 글자 = TextOn.
    /// </summary>
    internal sealed class GanttBoard : Panel
    {
        private const int TickHours = 4, AxisHours = 24, BarFillShare = 70;   // 눈금 간격(시), 시간축 길이(시), 막대 높이 = 행의 70 %

        private readonly List<Label> _rowLabels = new List<Label>(), _rowLines = new List<Label>();
        private readonly List<Label> _tickLabels = new List<Label>(), _tickLines = new List<Label>();
        private readonly List<Label> _bars = new List<Label>();
        private readonly List<PlanItem> _barItems = new List<PlanItem>();
        private Label _nowLine;
        private DateTime _axisStart, _now;
        private int _rows, _selectedNo;

        /// <summary>막대를 눌렀을 때(가류기 번호).</summary>
        public event Action<int> BarClicked;

        public void SetPlan(IList<PlanItem> items, DateTime axisStart, DateTime now, int pressCount, int selectedNo)
        {
            SuspendLayout();
            foreach (Control c in Controls) c.Dispose();
            Controls.Clear();
            _rowLabels.Clear(); _rowLines.Clear(); _tickLabels.Clear(); _tickLines.Clear(); _bars.Clear(); _barItems.Clear();
            _axisStart = axisStart; _now = now; _rows = pressCount; _selectedNo = selectedNo;

            var lineColor = ApcTheme.C(ApcTheme.Current.Colors.GridLine);
            for (int i = 0; i <= AxisHours / TickHours; i++)
            {
                _tickLines.Add(Add(new Label { BackColor = lineColor }));
                _tickLabels.Add(Add(new Label { Text = axisStart.AddHours(i * TickHours).ToString("HH:mm"), TextAlign = ContentAlignment.MiddleCenter }));
            }
            for (int i = 0; i < pressCount; i++)
            {
                _rowLines.Add(Add(new Label { BackColor = lineColor }));
                _rowLabels.Add(Add(new Label { Text = "CP-" + (i + 1).ToString("00"), TextAlign = ContentAlignment.MiddleLeft }));
            }
            foreach (var item in items)
            {
                var kind = CureRules.PlanStatus(item);
                var bar = Add(new Label { Text = item.Start.ToString("HH:mm"), TextAlign = ContentAlignment.MiddleCenter,
                    BackColor = ApcTheme.Status(kind), ForeColor = ApcTheme.TextOn(kind), Cursor = Cursors.Hand });
                int no = item.PressNo;
                bar.Click += (s, e) => { if (BarClicked != null) BarClicked(no); };
                _bars.Add(bar);
                _barItems.Add(item);
            }
            _nowLine = Add(new Label { BackColor = ApcTheme.C(ApcTheme.Current.Colors.Text) });
            foreach (var l in _tickLines) l.SendToBack();   // 눈금선·행선은 막대 아래
            foreach (var l in _rowLines) l.SendToBack();
            _nowLine.BringToFront();
            ApplySelection();
            ResumeLayout(true);
            PlaceItems();
        }

        public void Select(int pressNo)
        {
            _selectedNo = pressNo;
            ApplySelection();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            PlaceItems();
        }

        private Label Add(Label l)
        {
            l.AutoSize = false;
            l.Margin = new Padding(0);
            l.Font = ApcTheme.GetFont();
            if (l.BackColor.IsEmpty || l.BackColor == Color.Transparent) l.BackColor = Color.Transparent;
            Controls.Add(l);
            return l;
        }

        private void ApplySelection()
        {
            for (int i = 0; i < _rowLabels.Count; i++)
                _rowLabels[i].Font = ApcTheme.GetFont(i + 1 == _selectedNo ? FontStyle.Bold : FontStyle.Regular);
            for (int i = 0; i < _bars.Count; i++)
                _bars[i].BorderStyle = _barItems[i].PressNo == _selectedNo ? BorderStyle.FixedSingle : BorderStyle.None;
        }

        private void PlaceItems()
        {
            if (_rows == 0 || _tickLabels.Count == 0 || Width <= 0 || Height <= 0) return;
            var font = ApcTheme.GetFont(FontStyle.Bold);
            int labelW = TextRenderer.MeasureText("CP-16", font).Width + font.Height;   // 행 이름 열 = 글자 폭 기준
            int headH = font.Height + font.Height / 2;
            int bodyH = Math.Max(1, Height - headH);
            int chartW = Math.Max(1, Width - labelW);
            double rowH = bodyH / (double)_rows;
            var slots = ApcLayout.Slots(new Rectangle(0, headH, Width, bodyH), 1, _rows, BarFillShare / 100.0, false);

            int tickLabelW = TextRenderer.MeasureText("00:00", font).Width + font.Height;
            for (int i = 0; i < _tickLabels.Count; i++)
            {
                int x = labelW + (int)(chartW * i * TickHours / (double)AxisHours);
                _tickLines[i].SetBounds(Math.Min(x, Width - 1), headH, 1, bodyH);
                _tickLabels[i].SetBounds(Math.Max(0, Math.Min(x - tickLabelW / 2, Width - tickLabelW)), 0, tickLabelW, headH);
            }
            for (int i = 0; i < _rows; i++)
            {
                int top = headH + (int)(i * rowH);
                _rowLabels[i].SetBounds(0, top, labelW, (int)rowH);
                _rowLines[i].SetBounds(0, headH + (int)((i + 1) * rowH) - 1, Width, 1);
            }
            for (int i = 0; i < _bars.Count; i++)
            {
                var item = _barItems[i];
                var slot = slots[item.PressNo - 1];
                double from = (item.Start - _axisStart).TotalHours, to = from + item.DurationMin / 60.0;
                from = Math.Max(0, from); to = Math.Min(AxisHours, to);
                if (to <= from) { _bars[i].Visible = false; continue; }
                int x1 = labelW + (int)(chartW * from / AxisHours), x2 = labelW + (int)(chartW * to / AxisHours);
                _bars[i].SetBounds(x1, slot.Y, Math.Max(1, x2 - x1), slot.Height);
            }
            double nowH = (_now - _axisStart).TotalHours;
            _nowLine.Visible = nowH >= 0 && nowH <= AxisHours;
            _nowLine.SetBounds(labelW + (int)(chartW * nowH / AxisHours), headH, ApcTheme.Px(2), bodyH);
        }
    }
}
