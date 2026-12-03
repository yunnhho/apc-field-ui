namespace PalletPacker.Data
{
    /// <summary>
    /// 메인 화면 데이터. 실제 연결(스캐너 후처리, 저울, DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        WorkOrder GetWorkOrder();
        PalletSnapshot GetPallet();

        /// <summary>박스 라벨 한 건 처리(품번·중복·만재 검사 포함). 받아들이면 팔레트 현황에 반영된다.</summary>
        BoxScanResult ScanBox(string label);

        /// <summary>팔레트 마감 기록 후 빈 팔레트로 시작.</summary>
        void ClosePallet(string palletLabel, string employeeId, decimal totalKg);
    }
}
