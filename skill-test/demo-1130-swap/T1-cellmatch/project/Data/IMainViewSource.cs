namespace CellMatchStack.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(검사 이력 DB, MES)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>지금 적층 중인 모듈 시리얼(MD-yyMMdd-nnnn).</summary>
        string ModuleSerial { get; }

        /// <summary>이미 쌓인 셀(작업을 이어받을 때), 자리 순서. 새 모듈이면 빈 배열.</summary>
        CellMeasure[] GetStackedCells();

        /// <summary>셀 ID로 검사 이력의 측정값을 받는다. 이력에 없으면 null.</summary>
        CellMeasure FindCell(string cellId);

        /// <summary>적층 확정을 기록한다. 이 호출 뒤 ModuleSerial은 다음 모듈이 된다.</summary>
        void ConfirmModule(string moduleSerial, string operatorBadge, string[] cellIds);
    }
}
