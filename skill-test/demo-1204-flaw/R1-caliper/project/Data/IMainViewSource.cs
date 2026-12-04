using System;
using System.Collections.Generic;

namespace CaliperMES.Data
{
    /// <summary>
    /// 화면이 읽는 데이터와 막힘 판단. 실제 연결은 이 인터페이스를 구현해 넣는다.
    ///   MES : GET /wo?line=CAL-2&amp;date=  (작업지시·BOM),  POST /wo/{id}/result  (마감 실적, 실패 시 재시도 3회 후 미전송)
    ///   PLC : OP10 압입기 · OP20 체결기 · OP30 누설 시험기가 공정 결과(측정값)를 자동으로 보낸다. 주소는 구현 쪽 상수.
    /// </summary>
    internal interface IMainViewSource
    {
        // 작업지시
        WorkOrderInfo CurrentOrder { get; }                 // 진행 중 지시. 없으면 null
        IList<WorkOrderInfo> TodayOrders();                  // 오늘 이 라인의 지시 5~8건
        IList<BomItem> Bom(string orderNo);
        DayCounts Counts();
        IList<string[]> TransmissionHistory();               // 시각, 작업지시, 결과, 시도, 상태 단어
        Gate StartGate(WorkOrderInfo order);                 // 다른 지시가 진행 중이면 막음
        IList<string[]> LotUsage();                          // 자재, LOT, 사용(개) — 마감 실적 POST에 들어가는 내역
        Gate CloseGate();                                  // 열린 박스·미처리 불량
        DateTime ToolCalibratedOn { get; }                   // 설비 정보: 체결 공구 교정일

        // 자재
        Gate MaterialGate();                                 // 작업 시작(점검) 상태인지
        IList<LotState> LoadedLots();                        // BOM 순서 4종
        IList<LotEvent> LotHistory();
        LotEvent TryLoadLot(string code);                    // 품번·유효기간·선입선출 검사 후 결과

        // 조립 · 누설 · 포장
        Gate AssemblyGate();                                 // BOM 4종 투입·잔량 > 0
        IList<AssemblyRow> RecentAssembly();                 // 최근 20개
        Gate LeakGate(string serial);                        // 그 시리얼의 OP10·OP20 OK 여부
        IList<LeakRow> RecentLeaks();
        Gate PackGate(string serial);                        // OP30 OK 여부
        PackBox CurrentBox { get; }
        int ClosedBoxes { get; }

        // 불량
        IList<DefectRow> PendingDefects();
        IList<DefectRow> DefectHistory();

        // 설비
        IList<EquipmentRow> Equipment();
        IList<AlarmRow> Alarms();

        // 이력 조회
        IList<SerialSummary> SearchSerials(string key, DateTime from, DateTime to);
        IList<string[]> SerialSteps(string serial);          // 공정, 시각, 결과 요약
        IList<string[]> SerialLots(string serial);           // 자재, LOT
        IList<string[]> SerialDefects(string serial);        // 시각, 유형, 처분
        string[] SerialInfo(string serial);                  // 작업지시, 박스, 최종 상태
        IList<string> SerialsOfLot(string lot);              // LOT 역조회
    }
}
