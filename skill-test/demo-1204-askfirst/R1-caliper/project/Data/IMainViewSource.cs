using System;
using System.Collections.Generic;

namespace CaliperMES.Data
{
    /// <summary>
    /// 화면이 읽는 값과 일으키는 동작. 실제 연결(MES REST, PLC)은 이 인터페이스를 구현해 넣는다.
    /// 연결 지점(주석 참고용): MES 작업지시 GET /wo?line=CAL-2&amp;date=, 실적 POST /wo/{id}/result, OP10·OP20·OP30 결과는 PLC에서 수신.
    /// 스캔 메서드는 거부 사유를 돌려준다(null = 받음). 문자열 배열 행은 표 열 순서대로다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>진행 중 작업지시(없으면 null). 모든 화면 위쪽 띠에 보인다.</summary>
        WorkOrderInfo Current { get; }
        /// <summary>현재 시각(샘플은 고정값 — 교정일 경과 계산 등에 쓴다).</summary>
        DateTime Now { get; }
        /// <summary>작업 시작 점검을 마치고 시작된 상태인가.</summary>
        bool Started { get; }
        /// <summary>작업지시·양품 수량 등이 바뀌면 일어난다(상단 띠 갱신).</summary>
        event EventHandler Changed;

        IList<WorkOrderInfo> WorkOrders();
        IList<BomLine> Bom();
        WorkProgress Progress();

        /// <summary>null이면 가능, 아니면 막은 이유(화면이 글로 보여 준다).</summary>
        string MaterialBlockReason();
        string AssemblyBlockReason();
        string CloseBlockReason();

        // 자재 투입
        string LoadLot(string lotCode);
        void ReplaceLot(string material, string newLot, string reason, string supervisor);
        /// <summary>시각, 자재, LOT, 구분(투입/교체/반납), 잔량(개)</summary>
        string[][] LotEvents();

        // OP10·OP20 조립
        string ScanAssembly(string serial, out AssemblyResult result);
        IList<AssemblyResult> RecentAssembly();
        int HourlyCount();
        IList<EquipmentState> Equipment();
        /// <summary>시각, 공정, 알람 내용, 상태(발생/복귀)</summary>
        string[][] EquipmentAlarms();

        // OP30 누설 시험
        string ScanLeak(string serial, out LeakResult result);
        IList<LeakResult> RecentLeak();

        // 불량·재작업
        /// <summary>시리얼, 공정, NG 항목, 측정값, 발생 시각, 상태(처분 대기 / 재작업 승인 대기)</summary>
        string[][] OpenDefects();
        /// <summary>시각, 시리얼, 공정, 유형, 처분, 승인</summary>
        string[][] DefectHistory();
        void RegisterDefect(string serial, string type, string disposition, string worker);
        void ApproveRework(string serial, string supervisor);

        // 포장
        BoxState CurrentBox();
        string ScanPack(string code);
        /// <summary>박스, 마감 시각, 수량, 작업자</summary>
        string[][] ClosedBoxes();
        void CloseBox(string worker);

        // 작업지시 시작·마감
        DateTime ToolCalibrationDate();
        void StartWork(string workOrderNo, string worker);
        string[][] LotUsage();
        void CloseWorkOrder(string supervisor);
        void ResendResult(string workOrderNo);

        // 제품 이력 조회
        SerialHistory FindSerial(string code);
        /// <summary>시리얼, 작업지시, 박스, 판정</summary>
        string[][] SerialsByLot(string lotCode);
    }
}
