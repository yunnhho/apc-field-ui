using System;
using System.Collections.Generic;

namespace ShipPalletCheck.Data
{
    /// <summary>
    /// 화면이 읽는 값과 일으키는 동작. 실제 연결은 이 인터페이스를 구현해 넣는다.
    ///  - ERP 출하 지시 조회 RFC ZSD_SHIP_ORDER_R (입력 출하 지시 → KUNNR/NAME1/DOCK/DUE_TIME/품목 표): Scan("SO-...")
    ///  - ERP 출하 실적 RFC ZSD_SHIP_RESULT_S (출하 지시, 팔레트별 박스 목록, 작업자, 반장, 마감 일시): CloseShipment, Resend
    ///  - 팔레트 저울 RS-232 (1초마다 중량 송신): ReadScale
    ///  - 라벨 프린터: ClosePallet / ReprintLabel
    /// </summary>
    internal interface IMainViewSource
    {
        DateTime Now { get; }

        /// <summary>진행 중인 출하 지시(없으면 null). 품목별 스캔 박스 수가 들어 있다.</summary>
        ShipOrder GetOrder();
        /// <summary>현재 적재 중인 팔레트(없으면 null).</summary>
        PalletInfo GetOpenPallet();
        /// <summary>이 출하 지시의 팔레트 전부(마감한 것 + 열린 것, 오래된 순).</summary>
        IList<PalletInfo> GetPallets();
        /// <summary>마지막 스캔 결과(없으면 null).</summary>
        ScanResult GetLastScan();
        /// <summary>최근 스캔 기록(새것이 앞).</summary>
        IList<ScanLogRow> GetScanLog();

        /// <summary>출하 지시(SO-)·팔레트(PL-)·박스(BX-) 바코드를 처리한다. 거부 이유는 Message.</summary>
        ScanResult Scan(string code);
        ScaleReading ReadScale();

        /// <summary>팔레트 마감 + 라벨 발행. Ok=false = 마감은 됐지만 프린터 오류(라벨 재발행 필요).</summary>
        ActionResult ClosePallet(string workerBadge);
        ActionResult ReprintLabel();

        ShipCloseInfo GetShipCloseInfo();
        /// <summary>출하 마감 + ERP 전송(실패 시 3회 재시도 후 미전송으로 남김). foremanBadge는 부분 출하일 때만.</summary>
        ActionResult CloseShipment(string workerBadge, string foremanBadge);

        IList<string> GetCustomerNames();
        IList<ShipHistoryRow> QueryHistory(DateTime from, DateTime to, string customerName);
        IList<PalletHistoryRow> GetHistoryPallets(string orderNo);
        ActionResult Resend(string orderNo);
    }
}
