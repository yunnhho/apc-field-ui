using System;
using System.Collections.Generic;

namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 메인 화면·조회 화면·강제 종료 dialog가 읽고 일으키는 것. 실제 연결(PLC, 정류기, SAP, DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각(남은 시간·과도금 계산 기준).</summary>
        DateTime Now { get; }

        /// <summary>도금조 8개(1~8조 순서)의 현재 상태.</summary>
        IList<TankInfo> GetTanks();

        /// <summary>최근 알람 이력(최신 먼저).</summary>
        IList<AlarmEntry> GetRecentAlarms();

        /// <summary>SAP 미전송 완료 실적.</summary>
        IList<UnsentEntry> GetUnsent();

        /// <summary>SAP에서 Lot 정보를 받는다. 없으면 null.</summary>
        LotInfo FindLot(string lotCode);

        /// <summary>Lot이 작업 중(랙 인출 전)인 조 번호. 없으면 0.</summary>
        int FindTankOfLot(string lotCode);

        /// <summary>랙을 도금조에 투입: 전류 SV·타이머를 설정하고 도금을 시작한다.</summary>
        void StartPlating(int tankNumber, string rackCode, IList<LotInfo> lots);

        /// <summary>사원증이 반장 것인가.</summary>
        bool IsForeman(string badgeCode);

        /// <summary>랙 조기 인출(강제 종료)을 기록하고 도금을 멈춘다.</summary>
        void ForceStop(int tankNumber, string badgeCode, string reason, string detail);

        /// <summary>도금 실적 조회. tankNumber 0 = 전체, 빈 문자열 = 조건 없음.</summary>
        IList<PlatingRecord> SearchRecords(DateTime from, DateTime to, int tankNumber, string lotNo, string productCode);
    }
}
