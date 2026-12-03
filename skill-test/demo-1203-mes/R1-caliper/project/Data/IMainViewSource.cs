using System;
using System.Collections.Generic;

namespace CaliperMES.Data
{
    /// <summary>
    /// 화면이 읽는 값과 스캔 때 묻는 규칙. 실제 연결은 이 인터페이스를 구현해 넣는다.
    ///   MES(REST):  GET /wo?line=CAL-2&amp;date=   작업지시 조회   /   POST /wo/{id}/result   실적 전송
    ///   PLC / 시험기: 압입력·깊이(OP10), 토크·각도(OP20), 누설량·시험 압력(OP30)
    /// Check... 메서드는 "막는 이유"를 돌려준다(null = 통과).
    /// </summary>
    internal interface IMainViewSource
    {
        DateTime Now();

        /// <summary>진행 중인 작업지시(없으면 null). 현장 PC는 한 번에 하나만 진행한다.</summary>
        WorkOrderRow CurrentOrder();
        IList<WorkOrderRow> TodayOrders();
        /// <summary>BOM 4종과 현재 투입 LOT·잔량(진행 중 지시 기준).</summary>
        IList<BomLine> Bom();
        OrderProgress Progress();
        /// <summary>사번 → 작업자 이름(모르면 ""). 화면은 "이름 (EMP-xxxxx)"로 보인다.</summary>
        string WorkerName(string badge);
        /// <summary>MES가 LOT 라벨 정보로 주는 유효기간 날짜(모르면 null).</summary>
        DateTime? LotExpiryDate(string lot);
        /// <summary>진행 중 작업지시에 투입된 LOT 전부(이전 LOT 포함)와 LOT별 사용 수량.</summary>
        IList<LotUsageRow> LotUsage();
        /// <summary>설비 정보에서 읽어 온 체결 공구 교정일.</summary>
        DateTime ToolCalibrationDate();

        /// <summary>최근 순.</summary>
        IList<MaterialEvent> MaterialLog();
        IList<AssemblyRecord> AssemblyHistory();
        IList<LeakRecord> LeakHistory();
        IList<DefectRecord> Defects();
        BoxState CurrentBox();
        /// <summary>오늘 마감 박스: 박스 번호, 수량, 마감 시각 (최근 순).</summary>
        IList<string[]> ClosedBoxes();

        /// <summary>조립을 막는 이유(자재 미투입·잔량 0). null = 조립 가능.</summary>
        string AssemblyBlockReason();
        string CheckMaterialScan(string code);
        string CheckAssemblyScan(string serial);
        string CheckLeakScan(string serial);
        string CheckPackScan(string serial);

        AssemblyRecord ReadAssembly(string serial);
        LeakRecord ReadLeak(string serial);

        /// <summary>제품 이력 조회. kind = "제품 시리얼" / "박스 번호" / "자재 LOT". 행: 시리얼, 시각, 박스, 판정.</summary>
        IList<string[]> SearchSerials(string kind, string key, DateTime from, DateTime to);
        SerialDetail GetSerial(string serial);
        /// <summary>자재 LOT 역조회. 행: 시리얼, 시각, 판정.</summary>
        IList<string[]> SerialsByLot(string lot);
    }
}
