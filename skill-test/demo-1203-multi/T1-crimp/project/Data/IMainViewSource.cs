using System;
using System.Collections.Generic;

namespace CrimpCellOps.Data
{
    /// <summary>
    /// 화면 데이터 자리. 실제 연결(PLC, DB, 스캐너 서버)은 이 인터페이스를 구현해 넣는다.
    /// 판정(규칙)은 CrimpRules가 하고, 여기는 값을 주고받기만 한다.
    /// </summary>
    internal interface IMainViewSource
    {
        // ---- 작업 시작 ----
        /// <summary>작업 지시 번호로 지시 정보를 찾는다. 없으면 null.</summary>
        WorkOrder FindOrder(string orderNo);

        /// <summary>어플리케이터 누적 타수. 모르는 번호면 -1.</summary>
        int GetApplicatorHits(string applicatorId);

        /// <summary>진행 중 지시. 없으면 null.</summary>
        WorkSnapshot GetCurrent();

        void StartWork(WorkOrder order, string operatorId);

        // ---- 생산 진행 ----
        /// <summary>압착 높이 측정값(오래된 것 → 최근 순).</summary>
        IList<HeightReading> GetRecentHeights();

        /// <summary>시간대별 실적(오래된 시간대 → 현재).</summary>
        IList<HourlyRow> GetHourly();

        /// <summary>C/H 연속 NG 뒤 불량 등록이 아직 없으면 true(작업 종료 전 등록 필요).</summary>
        bool DefectRegistrationRequired { get; }

        void RegisterDefect(string defectType, int quantity, string operatorId);

        /// <summary>작업 종료. foremanId는 불량률 한도 초과일 때만 넘긴다(아니면 null).</summary>
        void EndWork(string operatorId, string foremanId);

        // ---- 이력 조회 ----
        IList<string> GetProducts();

        /// <summary>기간(양끝 포함)·제품(null = 전체)으로 지난 작업 지시, 최근 시작 순.</summary>
        IList<HistoryRow> SearchHistory(DateTime fromDate, DateTime toDate, string product);
    }
}
