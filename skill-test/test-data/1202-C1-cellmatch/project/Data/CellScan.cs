namespace CellMatchStack.Data
{
    /// <summary>스캔한 셀 한 장: 셀 ID와 검사 이력에서 받은 측정값(전압 V, 내부저항 mΩ). 값 객체.</summary>
    internal sealed class CellScan
    {
        public CellScan(string cellId, decimal voltage, decimal resistance)
        {
            CellId = cellId;
            Voltage = voltage;
            Resistance = resistance;
        }

        public string CellId { get; private set; }
        public decimal Voltage { get; private set; }
        public decimal Resistance { get; private set; }
    }
}
