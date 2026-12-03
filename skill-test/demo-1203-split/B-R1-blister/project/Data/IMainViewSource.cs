using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// SAP RFC ZPH_PKG_ORDER_R / ZPH_PKG_RESULT_S, PLC Siemens S7-1200 DB10 (DBD0 총 펀칭, DBD4 비전 리젝트, DBX8.0 운전, DBW10 속도).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>작업 지시 바코드로 SAP 지시 조회(ZPH_PKG_ORDER_R). 실패 사유는 Error.</summary>
        OrderLookup FindOrder(string workOrder);

        /// <summary>진행 중인 작업. 없으면 null.</summary>
        JobState GetJob();

        /// <summary>작업 시작: 지시 + 작업자 사원증. PLC 총 펀칭 수 리셋.</summary>
        JobState StartJob(OrderInfo order, string workerBadge);

        /// <summary>교대: 작업자 변경 기록.</summary>
        void ChangeWorker(string workerBadge);

        CounterSnapshot GetCounter();

        /// <summary>유형별 불량 누계(수동 입력 + 비전 자동).</summary>
        DefectCounts GetDefects();

        IList<HourRow> GetHourly();

        /// <summary>수동 불량 입력(D01·D03·D04). 정정은 같은 유형에 음수 + 사유. 기록은 고치거나 지우지 않는다.</summary>
        void AddManualDefect(string code, int quantity, string reason);

        /// <summary>SAP 실적 저장(ZPH_PKG_RESULT_S). 실패하면 false.</summary>
        bool SaveResult(ResultRecord record);

        /// <summary>마감 처리. sent=false면 미전송으로 표시.</summary>
        void EndJob(bool sent);
    }
}
