using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 메인 화면·조회 화면·QA 판정 dialog가 쓰는 데이터 자리. 실제 연결(PLC, DB, 사원증 권한 조회)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각(경과·90분 초과 계산 기준).</summary>
        DateTime Now { get; }

        /// <summary>살균기 1~4호기의 현재 상태(호기 순).</summary>
        IList<RetortSnapshot> GetRetorts();

        /// <summary>최근 이벤트(알람) 이력, 최신순.</summary>
        IList<EventRow> GetRecentEvents();

        /// <summary>카트 바코드로 카트·Lot 정보 조회. 등록되지 않았으면 null.</summary>
        CartInfo FindCart(string cartNo);

        /// <summary>배치 시작(PLC에 지시, 배치 번호 발번). 만든 배치 번호를 돌려준다.</summary>
        string StartBatch(int retortNo, IList<CartInfo> carts);

        /// <summary>호기에서 막 끝난 배치(QA 판정 대상). 없으면 null.</summary>
        BatchRecord GetCompletedBatch(int retortNo);

        /// <summary>배치 이벤트 목록(시간 순).</summary>
        IList<EventRow> GetBatchEvents(string batchNo);

        /// <summary>사원증이 QA 권한인지(권한 조회).</summary>
        bool IsQaBadge(string badge);

        /// <summary>QA 판정 저장.</summary>
        void SaveJudgement(string batchNo, string verdict, string note, string qaId);

        /// <summary>배치 기록 조회. retortNo 0 = 전체, product·verdict null = 전체, verdict "판정 대기" = 미판정.</summary>
        IList<BatchRecord> SearchBatches(DateTime from, DateTime to, int retortNo, string product, string verdict);
    }
}
