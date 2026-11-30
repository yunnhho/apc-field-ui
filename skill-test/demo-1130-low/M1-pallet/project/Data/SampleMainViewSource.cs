using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace PalletPacker.Data
{
    /// <summary>화면 확인·render용 샘플 데이터(메모리). 3층 5번째 박스까지 쌓인 상태(21/40)로 시작한다.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        public const int Floors = 5;
        public const int CellsPerFloor = 8;
        private static readonly Regex BoxLabel = new Regex(@"^BX-([A-Za-z0-9]+)-(\d{5})$");

        private readonly WorkOrder _order = new WorkOrder("AB212", "한빛전자", Floors * CellsPerFloor);
        private readonly HashSet<string> _scanned = new HashSet<string>();
        private readonly DateTime?[] _floorDoneAt = new DateTime?[Floors];
        private int _count;

        public SampleMainViewSource()
        {
            var floor1 = new DateTime(2026, 11, 30, 13, 41, 7);
            var floor2 = new DateTime(2026, 11, 30, 13, 58, 42);
            for (int i = 1; i <= 21; i++)
            {
                _scanned.Add("BX-AB212-" + (i + 19).ToString("00000"));
                _count++;
            }
            _floorDoneAt[0] = floor1;
            _floorDoneAt[1] = floor2;
        }

        public WorkOrder GetWorkOrder() { return _order; }

        public PalletSnapshot GetPallet()
        {
            return new PalletSnapshot(_count, (DateTime?[])_floorDoneAt.Clone());
        }

        public BoxScanResult ScanBox(string label)
        {
            var m = BoxLabel.Match(label);
            if (!m.Success) return new BoxScanResult(false, "박스 라벨이 아님 · " + label);
            if (m.Groups[1].Value != _order.PartNo)
                return new BoxScanResult(false, "품번 불일치 · " + m.Groups[1].Value + " ≠ " + _order.PartNo);
            if (_scanned.Contains(label)) return new BoxScanResult(false, "이미 스캔한 박스 · " + label);
            if (_count >= _order.TargetBoxes) return new BoxScanResult(false, "팔레트 만재 · 마감 필요");

            _scanned.Add(label);
            _count++;
            if (_count % CellsPerFloor == 0) _floorDoneAt[_count / CellsPerFloor - 1] = DateTime.Now;
            return new BoxScanResult(true, "");
        }

        public void ClosePallet(string palletLabel, string employeeId, decimal totalKg)
        {
            _scanned.Clear();
            _count = 0;
            for (int i = 0; i < Floors; i++) _floorDoneAt[i] = null;
        }
    }
}
