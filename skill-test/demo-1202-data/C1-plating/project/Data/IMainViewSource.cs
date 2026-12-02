using System;
using System.Collections.Generic;

namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC, SAP, DB)은 이 인터페이스를 구현해 넣는다.
    /// 읽기(Get...)는 화면이 다시 읽을 때마다 현재 값을 돌려주고, 동작(Start, ForceEnd, Resend)은 처리 후 다시 읽으면 반영돼 있어야 한다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>판정 기준 시각(화면의 "지금"). 실제 구현은 DateTime.Now.</summary>
        DateTime Now { get; }

        CommState GetComm();

        /// <summary>도금조 1~8조 (항상 8개, 번호순).</summary>
        IList<TankInfo> GetTanks();

        /// <summary>최근 알람 이력(최신순).</summary>
        IList<AlarmRecord> GetAlarms();

        UnsentSummary GetUnsent();

        /// <summary>SAP에서 Lot 정보를 받는다. SAP에 없는 Lot이면 null. SAP 통신이 끊겼으면 먼저 GetComm().SapOnline으로 막는다.</summary>
        LotInfo FindLot(string lotNo);

        /// <summary>Lot이 지금 작업 중인 도금조 번호, 없으면 0.</summary>
        int FindRunningTank(string lotNo);

        /// <summary>반장 사원증인지(권한 확인).</summary>
        bool IsForeman(string badge);

        /// <summary>정류기·타이머에 도금 조건을 설정하고 도금을 시작한다.</summary>
        void StartPlating(int tankNo, string rack, IList<LotInfo> lots);

        /// <summary>랙 조기 인출(강제 종료). reason = 설비 이상/품질 이상/기타, detail = 기타 내용.</summary>
        void ForceEnd(int tankNo, string foremanBadge, string reason, string detail);

        /// <summary>미전송 건을 SAP로 다시 보낸다. 성공하면 true.</summary>
        bool Resend(string lotNo);

        IList<HistoryRow> SearchHistory(HistoryQuery query);
    }
}
