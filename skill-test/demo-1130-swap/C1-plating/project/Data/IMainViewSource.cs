using System;
using System.Collections.Generic;

namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 화면이 읽는 값과 일으키는 동작. 실제 연결(PLC·정류기·타이머, SAP, DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        DateTime Now { get; }

        /// <summary>도금조 1~8조 현재 값(1조부터 8개).</summary>
        IList<TankState> GetTanks();

        /// <summary>Lot 바코드로 SAP 정보 조회. SAP에 없으면 null.</summary>
        LotInfo FindLot(string lotNo);

        /// <summary>최근 알람 이력(최신이 위).</summary>
        IList<AlarmRecord> GetAlarms();

        /// <summary>SAP 미전송 건.</summary>
        IList<UnsentRecord> GetUnsent();

        /// <summary>투입 확인: 정류기 전류 SV·타이머를 설정하고 도금을 시작한다.</summary>
        void StartPlating(int tankNo, string rack, LotInfo[] lots);

        /// <summary>사원증이 반장인지(권한 확인).</summary>
        bool IsForeman(string badge);

        /// <summary>강제 종료(랙 조기 인출) 기록과 정류기 정지.</summary>
        void ForceStop(int tankNo, string badge, string reason, string note);

        /// <summary>인출 확인: 완료된 랙을 꺼냈음을 기록하고 그 조를 대기로 돌린다.</summary>
        void ConfirmRackOut(int tankNo);

        IList<ResultRow> SearchResults(ResultQuery query);
    }
}
