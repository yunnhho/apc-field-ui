using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// SAP RFC: ZPH_PKG_ORDER_R(작업 지시 조회), ZPH_PKG_RESULT_S(실적 저장). PLC: Siemens S7-1200 DB10(S7 통신).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>작업 지시 조회(ZPH_PKG_ORDER_R). SAP에 없으면 null.</summary>
        WorkOrder LookupOrder(string orderCode);

        /// <summary>진행 중인 작업. 없으면 null.</summary>
        RunState GetRun();

        /// <summary>작업을 시작한다. 포장기 카운터(DB10.DBD0)를 0으로 리셋한다.</summary>
        void StartRun(WorkOrder order, string workerBadge);

        /// <summary>포장기 카운터와 운전 상태.</summary>
        MachineState GetMachine();

        /// <summary>유형 코드별 불량 합계(D02는 비전 자동, 나머지는 작업자 입력 누계).</summary>
        Dictionary<string, int> GetDefectCounts();

        /// <summary>시간대별 실적, 최근 시간대부터.</summary>
        IList<HourRow> GetHours();

        /// <summary>수동 불량 입력. 정정 불가(GMP) — 잘못 넣으면 같은 유형에 음수 수량 + 사유로 넣는다.</summary>
        void AddManualDefect(string code, int quantity, string reason, string workerBadge);

        /// <summary>SAP 실적 저장(ZPH_PKG_RESULT_S). 실패하면 false — 호출 쪽이 3회까지 재시도한다.</summary>
        bool SaveResult(ResultRecord record);

        /// <summary>실적 전송이 끝난 작업을 닫는다.</summary>
        void EndRun();
    }
}
