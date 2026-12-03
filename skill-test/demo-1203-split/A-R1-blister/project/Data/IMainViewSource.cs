using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(SAP RFC, PLC S7)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>진행 중 작업. 없으면 null.</summary>
        JobSnapshot GetJob();

        /// <summary>SAP 지시 조회(RFC ZPH_PKG_ORDER_R). 못 찾으면 null + error 문구.</summary>
        OrderInfo FindOrder(string orderNo, out string error);

        /// <summary>작업 시작(작업자 사원증 확정). 포장기 카운터는 시작 시 리셋(DB10.DBD0).</summary>
        JobSnapshot StartJob(OrderInfo order, string workerBadge);

        /// <summary>포장기 카운터(PLC S7-1200 DB10).</summary>
        MachineState ReadMachine();

        /// <summary>시간대별 집계(오래된 시간대부터, 마지막 줄이 진행 중).</summary>
        IList<HourRow> GetHourly();

        /// <summary>작업자 입력 불량 추가. qty가 음수면 정정(사유 필수). 수정·삭제는 없다(GMP).</summary>
        void AddManualDefect(int typeIndex, int qty, string reason);

        /// <summary>실적 저장(RFC ZPH_PKG_RESULT_S, 재시도 3회). 실패하면 false — 소스가 미전송으로 표시한다. 작업은 끝난 상태가 된다.</summary>
        bool CloseJob(CloseResult result);
    }
}
