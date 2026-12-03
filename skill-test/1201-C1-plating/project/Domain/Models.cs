using System;
using APC.UI.Theming;

namespace PlatingLotTracker.Domain
{
    internal enum TankPhase { Idle, Plating, Done }

    /// <summary>동두께 사양별 도금 조건(전류 밀도 ASD · 도금 시간 분 · 투입 가능한 첫 도금조 번호).</summary>
    internal sealed class PlatingSpec
    {
        public readonly string Name;
        public readonly decimal DensityAsd;
        public readonly int Minutes;
        public readonly int FirstTank;

        public PlatingSpec(string name, decimal densityAsd, int minutes, int firstTank)
        {
            Name = name; DensityAsd = densityAsd; Minutes = minutes; FirstTank = firstTank;
        }
    }

    /// <summary>SAP에서 받는 Lot 정보.</summary>
    internal sealed class SapLot
    {
        public readonly string LotNo, ProductCode, ProductName, Spec;
        public readonly int Panels, WidthMm, HeightMm, Sides;
        public readonly bool PreviousDone;

        public SapLot(string lotNo, string productCode, string productName, int panels, int widthMm, int heightMm, string spec, int sides, bool previousDone)
        {
            LotNo = lotNo; ProductCode = productCode; ProductName = productName; Panels = panels;
            WidthMm = widthMm; HeightMm = heightMm; Spec = spec; Sides = sides; PreviousDone = previousDone;
        }

        public decimal AreaDm2 { get { return PlatingRules.AreaDm2(WidthMm, HeightMm, Sides, Panels); } }
    }

    /// <summary>도금조 한 곳의 한 시점 값. 상태 판정은 PlatingRules.Judge가 한다.</summary>
    internal sealed class TankSnapshot
    {
        public readonly int Number;
        public readonly TankPhase Phase;
        public readonly string Rack;
        public readonly string[] LotNos;
        public readonly string Spec;
        public readonly int Sv;                  // 전류 설정값 A (대기 = 0)
        public readonly int? Pv;                 // 전류 현재값 A
        public readonly double? Voltage;         // V
        public readonly double? Temp;            // 도금액 온도 ℃ (대기 중에도 측정)
        public readonly DateTime? StartedAt;
        public readonly int DurationMin;
        public readonly DateTime? CompletedAt;
        public readonly DateTime? OutOfBandSince;   // 전류 PV가 ±5 % 밖으로 나간 시각(밖이 아니면 null)
        public readonly double[] CurrentTrend;      // 전류 PV 추이, 마지막 점 = Pv
        public readonly string[] TrendLabels;

        public TankSnapshot(int number, TankPhase phase, string rack, string[] lotNos, string spec, int sv, int? pv, double? voltage, double? temp,
            DateTime? startedAt, int durationMin, DateTime? completedAt, DateTime? outOfBandSince, double[] currentTrend, string[] trendLabels)
        {
            Number = number; Phase = phase; Rack = rack ?? ""; LotNos = lotNos ?? new string[0]; Spec = spec ?? ""; Sv = sv; Pv = pv; Voltage = voltage; Temp = temp;
            StartedAt = startedAt; DurationMin = durationMin; CompletedAt = completedAt; OutOfBandSince = outOfBandSince;
            CurrentTrend = currentTrend ?? new double[0]; TrendLabels = trendLabels ?? new string[0];
        }

        public DateTime? ScheduledEnd { get { return StartedAt.HasValue ? StartedAt.Value.AddMinutes(DurationMin) : (DateTime?)null; } }
    }

    internal sealed class TankVerdict
    {
        public readonly StatusKind Status;
        public readonly string Word;            // 표 한 칸: "도금중 · 전류 이탈"
        public readonly string Reason;          // 판정판 한 줄(경고·알람일 때만)
        public readonly StatusKind CurrentStatus, TempStatus, TimeStatus;

        public TankVerdict(StatusKind status, string word, string reason, StatusKind currentStatus, StatusKind tempStatus, StatusKind timeStatus)
        {
            Status = status; Word = word; Reason = reason; CurrentStatus = currentStatus; TempStatus = tempStatus; TimeStatus = timeStatus;
        }
    }

    /// <summary>투입 가능 여부와 자동 계산값.</summary>
    internal sealed class ChargeCheck
    {
        public readonly string[] LotWords;        // Lot별 막힘 단어("" = 가능), 스캔한 Lot 순서
        public readonly string BlockReason;       // "" = 투입 가능
        public readonly int Panels;
        public readonly decimal AreaDm2;
        public readonly int Sv;
        public readonly int Minutes;
        public readonly string Spec;
        public readonly decimal DensityAsd;

        public ChargeCheck(string[] lotWords, string blockReason, int panels, decimal areaDm2, int sv, int minutes, string spec, decimal densityAsd)
        {
            LotWords = lotWords; BlockReason = blockReason; Panels = panels; AreaDm2 = areaDm2; Sv = sv; Minutes = minutes; Spec = spec; DensityAsd = densityAsd;
        }

        public bool CanCharge { get { return BlockReason.Length == 0; } }
    }

    internal sealed class AlarmRecord
    {
        public readonly DateTime At;
        public readonly int Tank;
        public readonly StatusKind Kind;
        public readonly string Text;

        public AlarmRecord(DateTime at, int tank, StatusKind kind, string text)
        {
            At = at; Tank = tank; Kind = kind; Text = text;
        }
    }

    /// <summary>SAP로 보내지 못한 완료 실적.</summary>
    internal sealed class UnsentRecord
    {
        public readonly string LotNo;
        public readonly DateTime FailedAt;

        public UnsentRecord(string lotNo, DateTime failedAt) { LotNo = lotNo; FailedAt = failedAt; }
    }

    internal sealed class ResultQuery
    {
        public readonly DateTime From, To;
        public readonly int Tank;               // 0 = 전체
        public readonly string LotNo, ProductCode;   // 부분 일치, 빈 값 = 조건 없음

        public ResultQuery(DateTime from, DateTime to, int tank, string lotNo, string productCode)
        {
            From = from; To = to; Tank = tank; LotNo = lotNo ?? ""; ProductCode = productCode ?? "";
        }
    }

    internal sealed class ResultRecord
    {
        public readonly int Tank;
        public readonly string Rack, LotNo, ProductCode, Spec, Operator;
        public readonly int Panels, Sv, PvAverage;
        public readonly decimal AreaDm2;
        public readonly DateTime StartedAt, CompletedAt;
        public readonly bool HadAlarm;

        public ResultRecord(int tank, string rack, string lotNo, string productCode, int panels, string spec, decimal areaDm2, int sv, int pvAverage,
            DateTime startedAt, DateTime completedAt, bool hadAlarm, string @operator)
        {
            Tank = tank; Rack = rack; LotNo = lotNo; ProductCode = productCode; Panels = panels; Spec = spec; AreaDm2 = areaDm2; Sv = sv;
            PvAverage = pvAverage; StartedAt = startedAt; CompletedAt = completedAt; HadAlarm = hadAlarm; Operator = @operator;
        }

        public int Minutes { get { return (int)Math.Round((CompletedAt - StartedAt).TotalMinutes, MidpointRounding.AwayFromZero); } }
    }
}
