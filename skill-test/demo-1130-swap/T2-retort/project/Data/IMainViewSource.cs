using System;
using System.Collections.Generic;
using RetortBatchRecorder.Domain;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면 데이터 자리. 실제 연결(PLC, DB, 생산 Lot 조회, 사원증 권한)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        DateTime Now { get; }
        IList<UnitSnapshot> GetUnits();
        IList<EventRow> GetRecentEvents();

        /// <summary>카트 바코드 → 생산 Lot·충전 일시·살균 조건 코드. 없으면 null.</summary>
        Cart FindCart(string code);

        /// <summary>배치 번호 발번(RB + 호기 + yyMMdd-nn)과 PLC 시작 지시.</summary>
        string StartBatch(int unit, string conditionCode, IList<string> cartCodes);

        /// <summary>그 호기의 완료·미판정 배치. 없으면 null.</summary>
        BatchRecord GetPendingJudge(int unit);

        /// <summary>QA 권한이 있는 사원증이면 이름, 아니면 null.</summary>
        string FindQaName(string badge);

        void SubmitJudgement(string batchNo, string decision, string remark, string qaName);

        IList<BatchRecord> SearchBatches(BatchFilter filter);
    }
}
