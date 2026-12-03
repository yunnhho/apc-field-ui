using System;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP 작업 지시 조회 결과(RFC ZPH_PKG_ORDER_R). 수량은 정 단위 목표, 환산은 TabPerBls 사용.</summary>
    internal sealed class OrderInfo
    {
        public readonly string OrderNo, Matnr, Maktx, Charg, Status;
        public readonly int TargetTablets, TabPerBls, BlsPerBox;

        public OrderInfo(string orderNo, string matnr, string maktx, string charg, int targetTablets, int tabPerBls, int blsPerBox, string status)
        {
            OrderNo = orderNo; Matnr = matnr; Maktx = maktx; Charg = charg;
            TargetTablets = targetTablets; TabPerBls = tabPerBls; BlsPerBox = blsPerBox; Status = status;
        }
    }

    /// <summary>진행 중인 작업(지시 + 작업자 + 시작 시각).</summary>
    internal sealed class JobSnapshot
    {
        public readonly OrderInfo Order;
        public readonly string Worker;
        public readonly DateTime StartedAt;

        public JobSnapshot(OrderInfo order, string worker, DateTime startedAt)
        {
            Order = order; Worker = worker; StartedAt = startedAt;
        }
    }

    /// <summary>포장기 카운터(PLC DB10). LowSpeedMinutes = 속도가 정상의 80 % 미만으로 이어진 분(소스가 계산).</summary>
    internal sealed class MachineState
    {
        public readonly int Punched, VisionRejects, SpeedPerMin, LowSpeedMinutes;   // DB10.DBD0 / DBD4 / DBW10
        public readonly bool Running;                                                // DB10.DBX8.0

        public MachineState(int punched, int visionRejects, bool running, int speedPerMin, int lowSpeedMinutes)
        {
            Punched = punched; VisionRejects = visionRejects; Running = running; SpeedPerMin = speedPerMin; LowSpeedMinutes = lowSpeedMinutes;
        }
    }

    /// <summary>한 시간대 집계. 불량은 유형 코드 D01~D04 순서(D02 = 비전 자동).</summary>
    internal sealed class HourRow
    {
        public readonly string Band;
        public readonly int Punched;
        public readonly int[] Defects;   // 길이 4: D01, D02, D03, D04

        public HourRow(string band, int punched, int d01, int d02, int d03, int d04)
        {
            Band = band; Punched = punched; Defects = new[] { d01, d02, d03, d04 };
        }

        public int DefectTotal { get { return Defects[0] + Defects[1] + Defects[2] + Defects[3]; } }
        public int Good { get { return Punched - DefectTotal; } }
        public int PocketEmpty { get { return Defects[1]; } }

        public HourRow WithAdded(int typeIndex, int qty)
        {
            var d = (int[])Defects.Clone();
            d[typeIndex] += qty;
            return new HourRow(Band, Punched, d[0], d[1], d[2], d[3]);
        }
    }

    /// <summary>마감 dialog에 보여 줄 읽기 전용 요약.</summary>
    internal sealed class CloseSummary
    {
        public readonly OrderInfo Order;
        public readonly int Punched, DefectTotal;
        public readonly bool MachineRunning;

        public CloseSummary(OrderInfo order, int punched, int defectTotal, bool machineRunning)
        {
            Order = order; Punched = punched; DefectTotal = defectTotal; MachineRunning = machineRunning;
        }

        public int Good { get { return Punched - DefectTotal; } }
        public int GoodTablets { get { return Good * Order.TabPerBls; } }
    }

    /// <summary>실적 저장 RFC(ZPH_PKG_RESULT_S)로 보낼 값.</summary>
    internal sealed class CloseResult
    {
        public readonly string OrderNo, Charg, Worker, Qa;
        public readonly int Good;
        public readonly int[] DefectsByType;
        public readonly DateTime StartedAt, ClosedAt;

        public CloseResult(string orderNo, string charg, int good, int[] defectsByType, string worker, string qa, DateTime startedAt, DateTime closedAt)
        {
            OrderNo = orderNo; Charg = charg; Good = good; DefectsByType = defectsByType; Worker = worker; Qa = qa; StartedAt = startedAt; ClosedAt = closedAt;
        }
    }
}
