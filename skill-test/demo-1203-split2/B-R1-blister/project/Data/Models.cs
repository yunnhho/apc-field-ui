using System;
using System.Globalization;

namespace BlisterPackOutput.Data
{
    /// <summary>SAP ZPH_PKG_ORDER_R 출력(MATNR/MAKTX, CHARG, TGT_QTY, TAB_PER_BLS, BLS_PER_BOX, STATUS) + 시작 정보.</summary>
    internal sealed class OrderInfo
    {
        public readonly string OrderNo, MaterialCode, MaterialName, Batch, WorkerId;
        public readonly int TargetTablets, TabletsPerBlister, BlistersPerBox;
        public readonly DateTime StartedAt;

        public OrderInfo(string orderNo, string materialCode, string materialName, string batch, int targetTablets,
            int tabletsPerBlister, int blistersPerBox, string workerId, DateTime startedAt)
        {
            OrderNo = orderNo; MaterialCode = materialCode; MaterialName = materialName; Batch = batch;
            TargetTablets = targetTablets; TabletsPerBlister = tabletsPerBlister; BlistersPerBox = blistersPerBox;
            WorkerId = workerId; StartedAt = startedAt;
        }

        /// <summary>수량은 블리스터 단위로 관리한다(요구사항서 4절).</summary>
        public int TargetBlisters { get { return TargetTablets / TabletsPerBlister; } }
    }

    /// <summary>PLC 카운터(총 펀칭 DB10.DBD0, 비전 리젝트 DB10.DBD4)와 작업자가 입력한 유형별 불량. 모두 블리스터.</summary>
    internal sealed class Counters
    {
        public readonly int Punch, VisionReject, Sealing, Printing, Foil;

        public Counters(int punch, int visionReject, int sealing, int printing, int foil)
        {
            Punch = punch; VisionReject = visionReject; Sealing = sealing; Printing = printing; Foil = foil;
        }

        public int ManualDefects { get { return Sealing + Printing + Foil; } }
        public int DefectTotal { get { return VisionReject + ManualDefects; } }
        /// <summary>양품 = 총 펀칭 − 비전 리젝트 − 수동 입력 불량(요구사항서 5절).</summary>
        public int Good { get { return Punch - DefectTotal; } }
    }

    /// <summary>시간대 한 줄. 첫 시간대는 작업 시작 시각부터, 마지막은 진행 중.</summary>
    internal sealed class HourSlot
    {
        public readonly DateTime From, To;
        public readonly int Punch, Defects, VisionRejects;

        public HourSlot(DateTime from, DateTime to, int punch, int defects, int visionRejects)
        {
            From = from; To = to; Punch = punch; Defects = defects; VisionRejects = visionRejects;
        }

        public int Good { get { return Punch - Defects; } }
        public string Label { get { return From.ToString("HH:mm", CultureInfo.InvariantCulture) + "~" + To.ToString("HH:mm", CultureInfo.InvariantCulture); } }
    }

    /// <summary>기계 속도(DB10.DBW10, 블리스터/분)와 정상 대비 낮은 상태가 이어진 분.</summary>
    internal sealed class SpeedInfo
    {
        public readonly int Current, Normal, LowMinutes;

        public SpeedInfo(int current, int normal, int lowMinutes) { Current = current; Normal = normal; LowMinutes = lowMinutes; }
    }
}
