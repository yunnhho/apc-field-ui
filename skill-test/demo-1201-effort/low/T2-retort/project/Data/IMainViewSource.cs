using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면 데이터 자리. 실제 연결(PLC, DB, Lot 서버, 권한 조회)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각(충전 후 경과 판정 기준).</summary>
        DateTime Now { get; }
        /// <summary>1~4호기 현재 상태(호기 순).</summary>
        IList<RetortState> GetRetorts();
        /// <summary>최근 이벤트(알람 포함), 최신순.</summary>
        IList<EventRow> GetEvents();
        /// <summary>스캔 대기 중인 카트 코드(프로그램 재시작 후 이어서 투입).</summary>
        IList<string> GetPendingCartCodes();
        /// <summary>카트 → 생산 Lot 정보. 등록되지 않은 카트는 null.</summary>
        CartInfo FindCart(string code);
        /// <summary>배치 시작(PLC 기동). 발번한 배치 번호를 돌려준다.</summary>
        string StartBatch(int retortNo, IList<string> cartCodes);
        /// <summary>완료 배치의 QA 판정 정보.</summary>
        QaBatch GetQaBatch(string batchNo);
        /// <summary>사원증이 QA 권한인지(권한 조회).</summary>
        bool IsQa(string badge);
        /// <summary>QA 판정 저장.</summary>
        void SaveJudgement(string batchNo, string decision, string remark, string badge);
        /// <summary>배치 기록 조회. retortNo 0 = 전체, product/decision "" = 전체.</summary>
        IList<HistoryRow> QueryHistory(DateTime from, DateTime to, int retortNo, string product, string decision);
    }
}
