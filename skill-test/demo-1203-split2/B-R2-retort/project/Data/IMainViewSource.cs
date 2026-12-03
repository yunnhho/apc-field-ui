using System;
using System.Collections.Generic;

namespace RetortBatchRecorder.Data
{
    /// <summary>
    /// 화면 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// PLC: Mitsubishi Q, MC 프로토콜. 호기 n의 오프셋 = (n-1) x 100
    ///   D100 온도 PV1(0.1 ℃) · D101 온도 PV2 냉점(0.1 ℃, F0 계산) · D102 압력(0.01 kgf/cm²) · D110 공정 단계(0~4)
    ///   D111 유지 경과(초) · D112 회전 속도(rpm) · M100 이상 정지(bit)
    /// ERP(SAP RFC): ZFD_LOT_PRODUCT_R(입력 생산 Lot → MATNR/MAKTX/FILL_END/QTY/STER_CODE), ZFD_STER_RESULT_S(판정 결과 전송).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각(충전 후 경과 분 계산).</summary>
        DateTime Now { get; }

        /// <summary>살균기 1~4호기 현재 상태.</summary>
        IList<MachineState> GetMachines();

        /// <summary>카트 바코드 → 카트·Lot·제품 정보. 모르는 카트는 null.</summary>
        CartInfo FindCart(string cartCode);

        /// <summary>스캔해 둔 채 아직 시작하지 않은 카트(화면을 다시 열었을 때 이어서 보이는 목록).</summary>
        IList<string> GetStagedCartCodes();

        /// <summary>배치 시작: 배치 번호를 발번해 돌려준다. 카트·살균 조건 검증은 화면이 이미 했다.</summary>
        string StartBatch(int machineNo, IList<string> cartCodes);

        /// <summary>완료 배치 중 QA 판정 대상(호기별 최근 완료 배치).</summary>
        BatchRecord GetBatchForJudgement(int machineNo);

        /// <summary>사원증이 QA 권한(SAP 권한)인지.</summary>
        bool IsQaEmployee(string empCode);

        /// <summary>QA 판정 저장 + ERP 전송. 성공 시 true.</summary>
        bool SaveJudgement(string batchNo, Judgement judgement, string qaEmp, string remark);

        /// <summary>배치 기록 조회(machineNo 0 = 전체, productCode null = 전체, judgement null = 전체).</summary>
        IList<BatchRecord> QueryBatches(DateTime from, DateTime to, int machineNo, string productCode, Judgement? judgement);

        /// <summary>선택 배치의 온도·F0 그래프 데이터.</summary>
        BatchSeries GetSeries(BatchRecord batch);

        /// <summary>제품 목록(조회 조건용): 코드 = 이름.</summary>
        IList<KeyValuePair<string, string>> GetProducts();
    }
}
