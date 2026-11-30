using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC 카운터, DB, 사원 인증)은 이 인터페이스를 구현해 넣는다.
    /// 수량은 모두 블리스터 단위, 정 환산은 화면이 WorkOrder.PiecesPerBlister로 한다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>진행 중인 작업 지시. 없으면 null(대기).</summary>
        WorkOrder GetActiveWorkOrder();

        /// <summary>스캔한 코드의 작업 지시. 등록되지 않았으면 null.</summary>
        WorkOrder FindWorkOrder(string code);

        void StartWorkOrder(string code);

        /// <summary>진행 중 작업 지시의 구분별 누적 수량.</summary>
        int GetQuantity(QtyKind kind);

        /// <summary>시간대별 실적, 오래된 시간대부터. 마지막이 현재 시간대.</summary>
        IList<HourlyRecord> GetHourlyRecords();

        /// <summary>현재 시간대에 수량을 더한다.</summary>
        void AddQuantity(QtyKind kind, int blisters);

        /// <summary>실적 마감. qaBadge는 불량률 한도 초과일 때만 값이 있다.</summary>
        void CloseWorkOrder(string workerBadge, string qaBadge);
    }
}
