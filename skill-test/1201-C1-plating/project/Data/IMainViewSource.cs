using System;
using System.Collections.Generic;
using PlatingLotTracker.Domain;

namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC·정류기·타이머, SAP, DB)은 이 인터페이스를 구현해 넣는다.
    /// 화면은 이 값만 읽고 판정은 PlatingRules가 한다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각(샘플은 고정 시각에서 흐른다).</summary>
        DateTime Now { get; }

        /// <summary>도금조 1~8조 현재 값(번호순 8개).</summary>
        IList<TankSnapshot> GetTanks();

        /// <summary>SAP에서 Lot 정보 조회. 없으면 null.</summary>
        SapLot FindLot(string lotNo);

        /// <summary>최근 알람 이력(최신이 앞).</summary>
        IList<AlarmRecord> GetAlarms();

        /// <summary>SAP 미전송 완료 실적.</summary>
        IList<UnsentRecord> GetUnsent();

        /// <summary>투입 확인: 정류기 SV와 타이머를 plan대로 설정하고 도금을 시작한다.</summary>
        void StartPlating(int tank, string rack, IList<SapLot> lots, ChargeCheck plan);

        /// <summary>완료된 랙을 꺼냈다고 표시한다.</summary>
        void RemoveRack(int tank);

        /// <summary>사원증이 반장이면 이름, 아니면 null.</summary>
        string FindForeman(string badge);

        /// <summary>랙 조기 인출(강제 종료). reason = 설비 이상/품질 이상/기타, detail = 기타 내용.</summary>
        void ForceEnd(int tank, string badge, string reason, string detail);

        /// <summary>도금 실적 조회(시작 시각 최신순).</summary>
        IList<ResultRecord> SearchResults(ResultQuery query);
    }
}
