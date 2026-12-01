using System;

namespace CellMatchStack.Data
{
    /// <summary>이 모듈에서 이미 스캔한 셀 한 건(스캔 순서대로). 화면은 같은 판정 함수로 다시 쌓아 상태를 복원한다.</summary>
    internal sealed class ScanRecord
    {
        public ScanRecord(string cellId, DateTime scannedAt)
        {
            CellId = cellId;
            ScannedAt = scannedAt;
        }

        public string CellId { get; private set; }
        public DateTime ScannedAt { get; private set; }
    }
}
