using System;
using System.Collections.Generic;

namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(SAP RFC, S7-1200 PLC)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>진행 중인 작업(프로그램을 다시 켰을 때 이어서). 없으면 null.</summary>
        WorkSession CurrentSession();

        /// <summary>SAP ZPH_PKG_ORDER_R(입력: 작업 지시). 없는 지시는 null.</summary>
        WorkOrder FindOrder(string orderNo);

        /// <summary>작업 시작: 포장기 카운터 리셋(DB10.DBD0) + 시작 시각 기록.</summary>
        WorkSession StartWork(WorkOrder order, string workerId);

        /// <summary>교대: 작업자만 바꾼다(변경 이력은 데이터 쪽이 남긴다).</summary>
        WorkSession ChangeWorker(string workerId);

        /// <summary>포장기 카운터 + 시간대별 집계.</summary>
        ProductionSnapshot ReadProduction();

        /// <summary>수동 불량 입력(D01·D03·D04). 음수 = 정정, 이때 reason 필수. 기록은 지우지 않고 쌓는다(GMP).</summary>
        void AddDefect(string code, int quantity, string reason);

        /// <summary>정지 사유 기록(전자 서명). stopStart로 정지를 찾는다. 이미 사유가 있으면 거부(수정 불가, GMP).</summary>
        void AddStopReason(DateTime stopStart, string reason, string detail, string signerId);

        /// <summary>SAP 실적 저장 ZPH_PKG_RESULT_S. 실패 시 재시도 3회 후 false(미전송). 성공하면 현재 작업을 끝낸다.</summary>
        bool SubmitResult(ClosingRecord record);
    }
}
