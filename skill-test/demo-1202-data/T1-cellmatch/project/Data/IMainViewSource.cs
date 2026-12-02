namespace CellMatchStack.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC, SAP, 검사 이력 DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>SAP에서 받은 모듈 시리얼(MD-yyMMdd-nnnn). 아직 못 받았으면 "".</summary>
        string ModuleSerial { get; }

        /// <summary>SAP 작업 지시의 제품명(길 수 있음). 못 받았으면 "".</summary>
        string ProductName { get; }

        /// <summary>적층 지그 PLC 통신 상태.</summary>
        bool PlcConnected { get; }

        /// <summary>SAP 통신 상태.</summary>
        bool SapConnected { get; }

        /// <summary>화면을 열 때 이미 지그에 놓인 셀의 스캔 기록(아래 자리부터 순서대로, 마지막이 거부일 수 있음).</summary>
        ScanRecord[] ScanHistory();

        /// <summary>검사 이력에서 셀 ID의 측정값을 받는다. 이력이 없으면 null.</summary>
        CellMeasurement FindCell(string cellId);

        /// <summary>모듈 적층 확정을 기록한다(사원증 포함). 성공 여부.</summary>
        bool SaveStack(string moduleSerial, string operatorBadge, int cellCount, decimal maxVoltageDevMv, decimal maxResistanceDev);
    }
}
