using System;
using System.Collections.Generic;

namespace SpotWeldMonitor.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC, DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>WR-01 ~ WR-06 순서의 셀 현재 값.</summary>
        IList<CellInfo> GetCells();

        /// <summary>오늘 가동률(%).</summary>
        double GetAvailabilityPct();

        /// <summary>오늘 알람·이력, 최신이 앞.</summary>
        IList<AlarmRecord> GetTodayAlarms();

        /// <summary>팁 교체 등록: 그 셀의 팁 사용 타점을 0으로 되돌린다. 가동 중인 셀은 거부(false).</summary>
        bool RegisterTipChange(string cellId, string badge, DateTime at);
    }
}
