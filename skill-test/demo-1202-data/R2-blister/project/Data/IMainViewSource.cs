using System;

namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC S7 통신, SAP RFC)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 작업·카운터·시간대별 실적(통신 상태 포함). 화면이 주기적으로 읽는다.</summary>
        WorkSnapshot Read();

        /// <summary>SAP ZPH_PKG_ORDER_R 로 지시 조회. 없는 지시는 null (SAP 끊김은 Read().SapOnline 으로 먼저 막는다).</summary>
        OrderInfo FindOrder(string workOrder);

        /// <summary>지시 + 작업자 사원증으로 작업 시작. PLC 카운터를 리셋한다(DB10.DBD0).</summary>
        void StartWork(OrderInfo order, string workerBadge);

        /// <summary>진행 중 작업자 교체(교대). 변경 시각은 기록으로 남는다.</summary>
        void ChangeWorker(string workerBadge);

        /// <summary>수동 불량 입력. 정정은 같은 유형에 음수 수량 + 사유(기록 수정 금지).</summary>
        void AddDefect(DefectType type, int quantity, string reason);

        /// <summary>지금까지의 실적 요약(마감 dialog용). 진행 중 지시가 없으면 null.</summary>
        CloseSummary GetCloseSummary();

        /// <summary>실적 마감. SAP ZPH_PKG_RESULT_S 호출(3회 재시도), 결과로 전송 여부를 돌려준다.</summary>
        CloseResult Close(string workerBadge, string qaBadge);
    }
}
