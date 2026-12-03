using System;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면이 읽는 데이터와 일으키는 동작. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// PLC (Mitsubishi Q, MC 프로토콜): 호기 n의 오프셋 = (n-1) x 100.
    ///   온도 PV 1 D100(0.1 ℃, 기준 온도계), 온도 PV 2 D101(0.1 ℃, 냉점 프로브 = F0 계산값), 압력 PV D102(0.01 kgf/cm²),
    ///   공정 단계 D110(0~4), 유지 경과 D111(초), 회전 속도 D112(rpm), 이상 정지 M100(bit).
    /// ERP (SAP RFC): ZFD_LOT_PRODUCT_R(입력 생산 Lot → MATNR/MAKTX/FILL_END/QTY/STER_CODE), ZFD_STER_RESULT_S(판정 전송).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각. 실제 구현은 DateTime.Now.</summary>
        DateTime Now();

        /// <summary>살균 조건 마스터 한 줄. 없는 코드면 null.</summary>
        SterCondition GetCondition(string code);

        /// <summary>살균기 4대의 현재 상태(호기 1~4 순서).</summary>
        RetortState[] GetRetorts();

        /// <summary>카트 바코드로 Lot·제품·충전 완료 시각·사용 여부 조회(ERP RFC). 등록 안 된 카트면 null.</summary>
        CartInfo LookupCart(string cart);

        /// <summary>그 살균기에 이미 스캔해 둔(배치 시작 전) 카트 바코드. 프로그램을 다시 켜도 이어서 쓰게 데이터 쪽이 보관한다.</summary>
        string[] GetPendingCarts(int retort);

        /// <summary>배치 시작: 배치 번호를 발번하고 카트를 묶어 그 살균기를 승온 단계로 넘긴다. 발번한 배치 번호를 돌려준다.</summary>
        string StartBatch(int retort, string[] carts);

        /// <summary>최근 이벤트(진행 중 포함), 시작 시각 최신순. 알람은 화면 표시 + 부저 대상.</summary>
        RetortEvent[] GetRecentEvents();

        /// <summary>그 살균기가 완료 상태이고 QA 판정 전인 배치. 없으면 null.</summary>
        BatchRecord GetPendingBatch(int retort);

        /// <summary>사원증이 QA 권한(SAP 권한)인지.</summary>
        bool IsQaBadge(string badge);

        /// <summary>QA 판정 저장과 ERP 전송(ZFD_STER_RESULT_S). verdict: 출고 가능 / 보류 / 폐기.</summary>
        void SubmitJudgement(string batchNo, string verdict, string remark, string qaBadge, DateTime decidedAt);

        /// <summary>배치 기록 조회(시작 시각 최신순). 기록은 수정할 수 없다.</summary>
        BatchRecord[] SearchBatches(HistoryFilter filter);

        /// <summary>조회 조건의 제품 목록.</summary>
        string[] GetProductNames();
    }
}
