using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(검사 이력 DB, 모듈 이력)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>지금 적층 중인 모듈 시리얼(MD-yyMMdd-nnnn).</summary>
        string ModuleSerial { get; }

        /// <summary>이 모듈에 이미 스캔한 셀(자리 순서). 새 모듈이면 빈 목록 — 프로그램을 다시 켠 뒤 이어서 쌓을 때 쓴다.</summary>
        IList<CellScan> ScannedCells { get; }

        /// <summary>셀 ID로 검사 이력의 전압(V)·내부저항(mΩ)을 받는다. 이력이 없으면 null.</summary>
        CellScan FindCell(string cellId);

        /// <summary>적층 확정을 기록하고 다음 모듈 시리얼을 돌려준다.</summary>
        string ConfirmModule(string moduleSerial, string badge, int cellCount, decimal maxDeviationMv);
    }
}
