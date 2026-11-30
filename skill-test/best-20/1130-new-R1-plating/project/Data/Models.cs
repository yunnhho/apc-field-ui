using System;

namespace PlatingLotTracker.Data
{
    /// <summary>SAP ZPCB_LOT_INFO_R 출력 한 건(Lot 정보).</summary>
    internal sealed class LotInfo
    {
        public readonly string LotNo, Matnr, Maktx, CuSpec;
        public readonly int PanelQty, PanelW, PanelL, Sides;
        public readonly bool RouteOk;   // ROUTE_OK = "X"

        public LotInfo(string lotNo, string matnr, string maktx, int panelQty, int panelW, int panelL, string cuSpec, int sides, bool routeOk)
        {
            LotNo = lotNo; Matnr = matnr; Maktx = maktx; PanelQty = panelQty; PanelW = panelW; PanelL = panelL;
            CuSpec = cuSpec; Sides = sides; RouteOk = routeOk;
        }
    }

    /// <summary>도금 조건 마스터 한 줄(동두께 사양별, 품질팀 관리).</summary>
    internal sealed class PlatingSpec
    {
        public readonly string CuSpec;
        public readonly int TargetUm, Minutes, FirstTank;   // FirstTank: 이 조 번호부터 가능(C35 = 7)
        public readonly double Asd;

        public PlatingSpec(string cuSpec, int targetUm, double asd, int minutes, int firstTank)
        {
            CuSpec = cuSpec; TargetUm = targetUm; Asd = asd; Minutes = minutes; FirstTank = firstTank;
        }
    }

    /// <summary>도금조 한 개의 현재 값(컨트롤러 PV + 작업 정보). 값이 없으면 double.NaN.</summary>
    internal sealed class TankInfo
    {
        public readonly int TankNo;
        public readonly string Rack;            // "" = 작업 없음(대기)
        public readonly LotInfo[] Lots;
        public readonly double CurrentSv, CurrentPv, VoltagePv, TempPv;   // A, A, V, ℃
        public readonly int TimerSec, ElapsedSec;                          // 타이머 SV / PV(경과)
        public readonly bool TimerDone;                                    // 타이머 완료 비트
        public readonly int MinutesSinceDone;                              // 완료 후 경과(분)
        public readonly int DeviationSeconds;                              // 전류가 SV ±5 %를 벗어난 채 이어진 시간

        public TankInfo(int tankNo, string rack, LotInfo[] lots, double currentSv, double currentPv, double voltagePv, double tempPv,
            int timerSec, int elapsedSec, bool timerDone, int minutesSinceDone, int deviationSeconds)
        {
            TankNo = tankNo; Rack = rack ?? ""; Lots = lots ?? new LotInfo[0];
            CurrentSv = currentSv; CurrentPv = currentPv; VoltagePv = voltagePv; TempPv = tempPv;
            TimerSec = timerSec; ElapsedSec = elapsedSec; TimerDone = timerDone;
            MinutesSinceDone = minutesSinceDone; DeviationSeconds = deviationSeconds;
        }

        public bool Idle { get { return Rack.Length == 0; } }
    }

    /// <summary>도금 실적 한 건(ZPCB_PLATING_RESULT_S 필드와 같은 모양).</summary>
    internal sealed class PlatingRecord
    {
        public readonly int TankNo, PanelQty, CurrentSv, Minutes;
        public readonly string Rack, LotNo, Matnr, CuSpec, EmpNo;
        public readonly double AreaDm2, CurrentPvAvg;
        public readonly DateTime Start, End;
        public readonly bool HadAlarm;

        public PlatingRecord(int tankNo, string rack, string lotNo, string matnr, int panelQty, string cuSpec, double areaDm2,
            int currentSv, double currentPvAvg, DateTime start, DateTime end, int minutes, bool hadAlarm, string empNo)
        {
            TankNo = tankNo; Rack = rack; LotNo = lotNo; Matnr = matnr; PanelQty = panelQty; CuSpec = cuSpec; AreaDm2 = areaDm2;
            CurrentSv = currentSv; CurrentPvAvg = currentPvAvg; Start = start; End = end; Minutes = minutes; HadAlarm = hadAlarm; EmpNo = empNo;
        }
    }

    /// <summary>알람 이력 한 건(발생·해제 시각, 조, 항목, 최대 편차). End == null이면 아직 진행 중.</summary>
    internal sealed class AlarmRecord
    {
        public readonly DateTime Start;
        public readonly DateTime? End;
        public readonly int TankNo;
        public readonly string Item, MaxDeviation;
        public readonly bool IsAlarm;   // true = 알람(전류 이탈), false = 경고(온도·과도금)

        public AlarmRecord(DateTime start, DateTime? end, int tankNo, string item, string maxDeviation, bool isAlarm)
        {
            Start = start; End = end; TankNo = tankNo; Item = item; MaxDeviation = maxDeviation; IsAlarm = isAlarm;
        }
    }
}
