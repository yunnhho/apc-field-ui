using System;

namespace SmtFeederVerify.Data
{
    /// <summary>
    /// 메인 화면·이력 화면 데이터 자리. 실제 연결은 이 인터페이스를 구현해 넣는다.
    /// MES: REST(JSON) — 피더 리스트·릴 조회·셋업 결과 저장. PLC: Mitsubishi FX5 MC 프로토콜 — 주소는 각 메서드 주석.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 작업자 사원증(EMP-nnnnn).</summary>
        string OperatorId { get; }

        /// <summary>PLC 마운터 운전 중(M210 읽기). 운전 중에는 셋업 스캔 금지.</summary>
        bool IsMounterRunning();

        /// <summary>GET /api/smt/feederlist?wo={작업지시}. 없으면 null.</summary>
        FeederList GetFeederList(string workOrder);

        /// <summary>GET /api/smt/reel?id={릴 바코드}. 조회 실패면 null.</summary>
        ReelInfo GetReel(string reelBarcode);

        /// <summary>진행 중인 셋업(이어서 작업). 없으면 null.</summary>
        SetupSession GetCurrentSession();

        /// <summary>MES 권한 조회: 이 사원증이 반장 권한을 가졌는지(번호 대역으로 가정하지 않는다). 조회 API 주소는 연결 시 정한다.</summary>
        bool IsSupervisor(string badge);

        /// <summary>스캔 한 건을 이력에 남긴다(거부 포함).</summary>
        void AddRecord(SetupRecord record);

        /// <summary>새 작업 지시 스캔 시 생산 시작 허가 OFF(M200 쓰기).</summary>
        void ResetPermit();

        /// <summary>
        /// 셋업 완료: 생산 시작 허가 ON(M200 쓰기) + POST /api/smt/setup-result(3회 재시도, 실패 시 PC 저장).
        /// MES 전송에 성공하면 true, PC 저장만 했으면 false(메인 화면에 미전송 표시).
        /// </summary>
        bool CompleteSetup(string workOrder, string model, SetupRecord[] slotResults, string supervisor);

        /// <summary>이력 조회. workOrder null = 전체, slot 0 = 전체, result null = 전체. 최근 순.</summary>
        SetupRecord[] QueryHistory(DateTime from, DateTime to, string workOrder, int slot, ScanResult? result);

        /// <summary>이력에 있는 작업 지시 목록(조회 조건용).</summary>
        string[] WorkOrders();
    }
}
