using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(검사 이력 DB, 생산 DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>지금 적층 중인 모듈 시리얼(MD-yyMMdd-nnnn).</summary>
        string GetModuleSerial();

        /// <summary>현재 모듈에 이미 스캔된 셀(프로그램 재시작 시 복원). 쌓은 순서.</summary>
        IList<ScanRecord> GetStackScans();

        /// <summary>셀 ID로 검사 이력의 측정값을 받는다. 이력이 없으면 null.</summary>
        CellMeasurement GetMeasurement(string cellId);

        /// <summary>모듈 적층 확정을 기록하고 다음 모듈 시리얼을 준비한다.</summary>
        void ConfirmModule(string moduleSerial, string employeeId, int cellCount, decimal maxDeviationMv);
    }
}
