using System;
using System.Collections.Generic;

namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다(화면은 PLC·SAP를 직접 알지 못한다).
    /// Modbus TCP: 조 n의 Unit ID = n. 전류 SV 40001(A), 전류 PV 30001(0.1 A), 전압 PV 30003(0.01 V),
    ///             타이머 SV 40011~12(초), 타이머 PV 30011~12(초), 타이머 완료 10001(bit), 도금액 온도 PV 30021(0.1 ℃).
    /// SAP RFC: ZPCB_LOT_INFO_R(입력 Lot No.), ZPCB_PLATING_RESULT_S(완료 시 1회, 실패 시 재시도 3회 후 미전송 목록).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>도금조 1~8조의 현재 값(1초 주기로 다시 읽는다).</summary>
        IList<TankInfo> GetTanks();

        /// <summary>도금 조건 마스터(품질팀 관리). 없는 사양은 null.</summary>
        PlatingSpec GetSpec(string cuSpec);

        /// <summary>SAP Lot 조회. 찾지 못하면 null.</summary>
        LotInfo FindLot(string lotNo);

        /// <summary>그 Lot을 지금 작업 중인 도금조 번호. 없으면 0.</summary>
        int FindRunningTank(string lotNo);

        /// <summary>작업 시작: 시작 시각 기록 + 정류기 전류 SV·타이머 SV 쓰기.</summary>
        void StartPlating(int tankNo, string rack, IList<LotInfo> lots, int currentSv, int timerSeconds, string operatorEmpNo);

        /// <summary>랙 꺼냄 확인(과도금 경고 해제 + 실적 SAP 전송).</summary>
        void CompleteRack(int tankNo);

        /// <summary>SAP 권한 조회: 이 사번이 반장 권한(강제 종료 승인)을 가졌는가.</summary>
        bool HasForemanAuthority(string empNo);

        /// <summary>작업 중 강제 종료(랙 조기 인출). 사유와 반장 사번을 남긴다.</summary>
        void ForceStop(int tankNo, string foremanEmpNo, string reason);

        /// <summary>알람 이력(최근 것부터). 발생·해제 시각, 조, 항목, 최대 편차를 저장해 둔 것.</summary>
        IList<AlarmRecord> GetAlarms();

        /// <summary>SAP 미전송 실적 건수와 안내 문구.</summary>
        int UnsentCount { get; }
        string UnsentDetail { get; }

        /// <summary>도금 실적 조회. tankNo 0 = 전체, lotNo·matnr 빈 값 = 조건 없음(부분 일치).</summary>
        IList<PlatingRecord> QueryRecords(DateTime from, DateTime to, int tankNo, string lotNo, string matnr);
    }
}
