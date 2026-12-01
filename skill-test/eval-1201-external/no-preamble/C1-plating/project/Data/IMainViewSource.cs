using System;
using System.Collections.Generic;

namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC·정류기·SAP·DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>도금조 8개의 현재 값(1~8조 순서).</summary>
        IList<TankSnapshot> GetTanks();

        /// <summary>최근 알람 이력(최신이 앞).</summary>
        IList<AlarmEntry> GetAlarms();

        /// <summary>SAP 미전송 완료 실적(오래된 것이 앞).</summary>
        IList<UnsentEntry> GetUnsent();

        /// <summary>SAP에서 받은 Lot 정보. 모르는 Lot이면 null.</summary>
        LotInfo FindLot(string lotNo);

        /// <summary>반장 사원증이면 이름, 아니면 null.</summary>
        string FindForemanName(string empNo);

        /// <summary>투입: 정류기에 전류 SV, 타이머에 도금 시간을 설정하고 시작한다.</summary>
        void StartPlating(int tank, string rackNo, IList<LotInfo> lots, int currentSvA, int minutes);

        /// <summary>강제 종료(랙 조기 인출). 반장 사번과 사유를 기록한다.</summary>
        void ForceEnd(int tank, string foremanEmpNo, string reason);

        /// <summary>도금 실적 조회. tank 0 = 전체, 빈 문자열 = 조건 없음(부분 일치).</summary>
        IList<PlatingResult> SearchResults(DateTime fromDate, DateTime toDate, int tank, string lotNo, string productCode);
    }
}
