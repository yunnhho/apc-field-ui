namespace CellMatchStack.Data
{
    /// <summary>셀 한 장의 검사 이력 측정값. 전압은 0.1 mV 단위, 내부저항은 0.01 mΩ 단위 정수(경계 비교가 정확하도록).</summary>
    internal sealed class CellMeasure
    {
        public CellMeasure(string id, int voltageDmv, int resistanceCmo)
        {
            Id = id;
            VoltageDmv = voltageDmv;
            ResistanceCmo = resistanceCmo;
        }

        public string Id { get; }
        /// <summary>전압, 0.1 mV 단위 (36482 = 3.6482 V).</summary>
        public int VoltageDmv { get; }
        /// <summary>내부저항, 0.01 mΩ 단위 (102 = 1.02 mΩ).</summary>
        public int ResistanceCmo { get; }
    }
}
