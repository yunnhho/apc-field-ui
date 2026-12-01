namespace CellMatchStack.Data
{
    /// <summary>검사 이력에서 셀 ID로 받은 측정값. 전압은 V(0.001 단위), 내부저항은 mΩ(0.01 단위)이고 decimal이라 경계 비교가 정확하다.</summary>
    internal sealed class CellMeasurement
    {
        public CellMeasurement(string cellId, decimal voltageV, decimal resistanceMohm)
        {
            CellId = cellId;
            VoltageV = voltageV;
            ResistanceMohm = resistanceMohm;
        }

        public string CellId { get; private set; }
        public decimal VoltageV { get; private set; }
        public decimal ResistanceMohm { get; private set; }
    }
}
