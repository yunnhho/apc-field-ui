using System;
using System.Collections.Generic;
using System.Linq;

namespace ColdStoreWatch.Data
{
    /// <summary>화면 확인·render용 샘플 데이터. 실 값·추이 마지막 점·알람 목록이 서로 맞는다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private const int TrendPoints = 25;   // 2시간, 5분 간격
        private readonly List<RoomReading> _rooms = new List<RoomReading>
        {
            new RoomReading(1, -20.1, 0, false),
            new RoomReading(2, -18.0, 0, false),    // 경고 시작값(초과 아님) = 정상
            new RoomReading(3, -17.5, 12, false),   // 문 열림 알람
            new RoomReading(4, -20.3, 3, false),    // 문 열림 경고 시작값
            new RoomReading(5, -15.0, 0, false),    // 알람 한계값(초과 아님) = 경고
            new RoomReading(6, -19.4, 0, false),
            new RoomReading(7, -9.6, 0, true),      // 제상 운전 — 판정 안 함
            new RoomReading(8, -14.2, 0, false),    // 온도 알람
        };
        private readonly DateTime _now = new DateTime(2026, 12, 3, 14, 52, 0);
        private readonly List<AlarmRecord> _alarms;

        public SampleMainViewSource()
        {
            _alarms = new List<AlarmRecord>
            {
                new AlarmRecord(5, At(14, 50), 3, "문 열림 알람 (10분 이상 열림)"),
                new AlarmRecord(4, At(14, 31), 8, "온도 상한 초과 -14.2 ℃ (상한 -15.0)"),
                new AlarmRecord(3, At(12, 15), 6, "온도 상한 초과 -14.6 ℃ (상한 -15.0)"),
                new AlarmRecord(2, At(11, 20), 2, "문 열림 14분 (알람 10분 이상)"),
                new AlarmRecord(1, At(9, 5), 1, "온도 상한 초과 -13.8 ℃ (상한 -15.0)"),
                new AlarmRecord(6, At(8, 40), 4, "문 열림 11분 (알람 10분 이상)"),
                new AlarmRecord(7, At(7, 55), 7, "온도 상한 초과 -14.9 ℃ (상한 -15.0)"),
                new AlarmRecord(8, At(7, 10), 5, "온도 상한 초과 -13.1 ℃ (상한 -15.0)"),
                new AlarmRecord(9, At(6, 32), 3, "문 열림 25분 (알람 10분 이상)"),
                new AlarmRecord(10, At(5, 48), 8, "온도 상한 초과 -14.4 ℃ (상한 -15.0)"),
                new AlarmRecord(11, At(5, 5), 2, "온도 상한 초과 -12.7 ℃ (상한 -15.0)"),
                new AlarmRecord(12, At(4, 20), 6, "문 열림 10분 (알람 10분 이상)"),
                new AlarmRecord(13, At(3, 41), 1, "온도 상한 초과 -14.0 ℃ (상한 -15.0)"),
                new AlarmRecord(14, At(2, 57), 4, "온도 상한 초과 -13.6 ℃ (상한 -15.0)"),
                new AlarmRecord(15, At(2, 10), 8, "문 열림 17분 (알람 10분 이상)"),
                new AlarmRecord(16, At(1, 26), 5, "온도 상한 초과 -14.7 ℃ (상한 -15.0)"),
                new AlarmRecord(17, At(0, 38), 7, "온도 상한 초과 -14.3 ℃ (상한 -15.0)"),
            };
        }

        public DateTime Now { get { return _now; } }
        public IList<RoomReading> GetRooms() { return _rooms; }

        public double[] GetTrend(int room)
        {
            var current = _rooms.First(r => r.Number == room).Temperature ?? RoomJudge.SetTemperature;
            var v = new double[TrendPoints];
            for (int i = 0; i < TrendPoints; i++)
            {
                double ripple = Math.Sin((i + room) / 2.5) * 0.4;
                double rise = i > TrendPoints - 9 ? (current - RoomJudge.SetTemperature - ripple) * (i - (TrendPoints - 9)) / 8.0 : 0;
                v[i] = RoomJudge.SetTemperature + ripple + rise;
            }
            v[TrendPoints - 1] = current;   // 마지막 점 = 현재 온도
            return v;
        }

        public IList<AlarmRecord> GetUnacknowledgedAlarms() { return _alarms.ToList(); }

        // 샘플: 목록에서만 뺀다. 실제로는 확인 기록을 DB에 저장한다.
        public void Acknowledge(int alarmId, string action, string note, string confirmer)
        {
            _alarms.RemoveAll(a => a.Id == alarmId);
        }

        private DateTime At(int h, int m) { return new DateTime(_now.Year, _now.Month, _now.Day, h, m, 0); }
    }
}
