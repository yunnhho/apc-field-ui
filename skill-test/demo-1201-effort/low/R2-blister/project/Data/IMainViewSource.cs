namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// SAP: ZPH_PKG_ORDER_R(작업 지시 조회), ZPH_PKG_RESULT_S(실적 저장). PLC(S7-1200): DB10.DBD0 총 펀칭, DBD4 비전 리젝트, DBX8.0 운전, DBW10 속도.
    /// 오류 반환형은 "사용자에게 보일 문장 또는 null(성공)".
    /// </summary>
    internal interface IMainViewSource
    {
        Snapshot GetSnapshot();

        /// <summary>작업 지시 바코드 확인(SAP 조회). 진행 중 지시가 있거나 STATUS가 REL이 아니면 오류 문장.</summary>
        string CheckOrder(string orderNo);

        /// <summary>작업 시작: 사원증 확인 후 카운터 리셋. 오류 문장 또는 null.</summary>
        string StartOrder(string orderNo, string badge);

        /// <summary>수동 불량 입력(정정 불가, 음수는 정정 + 사유). 오류 문장 또는 null.</summary>
        string AddDefect(string code, int quantity, string reason);

        /// <summary>실적 마감 + SAP 전송(실패 시 재시도 3회, 이후 미전송 표시). 오류 문장 또는 null.</summary>
        string CloseOrder(string worker, string qa);
    }
}
