using System;
using System.Collections.Generic;
using System.Linq;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP 작업 지시 조회 결과 (RFC ZPH_PKG_ORDER_R 출력). 수량은 블리스터 단위.</summary>
    internal sealed class OrderInfo
    {
        public const string StatusReleased = "REL";   // 출고됨 — 이 상태만 시작 가능

        public OrderInfo(string workOrder, string productCode, string productName, string batch,
            int targetBlisters, int tabletsPerBlister, int blistersPerBox, string sapStatus)
        {
            WorkOrder = workOrder; ProductCode = productCode; ProductName = productName; Batch = batch;
            TargetBlisters = targetBlisters; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox; SapStatus = sapStatus;
        }

        public string WorkOrder { get; private set; }
        public string ProductCode { get; private set; }      // MATNR
        public string ProductName { get; private set; }      // MAKTX
        public string Batch { get; private set; }            // CHARG
        public int TargetBlisters { get; private set; }      // TGT_QTY (블리스터로 해석 — 확인 질문 1)
        public int TabletsPerBlister { get; private set; }   // TAB_PER_BLS
        public int BlistersPerBox { get; private set; }      // BLS_PER_BOX
        public string SapStatus { get; private set; }        // STATUS
        public bool CanStart { get { return SapStatus == StatusReleased; } }
    }

    /// <summary>한 시간대 실적(블리스터). 불량 4종: D01 실링, D02 포켓 빈칸(비전 자동), D03 인쇄, D04 호일 찢김.</summary>
    internal sealed class HourRow
    {
        public HourRow(string label, int punches, int sealing, int pocketEmpty, int printing, int foil)
        {
            Label = label; Punches = punches; Sealing = sealing; PocketEmpty = pocketEmpty; Printing = printing; Foil = foil;
        }

        public string Label { get; private set; }
        public int Punches { get; private set; }        // 총 펀칭 수
        public int Sealing { get; private set; }
        public int PocketEmpty { get; private set; }
        public int Printing { get; private set; }
        public int Foil { get; private set; }
        public int Defects { get { return Sealing + PocketEmpty + Printing + Foil; } }
        public int Good { get { return Punches - Defects; } }
        public bool OverLimit { get { return Quality.OverLimit(Defects, Punches); } }

        public HourRow WithDefect(string code, int qty)
        {
            switch (code)
            {
                case "D01": return new HourRow(Label, Punches, Sealing + qty, PocketEmpty, Printing, Foil);
                case "D03": return new HourRow(Label, Punches, Sealing, PocketEmpty, Printing + qty, Foil);
                case "D04": return new HourRow(Label, Punches, Sealing, PocketEmpty, Printing, Foil + qty);
                default: throw new ArgumentException("수동 입력 불량 유형이 아닙니다: " + code);
            }
        }
    }

    /// <summary>포장기 카운터(PLC) 현재 값. DB10.DBX8.0 운전, DB10.DBW10 속도.</summary>
    internal sealed class MachineState
    {
        public MachineState(bool running, int speedPerMin, int slowMinutes)
        {
            Running = running; SpeedPerMin = speedPerMin; SlowMinutes = slowMinutes;
        }

        public bool Running { get; private set; }
        public int SpeedPerMin { get; private set; }     // 블리스터/분
        public int SlowMinutes { get; private set; }     // 정상의 80 % 미만으로 이어진 분
        public bool SlowWarning { get { return Running && SlowMinutes >= Quality.SlowMinutesLimit && Quality.IsSlow(SpeedPerMin); } }
    }

    /// <summary>진행 중인 작업. Hours는 시간 순서(오래된 것 먼저), 마지막이 진행 중인 시간대.</summary>
    internal sealed class JobState
    {
        public JobState(OrderInfo order, string worker, DateTime startedAt, IList<HourRow> hours)
        {
            Order = order; Worker = worker; StartedAt = startedAt; Hours = hours;
        }

        public OrderInfo Order { get; private set; }
        public string Worker { get; private set; }
        public DateTime StartedAt { get; private set; }
        public IList<HourRow> Hours { get; private set; }

        public int Punches { get { return Hours.Sum(h => h.Punches); } }
        public int Defects { get { return Hours.Sum(h => h.Defects); } }
        public int Good { get { return Punches - Defects; } }
        public int GoodTablets { get { return Good * Order.TabletsPerBlister; } }
        public bool OverLimit { get { return Quality.OverLimit(Defects, Punches); } }
        public double DefectRate { get { return Punches == 0 ? 0 : 100.0 * Defects / Punches; } }
        public double Achievement { get { return Order.TargetBlisters == 0 ? 0 : 100.0 * Good / Order.TargetBlisters; } }

        public int DefectTotal(string code)
        {
            switch (code)
            {
                case "D01": return Hours.Sum(h => h.Sealing);
                case "D02": return Hours.Sum(h => h.PocketEmpty);
                case "D03": return Hours.Sum(h => h.Printing);
                case "D04": return Hours.Sum(h => h.Foil);
                default: return 0;
            }
        }
    }

    /// <summary>판정 기준(요구사항서 6절). 판정 함수는 한 곳 — 판정판·카드·표·dialog가 모두 이걸 쓴다.</summary>
    internal static class Quality
    {
        public const decimal LimitPercent = 0.5m;     // 불량률 한도(%) — 같으면 정상, 초과면 경고
        public const int NormalSpeed = 240;           // 블리스터/분
        public const int SlowPercent = 80;            // 정상의 80 % 미만
        public const int SlowMinutesLimit = 10;       // 10분 이상 이어지면 경고

        /// <summary>반올림 전 값으로 비교: 불량 ÷ 펀칭 × 100 &gt; 한도 ⇔ 불량 × 100 &gt; 한도 × 펀칭.</summary>
        public static bool OverLimit(int defects, int punches)
        {
            return punches > 0 && defects * 100m > LimitPercent * punches;
        }

        public static bool IsSlow(int speedPerMin) { return speedPerMin * 100 < NormalSpeed * SlowPercent; }
    }
}
