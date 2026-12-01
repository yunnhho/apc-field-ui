using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(검사 이력 DB 등)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>지금 적층 중인 모듈 시리얼(MD-yyMMdd-nnnn).</summary>
        string ModuleSerial { get; }

        /// <summary>이 모듈에서 지금까지 스캔한 셀(스캔 순서). 처음 시작이면 빈 목록.</summary>
        IList<ScanRecord> LoadScans();

        /// <summary>셀 ID로 검사 이력의 측정값을 받는다. 이력이 없으면 null.</summary>
        CellMeasurement FindCell(string cellId);

        /// <summary>모듈 적층 확정(12장 완료, 거부 셀 없음, 사원증 스캔 뒤).</summary>
        void ConfirmModule(string moduleSerial, string operatorBadge);
    }
}
