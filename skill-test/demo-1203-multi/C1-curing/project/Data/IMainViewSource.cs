using System;
using System.Collections.Generic;

namespace TireCureOps.Data
{
    /// <summary>
    /// 화면 데이터 자리. 실제 연결(PLC, DB, 시리얼)은 이 인터페이스를 구현해 넣는다.
    /// 읽기 Get..., 화면이 일으키는 동작 Start.../Hold... 로 나눈다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 시각(샘플은 고정값). 숙성 시간·계획 시간축 기준.</summary>
        DateTime Now { get; }

        /// <summary>가류기 16대, 호기 순서(CP-01~CP-16).</summary>
        IList<PressInfo> GetPresses();

        int GetTodayCureCount();

        /// <summary>선택한 가류기의 최근 값(과거 → 현재, 마지막 = 현재값). 값이 없으면 빈 배열.</summary>
        double[] GetTrend(int pressNo, bool temperature);

        /// <summary>금형 교체 계획, 시작 시각 순.</summary>
        IList<PlanItem> GetMoldPlan();

        string[] GetHoldReasons();

        /// <summary>그린타이어 생산 시각(숙성 시간의 시작). 기록이 없으면 false.</summary>
        bool TryGetProducedAt(string tireBarcode, out DateTime producedAt);

        /// <summary>투입 이력, 최근이 앞.</summary>
        IList<LoadRecord> GetLoadHistory();

        void AddLoadRecord(LoadRecord record);

        /// <summary>L·R 투입을 마친 가류기를 가류 시작 상태로 바꾼다.</summary>
        void StartCure(int pressNo, string tireL, string tireR);

        void StartMoldChange(int pressNo, string moldBarcode, string badgeNo);

        void HoldFault(int pressNo, string reason, string chiefBadgeNo);
    }
}
