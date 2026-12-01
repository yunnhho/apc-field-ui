using System.Collections.Generic;

namespace CellMatchStack.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(검사 이력 DB, MES)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>지금 적층 중인 모듈 시리얼 (MD-yyMMdd-nnnn).</summary>
        string GetModuleSerial();

        /// <summary>화면을 열 때 이미 쌓여 있는 셀(자리 순서). 새 모듈이면 빈 목록.</summary>
        IList<StackedCell> GetInitialStack();

        /// <summary>셀 ID(CL-yyMMdd-nnnnnn)로 검사 이력의 전압·내부저항을 받는다. 이력이 없으면 false.</summary>
        bool TryGetMeasurement(string cellId, out CellMeasurement measurement);

        /// <summary>적층 확정을 저장하고 다음 모듈 시리얼을 돌려준다.</summary>
        string ConfirmStack(string moduleSerial, string employeeId, IList<StackedCell> stack);
    }
}
