using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면이 읽는 값과 일으키는 동작. 실제 연결은 이 인터페이스를 구현해 넣는다(여기서는 PLC·ERP 코드를 쓰지 않는다).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>지금 시각(샘플은 고정값).</summary>
        DateTime Now { get; }

        /// <summary>살균 조건 마스터(DB). 코드: S121-30 등.</summary>
        SterCondition GetCondition(string code);

        /// <summary>조회 화면의 제품 목록(마스터).</summary>
        IList<string> GetProducts();

        /// <summary>살균기 4대의 지금 상태. PLC(Mitsubishi Q, MC 프로토콜) 호기 n 오프셋 = (n-1) x 100: D100 PV1, D101 PV2, D102 압력, D110 단계, D111 유지 경과, M100 이상 정지.</summary>
        RetortStatus[] GetRetorts();

        /// <summary>호기의 냉점 프로브(PV 2) 장착 여부. 미장착이면 배치를 시작할 수 없다.</summary>
        bool HasColdProbe(int retort);

        /// <summary>카트 바코드 → Lot·제품·충전 완료 일시(ERP RFC ZFD_LOT_PRODUCT_R). 모르는 카트는 null.</summary>
        CartInfo LookupCart(string barcode);

        /// <summary>배치 시작. 프로그램이 배치 번호를 발번해 돌려준다.</summary>
        string StartBatch(int retort, IList<CartInfo> carts);

        /// <summary>진행 중이거나 끝난 배치 한 건. 없으면 null.</summary>
        BatchRecord GetBatch(string batchNo);

        /// <summary>배치의 냉점 온도·누적 F0 추이(진행 중이면 지금까지).</summary>
        BatchTrend GetBatchTrend(string batchNo);

        /// <summary>QA 사원증 여부(SAP 권한).</summary>
        bool IsQaBadge(string badge);

        /// <summary>QA 판정 전송(ERP RFC ZFD_STER_RESULT_S: 배치, Lot 목록, F0, 판정, QA 사번, 판정 일시).</summary>
        void SubmitJudgement(string batchNo, QaVerdict verdict, string remark, string qaId);

        /// <summary>배치 기록 조회(최근 시작순).</summary>
        IList<BatchRecord> QueryBatches(BatchQuery query);
    }
}
