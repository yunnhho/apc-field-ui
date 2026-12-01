using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>불량 유형(요구사항서 6절). Auto = 비전 자동 집계, 작업자 입력 불가.</summary>
    internal sealed class DefectType
    {
        public readonly string Code;
        public readonly string Name;
        public readonly bool Auto;

        public DefectType(string code, string name, bool auto) { Code = code; Name = name; Auto = auto; }

        public string Display { get { return Code + " " + Name; } }

        /// <summary>순서는 Snapshot의 시간대 Defects 배열 순서와 같다.</summary>
        public static readonly DefectType[] All =
        {
            new DefectType("D01", "실링 불량", false),
            new DefectType("D02", "포켓 빈칸", true),
            new DefectType("D03", "인쇄 불량", false),
            new DefectType("D04", "호일 찢김", false),
        };
    }

    /// <summary>SAP ZPH_PKG_ORDER_R 출력(요구사항서 4절). 수량은 정 단위 TGT_QTY, 블리스터 = 정 ÷ TAB_PER_BLS.</summary>
    internal sealed class WorkOrder
    {
        public readonly string OrderNo, Material, ProductName, Batch;
        public readonly int TargetTablets, TabletsPerBlister, BlistersPerBox;

        public WorkOrder(string orderNo, string material, string productName, string batch, int targetTablets, int tabletsPerBlister, int blistersPerBox)
        {
            OrderNo = orderNo; Material = material; ProductName = productName; Batch = batch;
            TargetTablets = targetTablets; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox;
        }

        public int TargetBlisters { get { return TargetTablets / TabletsPerBlister; } }
    }

    /// <summary>1시간 단위 실적(정시 기준, 첫 시간대는 시작 시각부터). Defects = DefectType.All 순서.</summary>
    internal sealed class HourSlot
    {
        public readonly string Label;
        public readonly int Punched;
        public readonly int[] Defects;

        public HourSlot(string label, int punched, int[] defects) { Label = label; Punched = punched; Defects = defects; }

        public int DefectTotal { get { int t = 0; foreach (int d in Defects) t += d; return t; } }
        public int Good { get { return Punched - DefectTotal; } }
        public int PocketEmpty { get { return Defects[1]; } }
    }

    /// <summary>화면이 한 번에 읽는 현재 상태(PLC 카운터 + 시간대별 집계). Order가 null이면 작업 지시 없음.</summary>
    internal sealed class Snapshot
    {
        public readonly WorkOrder Order;
        public readonly string Worker;
        public readonly bool Running;
        public readonly int SpeedPerMin;
        public readonly int SlowMinutes;
        public readonly IList<HourSlot> Slots;
        /// <summary>SAP 전송 실패(재시도 3회 후)로 남은 미전송 실적의 작업 지시. 없으면 빈 문자열.</summary>
        public readonly string UnsentOrderNo;

        public Snapshot(WorkOrder order, string worker, bool running, int speedPerMin, int slowMinutes, IList<HourSlot> slots, string unsentOrderNo)
        {
            UnsentOrderNo = unsentOrderNo;
            Order = order; Worker = worker; Running = running; SpeedPerMin = speedPerMin; SlowMinutes = slowMinutes; Slots = slots;
        }

        public int Punched { get { int t = 0; foreach (HourSlot s in Slots) t += s.Punched; return t; } }
        public int Good { get { return Punched - DefectTotal; } }
        public int DefectTotal { get { int t = 0; foreach (HourSlot s in Slots) t += s.DefectTotal; return t; } }
        public int DefectOf(int typeIndex) { int t = 0; foreach (HourSlot s in Slots) t += s.Defects[typeIndex]; return t; }
    }
}
