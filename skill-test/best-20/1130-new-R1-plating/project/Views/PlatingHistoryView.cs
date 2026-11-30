using System;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;

namespace PlatingLotTracker.Views
{
    /// <summary>도금 실적 조회: 조건(기간·도금조·Lot·제품 코드) + 실적 표. 알람이 있었던 행은 "알람" 열이 빨간 램프 + 굵은 글자.</summary>
    internal sealed class PlatingHistoryView : ApcTemplateView
    {
        private const string TimeFormat = "HH:mm", RowTime = "yyyy-MM-dd HH:mm:ss";

        private readonly IMainViewSource _source;
        private readonly ApcDateBox _fromDate = new ApcDateBox(), _toDate = new ApcDateBox();
        private readonly ApcTextBox _fromTime = new ApcTextBox { Text = "00:00" }, _toTime = new ApcTextBox { Text = "23:59" };
        private readonly ApcComboBox _tank = new ApcComboBox();
        private readonly ApcTextBox _lot = new ApcTextBox(), _matnr = new ApcTextBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public PlatingHistoryView() : this(new SampleMainViewSource()) { }

        public PlatingHistoryView(IMainViewSource source) : base("도금 실적 조회")
        {
            _source = source;
            _fromDate.Value = new DateTime(2026, 11, 29);
            _toDate.Value = new DateTime(2026, 11, 30);
            _fromDate.Width = _toDate.Width = S(160);
            _fromTime.Width = _toTime.Width = S(80);
            _tank.Width = S(120);
            _tank.Items.Add("전체");
            for (int i = 1; i <= 8; i++) _tank.Items.Add(i + "조");
            _tank.SelectedIndex = 0;
            _lot.Width = S(170);
            _matnr.Width = S(170);

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            _grid.Columns.Add("tank", "도금조");
            _grid.Columns.Add("rack", "랙");
            _grid.Columns.Add("lot", "Lot No.");
            _grid.Columns.Add("matnr", "제품 코드");
            _grid.Columns.Add("qty", "판넬 수");
            _grid.Columns.Add("cu", "동두께 사양");
            _grid.Columns.Add("area", "면적(dm²)");
            _grid.Columns.Add("sv", "전류 SV(A)");
            _grid.Columns.Add("pv", "전류 PV 평균(A)");
            _grid.Columns.Add("start", "시작");
            _grid.Columns.Add("end", "완료");
            _grid.Columns.Add("min", "도금 시간(분)");
            _grid.Columns.Add(new ApcLampColumn { Name = "alarm", HeaderText = "알람" });
            _grid.Columns.Add("emp", "작업자");
            foreach (DataGridViewColumn c in _grid.Columns)
            {
                if (c is ApcLampColumn) continue;
                c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                c.MinimumWidth = S(70);
            }
            // 일시 열은 날짜까지 한 줄에 보이는 고정 폭
            _grid.Columns["start"].AutoSizeMode = _grid.Columns["end"].AutoSizeMode = DataGridViewAutoSizeColumnMode.None;
            _grid.Columns["start"].Width = _grid.Columns["end"].Width = S(190);

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _fromDate, _fromTime, Caption("~"), _toDate, _toTime,
                Caption("도금조"), _tank, Caption("Lot No."), _lot, Caption("제품 코드"), _matnr, search));
            Body.Controls.SetChildIndex(_grid, 0);
            Search();
        }

        private static bool TryTime(string text, out TimeSpan t)
        {
            DateTime d;
            bool ok = DateTime.TryParseExact((text ?? "").Trim(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out d);
            t = ok ? d.TimeOfDay : TimeSpan.Zero;
            return ok;
        }

        private void Search()
        {
            TimeSpan from, to;
            if (!TryTime(_fromTime.Text, out from) || !TryTime(_toTime.Text, out to))
            {
                ApcDialog.Warn(FindForm(), "시각은 HH:mm 형식으로 입력하세요. 예: 08:30");
                return;
            }
            DateTime start = _fromDate.Value.Date + from, end = _toDate.Value.Date + to + TimeSpan.FromSeconds(59);
            if (start > end)
            {
                ApcDialog.Warn(FindForm(), "시작 일시가 종료 일시보다 늦습니다.");
                return;
            }
            var rows = _source.QueryRecords(start, end, _tank.SelectedIndex, _lot.Text.Trim(), _matnr.Text.Trim());
            _grid.Rows.Clear();
            foreach (var r in rows)
            {
                int i = _grid.Rows.Add(r.TankNo + "조", r.Rack, r.LotNo, r.Matnr, r.PanelQty, r.CuSpec, r.AreaDm2.ToString("0.00", CultureInfo.InvariantCulture),
                    r.CurrentSv.ToString("#,0"), Math.Round(r.CurrentPvAvg).ToString("#,0"), r.Start.ToString(RowTime), r.End.ToString(RowTime), r.Minutes,
                    r.HadAlarm ? new ApcLampValue(StatusKind.Alarm, "있음") : new ApcLampValue(StatusKind.Run, "없음"), r.EmpNo);
                if (r.HadAlarm) _grid.Rows[i].Cells["pv"].Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
            }
        }
    }
}
