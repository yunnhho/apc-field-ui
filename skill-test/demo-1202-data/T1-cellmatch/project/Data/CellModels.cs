using System;

namespace CellMatchStack.Data
{
    /// <summary>검사 이력에서 받은 셀 측정값(전압 V, 내부저항 mΩ). 값 객체.</summary>
    internal sealed class CellMeasurement
    {
        public readonly decimal Voltage;
        public readonly decimal Resistance;

        public CellMeasurement(decimal voltage, decimal resistance)
        {
            Voltage = voltage;
            Resistance = resistance;
        }
    }

    /// <summary>스캔 한 건: 셀 ID + 그 셀의 측정값 + 스캔 시각.</summary>
    internal sealed class ScanRecord
    {
        public readonly string CellId;
        public readonly CellMeasurement Measurement;
        public readonly DateTime At;

        public ScanRecord(string cellId, CellMeasurement measurement, DateTime at)
        {
            CellId = cellId;
            Measurement = measurement;
            At = at;
        }
    }

    /// <summary>지그 자리에 놓인 셀 한 장: 자리 번호(1부터) + 스캔 + 판정.</summary>
    internal sealed class StackedCell
    {
        public readonly int Slot;
        public readonly ScanRecord Record;
        public readonly CellVerdict Verdict;

        public StackedCell(int slot, ScanRecord record, CellVerdict verdict)
        {
            Slot = slot;
            Record = record;
            Verdict = verdict;
        }
    }
}
