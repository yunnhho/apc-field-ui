using System;
using System.Collections.Generic;

namespace GrindingBarcode.Data
{
    /// <summary>설비 행 상태(구현계획 RowState). 화면이 색·글자로 바꾼다.</summary>
    internal enum EquipState { Idle, Sent, Run, Stopped, Done, Offline }

    /// <summary>블럭 1개(탭 1개). 저속 2칸 / 고속 4칸.</summary>
    internal sealed class BlockInfo
    {
        public readonly string Name;
        public readonly int SlotCount;
        public BlockInfo(string name, int slotCount) { Name = name; SlotCount = slotCount; }
    }

    /// <summary>바렐 칸 1개. 빈 칸은 모두 "".</summary>
    internal sealed class SlotValue
    {
        public readonly string Spec, Lot, Barrel;
        public SlotValue(string spec, string lot, string barrel) { Spec = spec; Lot = lot; Barrel = barrel; }
        public static readonly SlotValue Empty = new SlotValue("", "", "");
    }

    /// <summary>설비 1대(리스트 1행).</summary>
    internal sealed class EquipmentRow
    {
        public readonly string Name;
        public readonly IList<SlotValue> Slots;
        public readonly string Rpm;              // LP PV. 값 없음 = ""
        public readonly int TargetMinutes;       // 운전목표시간(분). 0 = 없음
        public readonly int DeviceTargetMinutes; // CT PRESET(분). 0 = 읽기 전
        public readonly int ElapsedMinutes;      // CT 현재값(분)
        public readonly EquipState State;

        public const int PrepareMinutes = 60;   // 다음 LOT 준비 기준: 잔여 1:00 이하

        public EquipmentRow(string name, IList<SlotValue> slots, string rpm, int targetMinutes, int deviceTargetMinutes, int elapsedMinutes, EquipState state)
        {
            Name = name; Slots = slots; Rpm = rpm; TargetMinutes = targetMinutes;
            DeviceTargetMinutes = deviceTargetMinutes; ElapsedMinutes = elapsedMinutes; State = state;
        }

        /// <summary>잔여(운전목표 − 현재운전)를 보이는 행: 운전·정지 상태이고 목표가 있을 때만.</summary>
        public bool ShowsRemaining
        {
            get { return (State == EquipState.Run || State == EquipState.Stopped) && TargetMinutes > 0; }
        }

        /// <summary>잔여 분. 0 이하는 0. ShowsRemaining일 때만 의미.</summary>
        public int RemainingMinutes { get { return Math.Max(0, TargetMinutes - ElapsedMinutes); } }

        /// <summary>잔여 1:00 이하(포함) = 다음 LOT 준비. 원값으로 비교한다.</summary>
        public bool PrepareNextLot
        {
            get { return ShowsRemaining && TargetMinutes - ElapsedMinutes <= PrepareMinutes; }
        }

        /// <summary>CT에 올라간 값이 운전목표시간과 다름(전송 뒤에만 의미).</summary>
        public bool TargetMismatch
        {
            get { return State != EquipState.Idle && State != EquipState.Offline && DeviceTargetMinutes != 0 && DeviceTargetMinutes != TargetMinutes; }
        }
    }

    /// <summary>LOT 1건 조회 결과(RFC ZAPC_YEONMA_MASTER 한 행). NotFound = SAP에 없는 LOT.</summary>
    internal sealed class LotInfo
    {
        public readonly bool Found;
        public readonly string Spec;          // MATNR 자재코드
        public readonly string ChipKind;      // ZCHIP 그린칩/소성칩
        public readonly int TargetMinutes;    // ZTIME. 0 = 레시피 없음
        public LotInfo(bool found, string spec, string chipKind, int targetMinutes)
        { Found = found; Spec = spec; ChipKind = chipKind; TargetMinutes = targetMinutes; }
        public static readonly LotInfo NotFound = new LotInfo(false, "", "", 0);
    }

    /// <summary>입력 창 [확인] 결과, 칸 1개. Info == null = 빈 칸.</summary>
    internal sealed class SlotInput
    {
        public readonly string Lot, Barrel;
        public readonly LotInfo Info;
        public SlotInput(string lot, string barrel, LotInfo info) { Lot = lot; Barrel = barrel; Info = info; }
    }

    /// <summary>운전·정지 중 초기화 기록 1건(설비·시각·사유).</summary>
    internal sealed class ResetRecord
    {
        public readonly string Equipment, Reason;
        public readonly DateTime Time;
        public ResetRecord(string equipment, DateTime time, string reason) { Equipment = equipment; Time = time; Reason = reason; }
        /// <summary>화면·로그에 보일 시각(HH:mm:ss).</summary>
        public string TimeText { get { return Time.ToString("HH:mm:ss", System.Globalization.CultureInfo.InvariantCulture); } }
    }

    /// <summary>블럭별 통신 설정 1행(시스템 설정 창).</summary>
    internal sealed class BlockComm
    {
        public string Name, Com, Signal, Logic, LpIp;
        public int LpPort;
    }

    /// <summary>시스템 설정 전체. 저장은 FA.exe.config의 값만 바꾼다(재시작 때 적용).</summary>
    internal sealed class SystemSettings
    {
        public BlockComm[] Blocks;
        public int ResponseTimeoutMs, PollIntervalMs, Baud;
    }
}
