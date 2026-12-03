namespace BlisterPackOutput.Data
{
    /// <summary>
    /// 메인 화면 데이터. 실제 연결은 이 인터페이스를 구현해 넣는다(PLC S7 통신, SAP RFC).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>SAP ZPH_PKG_ORDER_R(입력: 작업 지시). 없는 지시는 null.</summary>
        OrderInfo FindOrder(string workOrder);

        /// <summary>진행 중인 작업. 없으면 null.</summary>
        JobInfo GetJob();

        /// <summary>작업 시작: 포장기 카운터 리셋(DB10.DBD0) + 시작 일시 기록.</summary>
        JobInfo StartJob(OrderInfo order, string operatorId);

        /// <summary>포장기 카운터(총 펀칭·비전 리젝트·운전·속도).</summary>
        CounterInfo GetCounter();

        /// <summary>시간대별 실적(1시간 단위, 첫 시간대는 시작 시각부터). 작업 없으면 빈 배열.</summary>
        SlotInfo[] GetSlots();

        /// <summary>불량 유형별 누계(D01~D04).</summary>
        DefectCount[] GetDefects();

        /// <summary>수동 불량 입력. 음수는 정정(사유·반장 사원증 스캔 = 전자 서명은 화면이 막는다, approverId). 기록은 수정·삭제하지 않는다(GMP).</summary>
        void AddManualDefect(string code, int qty, string reason, string approverId);

        /// <summary>SAP ZPH_PKG_RESULT_S 호출(재시도 3회). 끝내 실패하면 false(미전송 표시).</summary>
        bool CloseJob(string operatorId, string qaId);
    }
}
