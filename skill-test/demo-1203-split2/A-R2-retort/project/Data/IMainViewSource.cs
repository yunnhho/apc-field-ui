using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면이 읽는 값과 일으키는 동작. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// PLC: Mitsubishi Q MC 프로토콜, 호기 n 오프셋 (n-1)*100 — D100 PV1, D101 PV2(냉점), D102 압력(0.01), D110 단계, D111 유지 경과(초), D112 rpm, M100 이상 정지.
    /// ERP(SAP RFC): ZFD_LOT_PRODUCT_R(Lot → 제품·충전 완료·수량·살균 조건), ZFD_STER_RESULT_S(판정 전송).
    /// </summary>
    internal interface IMainViewSource
    {
        DateTime Now { get; }

        /// <summary>살균기 4대의 현재 상태(1~4호기 순).</summary>
        IList<SterilizerState> GetSterilizers();
        SterCondition GetCondition(string sterCode);
        IList<string> GetProductNames();

        /// <summary>배치의 냉점 온도(PV2) 1분 간격, 과거 → 현재.</summary>
        double[] GetTemperatureTrend(string batchNo);
        /// <summary>배치의 F0 누적 1분 간격, 과거 → 현재. 마지막 값 = 현재(최종) F0.</summary>
        double[] GetF0Trend(string batchNo);
        /// <summary>전 호기 최근 이벤트, 최신 순.</summary>
        IList<BatchEvent> GetRecentEvents();
        IList<BatchEvent> GetBatchEvents(string batchNo);

        /// <summary>카트 바코드 → 카트·Lot·제품 정보. 모르는 카트 null.</summary>
        CartInfo FindCart(string cartCode);
        /// <summary>이미 배치에 들어간 카트인지.</summary>
        bool IsCartUsed(string cartCode);
        /// <summary>배치 시작. 발번한 배치 번호를 돌려준다.</summary>
        string StartBatch(int unit, IList<CartInfo> carts);

        BatchRecord GetBatch(string batchNo);
        IList<BatchRecord> SearchBatches(DateTime fromDate, DateTime toDate, int unit, string productName, string judgement);

        /// <summary>QA 권한 사원증인지(SAP 권한).</summary>
        bool IsQaBadge(string badge);
        /// <summary>판정 전송(ZFD_STER_RESULT_S): 배치, Lot 목록, F0, 판정, QA 사번, 판정 일시.</summary>
        void SubmitJudgement(string batchNo, string judgement, string remark, string qaBadge);
    }
}
