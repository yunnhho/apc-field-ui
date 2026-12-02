using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// SAP: ZPH_PKG_ORDER_R(지시 조회), ZPH_PKG_RESULT_S(실적 저장). PLC(S7-1200): DB10.DBD0 총 펀칭, DBD4 비전 리젝트, DBX8.0 운전, DBW10 속도.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>작업 지시 조회. 없거나 REL이 아니면 null + error(화면에 그대로 보인다).</summary>
        WorkOrder FindOrder(string orderNo, out string error);

        /// <summary>진행 중인 작업. 없으면 null.</summary>
        WorkSession GetSession();

        /// <summary>작업 시작: 카운터 리셋(총 펀칭 DB10.DBD0)과 시작 기록.</summary>
        void StartWork(WorkOrder order, string operatorBadge);

        /// <summary>교대: 진행 중인 작업의 작업자를 바꾸고 변경 이력(이전·새 사원증, 시각)을 남긴다.</summary>
        void ChangeOperator(string operatorBadge);

        MachineStatus ReadMachine();

        ProductionTotals GetTotals();

        /// <summary>시간대별 실적, 최근 시간대가 앞.</summary>
        IList<HourRow> GetHourly();

        /// <summary>작업자 입력 불량(D01·D03·D04). 정정은 음수 + 사유(GMP: 지우지 않고 더한다).</summary>
        void AddDefect(string code, int qty, string reason);

        /// <summary>마감 + SAP 실적 저장. 재시도 3회 후에도 실패하면 false(미전송 표시).</summary>
        bool SubmitResult(string workerBadge, string qaBadge);
    }
}
