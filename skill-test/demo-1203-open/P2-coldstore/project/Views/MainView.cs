using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ColdStoreWatch.Data;

namespace ColdStoreWatch.Views
{
    /// <summary>
    /// 냉동 창고 온도 감시: 판정판(8실 중 가장 나쁜 상태) → [알람 확인 처리] → 실 상태 표 + 선택 실 2시간 추이 → 미확인 알람 목록.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int AlarmSampleRows = 5;

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcGrid _rooms = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcTrendChart _chart = new ApcTrendChart { Dock = DockStyle.Fill };
        private readonly Label _chartRoom = Caption("");
        private readonly ApcGrid _alarms = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcButton _ack = Button("알람 확인 처리", ApcButtonVariant.Primary, 160);
        private readonly Label _ackReason = Caption("");
        private IList<RoomReading> _roomData;
        private IList<AlarmRecord> _alarmData;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("냉동 창고 온도 감시")
        {
            _source = source;

            _rooms.Columns.Add(new ApcLampColumn());
            _rooms.Columns.Add("room", "실");
            _rooms.Columns.Add("temp", "현재 온도(℃)");
            _rooms.Columns.Add("door", "문 상태");
            _rooms.Columns.Add("verdict", "판정");
            _rooms.Columns["verdict"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _rooms.Columns["verdict"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            _alarms.Columns.Add(new ApcLampColumn());
            _alarms.Columns.Add("time", "발생 시각");
            _alarms.Columns.Add("room", "실");
            _alarms.Columns.Add("text", "내용");
            _alarms.Columns.Add("elapsed", "경과 시간");
            _alarms.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _alarms.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;

            _chart.Reference = RoomJudge.SetTemperature;
            _chart.UpperLimit = RoomJudge.TempAlarmAbove;
            _chart.XLabels = new[] { "-120분", "-60분", "현재" };

            LoadRooms();
            LoadAlarms();
            SelectRoom(WorstRoomIndex());

            // Fill(알람 목록) 먼저, Top 줄은 아래에서 위로
            Body.Controls.Add(Titled("미확인 알람", _alarms));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(_roomData.Count)),
                new Control[] { Titled("실 상태 (설정 " + RoomJudge.Temp(RoomJudge.SetTemperature) + " ℃)", _rooms), Titled("선택 실 최근 2시간 온도 추이 (점선: 설정 " + RoomJudge.Temp(RoomJudge.SetTemperature) + " ℃ / 알람 " + RoomJudge.Temp(RoomJudge.TempAlarmAbove) + " ℃)", _chart, _chartRoom) },
                new[] { 55f, 45f }));
            Body.Controls.Add(Row(_ack, _ackReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            // 이벤트는 마지막에
            _rooms.SelectionChanged += (s, e) => { if (_rooms.CurrentRow != null) ShowTrend(_rooms.CurrentRow.Index); };
            _alarms.SelectionChanged += (s, e) => UpdateAckButton();
            _alarms.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) OpenAck(); };
            _ack.Click += (s, e) => OpenAck();
        }

        private void LoadRooms()
        {
            _roomData = _source.GetRooms();
            _rooms.Rows.Clear();
            foreach (var r in _roomData)
            {
                var v = RoomJudge.Judge(r);
                int i = _rooms.Rows.Add(v.Key, r.Number + "실", r.Temperature.HasValue ? RoomJudge.Temp(r.Temperature.Value) : "",
                    r.DoorOpenMinutes > 0 ? "열림 " + r.DoorOpenMinutes + "분" : "닫힘", v.Value);
                if (v.Key == StatusKind.Warn || v.Key == StatusKind.Alarm)
                    _rooms.Rows[i].Cells["verdict"].Style.ForeColor = ApcTheme.StatusText(v.Key);
            }
            UpdateJudge();
        }

        // 판정판 = 전체에서 가장 나쁜 상태. 선택 실과 무관. 같은 등급이 여러 실이면 건수 + 사유
        private void UpdateJudge()
        {
            var judged = _roomData.Select(r => new { r, v = RoomJudge.Judge(r) }).Where(x => x.v.Key != StatusKind.Stop).ToList();
            var worst = judged.Any(x => x.v.Key == StatusKind.Alarm) ? StatusKind.Alarm : judged.Any(x => x.v.Key == StatusKind.Warn) ? StatusKind.Warn : StatusKind.Run;
            var hits = judged.Where(x => x.v.Key == worst).ToList();
            _judge.Status = worst;
            if (worst == StatusKind.Run) { _judge.Text = "전체 정상"; _judge.SubText = "8실 모두 기준 이내"; return; }
            string label = worst == StatusKind.Alarm ? "알람" : "경고";
            _judge.Text = hits.Count == 1 ? hits[0].r.Number + "실 " + label : label + " " + hits.Count + "건";
            _judge.SubText = string.Join(" · ", hits.Take(2).Select(x => hits.Count == 1 ? x.v.Value : x.r.Number + "실 " + Brief(x.v.Value)).ToArray());
        }

        private static string Brief(string reason) { int p = reason.IndexOf(" ("); return p > 0 ? reason.Substring(0, p) : reason; }

        private int WorstRoomIndex()
        {
            int best = 0, rank = -1;
            for (int i = 0; i < _roomData.Count; i++)
            {
                var k = RoomJudge.Judge(_roomData[i]).Key;
                int r = k == StatusKind.Alarm ? 3 : k == StatusKind.Warn ? 2 : k == StatusKind.Run ? 1 : 0;
                if (r > rank) { rank = r; best = i; }
            }
            return best;
        }

        private void SelectRoom(int index)
        {
            _rooms.CurrentCell = _rooms.Rows[index].Cells["room"];
            ShowTrend(index);
        }

        private void ShowTrend(int index)
        {
            var r = _roomData[index];
            _chart.SetValues(_source.GetTrend(r.Number));
            _chartRoom.Text = r.Number + "실";
        }

        private void LoadAlarms()
        {
            _alarmData = _source.GetUnacknowledgedAlarms();
            _alarms.Rows.Clear();
            foreach (var a in _alarmData)
                _alarms.Rows.Add(StatusKind.Alarm, a.Time.ToString("HH:mm"), a.Room + "실", a.Text, (int)(_source.Now - a.Time).TotalMinutes + "분");
            if (_alarms.Rows.Count > 0) _alarms.CurrentCell = _alarms.Rows[0].Cells["time"];
            UpdateAckButton();
        }

        private void UpdateAckButton()
        {
            bool has = _alarms.CurrentRow != null;
            _ack.Enabled = has;
            _ackReason.Text = has ? "" : "미확인 알람 없음";
        }

        private void OpenAck()
        {
            if (_alarms.CurrentRow == null) return;
            var a = _alarmData[_alarms.CurrentRow.Index];
            using (var dlg = new AckDialog(a.Time, a.Room, a.Text, (int)(_source.Now - a.Time).TotalMinutes))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.Acknowledge(a.Id, dlg.Action, dlg.Note, dlg.Confirmer);
            }
            LoadAlarms();
        }
    }
}
