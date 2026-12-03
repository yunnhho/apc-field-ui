namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(SAP RFC, S7 PLC)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>포장기 카운터(S7-1200): 운전 DB10.DBX8.0, 속도 DB10.DBW10. 총 펀칭·비전 리젝트(DB10.DBD0/DBD4)는 JobState 시간대 행으로 온다.</summary>
        MachineState ReadMachine();

        /// <summary>SAP 작업 지시 조회 RFC ZPH_PKG_ORDER_R. 없는 지시는 null.</summary>
        OrderInfo FindOrder(string workOrder);

        /// <summary>진행 중인 작업(없으면 null).</summary>
        JobState CurrentJob();

        /// <summary>작업 시작(펀칭 카운터 리셋 포함). 사원증은 작업자.</summary>
        void StartJob(OrderInfo order, string worker);

        /// <summary>수동 불량 입력. 수정 불가라 정정은 같은 유형에 음수 수량 + 사유로 쌓는다. code는 D01·D03·D04.</summary>
        void AddDefect(string code, int quantity, string reason);

        /// <summary>실적 저장 RFC ZPH_PKG_RESULT_S. 실패 시 재시도 3회 후 false(미전송 표시). qa는 불량률 한도 초과일 때만.</summary>
        bool CloseJob(string worker, string qa);
    }
}
