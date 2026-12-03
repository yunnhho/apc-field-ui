using System;

namespace PalletPacker.Data
{
    /// <summary>현재 작업 지시.</summary>
    internal sealed class WorkOrder
    {
        public WorkOrder(string partNo, string customer, int targetBoxes)
        {
            PartNo = partNo; Customer = customer; TargetBoxes = targetBoxes;
        }
        public string PartNo { get; private set; }
        public string Customer { get; private set; }
        public int TargetBoxes { get; private set; }
    }

    /// <summary>팔레트 적재 현황. FloorDoneAt[i] = i+1층을 채운 시각(아직이면 null).</summary>
    internal sealed class PalletSnapshot
    {
        public PalletSnapshot(int boxCount, DateTime?[] floorDoneAt)
        {
            BoxCount = boxCount; FloorDoneAt = floorDoneAt;
        }
        public int BoxCount { get; private set; }
        public DateTime?[] FloorDoneAt { get; private set; }
    }

    /// <summary>박스 라벨 스캔 결과. 거부면 Reason에 "구분 · 상세" 문구.</summary>
    internal sealed class BoxScanResult
    {
        public BoxScanResult(bool accepted, string reason)
        {
            Accepted = accepted; Reason = reason;
        }
        public bool Accepted { get; private set; }
        public string Reason { get; private set; }
    }
}
