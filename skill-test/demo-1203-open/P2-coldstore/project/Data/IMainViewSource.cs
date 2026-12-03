using System;
using System.Collections.Generic;
using APC.UI.Theming;

namespace ColdStoreWatch.Data
{
    /// <summary>냉동 창고 한 실의 현재 값. Temperature가 null이면 값 없음(통신 전).</summary>
    internal sealed class RoomReading
    {
        public RoomReading(int number, double? temperature, int doorOpenMinutes, bool defrosting)
        {
            Number = number; Temperature = temperature; DoorOpenMinutes = doorOpenMinutes; Defrosting = defrosting;
        }
        public int Number { get; private set; }
        public double? Temperature { get; private set; }
        /// <summary>문이 열려 있는 시간(분). 0 = 닫힘.</summary>
        public int DoorOpenMinutes { get; private set; }
        /// <summary>정지(제상 운전) 중이면 판정하지 않는다.</summary>
        public bool Defrosting { get; private set; }
    }

    /// <summary>미확인 알람 한 건.</summary>
    internal sealed class AlarmRecord
    {
        public AlarmRecord(int id, DateTime time, int room, string text)
        {
            Id = id; Time = time; Room = room; Text = text;
        }
        public int Id { get; private set; }
        public DateTime Time { get; private set; }
        public int Room { get; private set; }
        public string Text { get; private set; }
    }

    /// <summary>메인 화면 데이터 자리. 실제 연결(센서, DB)은 이 인터페이스를 구현해 넣는다.</summary>
    internal interface IMainViewSource
    {
        DateTime Now { get; }
        IList<RoomReading> GetRooms();
        /// <summary>그 실의 최근 2시간 온도(과거 → 현재). 마지막 값 = 현재 온도.</summary>
        double[] GetTrend(int room);
        IList<AlarmRecord> GetUnacknowledgedAlarms();
        /// <summary>알람 확인 처리를 기록한다. note는 조치가 "기타"일 때만 값이 있다.</summary>
        void Acknowledge(int alarmId, string action, string note, string confirmer);
    }

    /// <summary>실 판정. 한계값은 모두 이 클래스의 상수 — 상태 글자·램프·판정판·알람 목록이 같은 함수를 쓴다.</summary>
    internal static class RoomJudge
    {
        public const double SetTemperature = -20.0;
        public const double TempWarnAbove = -18.0;    // 초과면 경고
        public const double TempAlarmAbove = -15.0;   // 초과면 알람
        public const int DoorWarnMinutes = 3;         // 이상이면 경고
        public const int DoorAlarmMinutes = 10;       // 이상이면 알람

        public static readonly string[] Confirmers = { "김현수", "이지은", "박정호" };
        public static readonly string[] Actions = { "문 닫음", "설비 점검 요청", "재고 이동", "기타" };
        public const string OtherAction = "기타";

        /// <summary>(상태, 사유). 정상이면 사유는 "정상", 정지 중이면 "제상 운전". 가장 나쁜 것 하나만(동률이면 온도 먼저).</summary>
        public static KeyValuePair<StatusKind, string> Judge(RoomReading r)
        {
            if (r.Defrosting) return Pair(StatusKind.Stop, "제상 운전");
            var temp = r.Temperature;
            bool tempAlarm = temp.HasValue && temp.Value > TempAlarmAbove;
            bool doorAlarm = r.DoorOpenMinutes >= DoorAlarmMinutes;
            if (tempAlarm) return Pair(StatusKind.Alarm, "온도 상한 초과 " + Temp(temp.Value) + " ℃ (상한 " + Temp(TempAlarmAbove) + ")");
            if (doorAlarm) return Pair(StatusKind.Alarm, "문 열림 " + r.DoorOpenMinutes + "분 (알람 " + DoorAlarmMinutes + "분 이상)");
            if (temp.HasValue && temp.Value > TempWarnAbove) return Pair(StatusKind.Warn, "온도 경고 " + Temp(temp.Value) + " ℃ (경고 " + Temp(TempWarnAbove) + " 초과)");
            if (r.DoorOpenMinutes >= DoorWarnMinutes) return Pair(StatusKind.Warn, "문 열림 " + r.DoorOpenMinutes + "분 (경고 " + DoorWarnMinutes + "분 이상)");
            return Pair(StatusKind.Run, "정상");
        }

        public static string Temp(double value) { return value.ToString("0.0"); }

        private static KeyValuePair<StatusKind, string> Pair(StatusKind k, string s) { return new KeyValuePair<StatusKind, string>(k, s); }
    }
}
