using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// SAP: ZPH_PKG_ORDER_R(지시 조회), ZPH_PKG_RESULT_S(실적 저장, 실패 시 재시도 3회 후 미전송).
    /// PLC(S7-1200): DB10.DBD0 총 펀칭, DB10.DBD4 비전 리젝트, DB10.DBX8.0 운전, DB10.DBW10 속도.
    /// </summary>
    internal interface IMainViewSource
    {
        OrderInfo GetOrder();
        Counters GetCounters();
        IList<HourSlot> GetHourly();
        SpeedInfo GetSpeed();
        /// <summary>DB10.DBX8.0 — 운전 중이면 실적 마감 불가.</summary>
        bool IsMachineRunning();
        /// <summary>작업자 입력 불량 추가(D01 실링 / D03 인쇄 / D04 호일). 정정 불가 — 호출 후 되돌리지 않는다.</summary>
        void AddManualDefect(string code, int qty);
        /// <summary>실적 마감·전송(ZPH_PKG_RESULT_S). workerId·qaId는 사원증 스캔값(QA는 한도 초과 때만).</summary>
        void CloseOrder(string workerId, string qaId);
    }
}
