using System;

namespace TireCureOps.Data
{
    /// <summary>가류기가 실제로 가진 상태. 이상은 값에서 CureRules.Effective가 가린다.</summary>
    internal enum PressState { Running, Idle, MoldChange, Fault }

    /// <summary>가류기 한 대의 현재 값(읽기 전용). 값이 없으면 NaN(압력)·빈 문자열(타이어).</summary>
    internal sealed class PressInfo
    {
        public readonly int No;
        public readonly PressState State;
        public readonly int ElapsedSec;
        public readonly double TempC;
        public readonly double PressBar;
        public readonly string MoldLSpec;
        public readonly string MoldRSpec;
        public readonly string TireL;
        public readonly string TireR;

        public PressInfo(int no, PressState state, int elapsedSec, double tempC, double pressBar,
            string moldLSpec, string moldRSpec, string tireL, string tireR)
        {
            No = no; State = state; ElapsedSec = elapsedSec; TempC = tempC; PressBar = pressBar;
            MoldLSpec = moldLSpec; MoldRSpec = moldRSpec; TireL = tireL; TireR = tireR;
        }

        public string Name { get { return "CP-" + No.ToString("00"); } }
    }

    /// <summary>금형 교체 계획 한 건(가류기 단위).</summary>
    internal sealed class PlanItem
    {
        public readonly int PressNo;
        public readonly string CurrentSpec;
        public readonly string NextSpec;
        public readonly DateTime Start;
        public readonly int DurationMin;
        public readonly int ShotsLeft;
        public readonly bool InProgress;

        public PlanItem(int pressNo, string currentSpec, string nextSpec, DateTime start, int durationMin, int shotsLeft, bool inProgress)
        {
            PressNo = pressNo; CurrentSpec = currentSpec; NextSpec = nextSpec; Start = start;
            DurationMin = durationMin; ShotsLeft = shotsLeft; InProgress = inProgress;
        }

        public string PressName { get { return "CP-" + PressNo.ToString("00"); } }
    }

    /// <summary>투입 이력 한 줄. Kind = NG 종류(OK이면 빈 문자열).</summary>
    internal sealed class LoadRecord
    {
        public readonly DateTime Time;
        public readonly string PressName;
        public readonly string Side;
        public readonly string Barcode;
        public readonly string Spec;
        public readonly bool Ok;
        public readonly string Kind;

        public LoadRecord(DateTime time, string pressName, string side, string barcode, string spec, bool ok, string kind)
        {
            Time = time; PressName = pressName; Side = side; Barcode = barcode; Spec = spec; Ok = ok; Kind = kind;
        }
    }

    /// <summary>그린타이어 투입 판정 결과.</summary>
    internal sealed class TireVerdict
    {
        public readonly bool Ok;
        public readonly string Kind;
        public readonly string Detail;
        public readonly string TireSpec;
        public readonly TimeSpan? Age;

        public TireVerdict(bool ok, string kind, string detail, string tireSpec, TimeSpan? age)
        {
            Ok = ok; Kind = kind; Detail = detail; TireSpec = tireSpec; Age = age;
        }

        public string Reason { get { return Kind + " · " + Detail; } }
    }
}
