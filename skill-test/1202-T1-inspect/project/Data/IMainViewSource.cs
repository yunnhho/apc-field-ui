using System.Collections.Generic;

namespace DiscFinalCheck.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(검사기 PLC, DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>오늘 검사 이력, 최신이 앞.</summary>
        IList<DiscMeasurement> GetTodayHistory();

        /// <summary>오늘 검사 수(OK + NG).</summary>
        int GetTodayInspected();

        /// <summary>오늘 NG 수.</summary>
        int GetTodayNg();

        /// <summary>NG가 났는데 아직 처리 등록이 안 된 디스크(없으면 null).</summary>
        DiscMeasurement GetPendingNg();

        /// <summary>같은 시리얼이 폐기 등록돼 있는가.</summary>
        bool IsScrapped(string serial);

        /// <summary>검사기에서 측정한다(스캔 한 건마다). 이력·집계에도 반영한다.</summary>
        DiscMeasurement Measure(string serial);

        /// <summary>NG 처리 등록. disposition = 재가공 / 폐기 / 재검사.</summary>
        void RegisterDisposition(string serial, string disposition, string chiefBadge);
    }
}
