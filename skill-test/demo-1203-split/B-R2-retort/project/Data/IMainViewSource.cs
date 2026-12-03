using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면이 읽고 쓰는 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// PLC: Mitsubishi Q MC 프로토콜, 호기 n의 오프셋 = (n-1)*100
    ///   D100 온도 PV1(0.1 ℃) · D101 온도 PV2(0.1 ℃, F0 계산) · D102 압력(0.01 kgf/cm²) · D110 공정 단계 0~4
    ///   D111 유지 경과(초) · D112 회전(rpm) · M100 이상 정지
    /// ERP(SAP RFC): ZFD_LOT_PRODUCT_R(생산 Lot → 제품·충전 완료·수량·살균 조건), ZFD_STER_RESULT_S(판정 결과 전송)
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각(실제는 DateTime.Now, 샘플은 고정값).</summary>
        DateTime Now { get; }

        /// <summary>살균기 4대의 현재 상태(1호기~4호기 순).</summary>
        IList<UnitSnapshot> GetUnits();

        /// <summary>살균 조건 마스터 한 줄. 없으면 null.</summary>
        SterCondition GetCondition(string code);

        /// <summary>카트 바코드로 Lot·제품 정보를 찾는다(ZFD_LOT_PRODUCT_R). 없으면 null.</summary>
        CartInfo FindCart(string barcode);

        /// <summary>그 호기에서 이미 스캔해 둔 카트(투입 전 목록).</summary>
        IList<CartInfo> GetStagedCarts(int unit);

        /// <summary>배치를 시작하고 발번한 배치 번호를 돌려준다.</summary>
        string StartBatch(int unit, IList<CartInfo> carts);

        /// <summary>최근 이벤트(최근 것이 앞).</summary>
        IList<EventRecord> GetRecentEvents();

        /// <summary>완료 배치 한 건(QA 판정 대상). 없으면 null.</summary>
        BatchRecord GetBatch(string batchNo);

        /// <summary>
        /// 배치 기록 조회. unit 0 = 전체, product 빈 문자열 = 전체,
        /// verdictFilter: "" 전체 / "미판정" / "출고 가능" / "보류" / "폐기".
        /// </summary>
        IList<BatchRecord> SearchBatches(DateTime from, DateTime to, int unit, string product, string verdictFilter);

        IList<string> GetProductNames();

        /// <summary>QA 사원증 확인(SAP 권한). 권한이 있으면 null, 아니면 사유.</summary>
        string CheckQaBadge(string badge);

        /// <summary>QA 판정 저장 + ERP 전송. 실패하면 사유, 성공이면 null.</summary>
        string SaveVerdict(string batchNo, string verdict, string remark, string qaBadge, DateTime judgedAt);
    }
}
