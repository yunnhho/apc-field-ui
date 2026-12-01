using System;
using System.Collections.Generic;

namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC, SAP, DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각 (화면 판정·남은 시간 계산 기준).</summary>
        DateTime Now { get; }

        /// <summary>1~8조 현재 값.</summary>
        IList<TankInfo> GetTanks();

        /// <summary>SAP Lot 정보. SAP에 없으면 null.</summary>
        LotInfo FindLot(string lotCode);

        /// <summary>그 Lot이 작업 중인 도금조 번호. 없으면 0.</summary>
        int GetLotTank(string lotCode);

        IList<AlarmRecord> GetRecentAlarms();

        IList<UnsentRecord> GetUnsent();

        /// <summary>반장 사원증인지 (강제 종료 권한).</summary>
        bool IsForeman(string badge);

        /// <summary>투입 확인: 정류기 SV·타이머를 설정하고 도금을 시작한다.</summary>
        void StartPlating(int tankNo, string rack, IList<LotInfo> lots);

        /// <summary>강제 종료: 랙 조기 인출을 기록한다. detail은 사유가 "기타"일 때만.</summary>
        void ForceEnd(int tankNo, string foremanBadge, string reason, string detail);

        IList<ResultRow> QueryResults(ResultQuery query);
    }
}
