using System;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면이 쓰는 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// PLC(Mitsubishi Q, MC 프로토콜): 호기 n의 오프셋 = (n-1) x 100 — D100 온도 PV1(0.1 ℃), D101 온도 PV2(0.1 ℃, F0 계산값),
    ///   D102 압력(0.01 kgf/cm²), D110 공정 단계(0~4), D111 유지 경과(초), D112 회전 속도(rpm), M100 이상 정지.
    /// ERP(SAP RFC): ZFD_LOT_PRODUCT_R(입력 생산 Lot → MATNR/MAKTX/FILL_END/QTY/STER_CODE), ZFD_STER_RESULT_S(판정 전송).
    /// 기록은 수정 불가, 3년 보관(저장 쪽 책임).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>지금 시각(충전 후 90분 검사 기준). 실제는 DateTime.Now.</summary>
        DateTime Now { get; }

        /// <summary>살균기 1~4호기 현재 상태(1초 주기 갱신분).</summary>
        RetortState[] GetRetorts();

        /// <summary>카트 바코드 → 카트·Lot·제품 정보(ERP 조회 포함). 모르는 카트면 null.</summary>
        CartInfo FindCart(string cartBarcode);

        /// <summary>그 배치에 들어간 카트 목록.</summary>
        CartInfo[] GetBatchCarts(string batchNo);

        /// <summary>배치 시작: 배치 번호를 발번하고 PLC에 시작을 알린다. 발번한 배치 번호를 돌려준다.</summary>
        string StartBatch(int retortNo, CartInfo[] carts);

        /// <summary>살균 조건 마스터 읽기.</summary>
        SterCondition GetCondition(string code);

        /// <summary>최근 이벤트(알람·편차·이상 정지) 최신순, 모든 호기.</summary>
        BatchEvent[] GetRecentEvents(int max);

        /// <summary>배치 한 건(완료·진행 중 포함). 없으면 null.</summary>
        BatchRecord GetBatch(string batchNo);

        /// <summary>배치 기록 조회. retortNo 0 = 전체, product·decision null = 전체.</summary>
        BatchRecord[] SearchBatches(DateTime from, DateTime to, int retortNo, string product, string decision);

        string[] GetProducts();

        /// <summary>사원증 → QA 이름. QA 권한(SAP)이 없으면 null.</summary>
        string FindQaName(string badge);

        /// <summary>QA 판정을 ERP로 전송(ZFD_STER_RESULT_S: 배치, Lot 목록, F0, 판정, QA 사번, 판정 일시).</summary>
        void SendJudgement(QaResult result);
    }
}
