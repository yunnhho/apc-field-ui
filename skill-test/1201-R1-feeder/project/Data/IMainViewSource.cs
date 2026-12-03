using System;
using System.Collections.Generic;

namespace SmtFeederVerify.Data
{
    /// <summary>
    /// 화면 뒤의 데이터 자리. 실제 연결(MES REST, PLC MC 프로토콜)은 이 인터페이스를 구현해 넣는다.
    /// 화면은 여기서 값만 받고, 판정은 ReelJudge가 한다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>PC에 남은 진행 중 셋업. 없으면 null(작업 지시 스캔부터).</summary>
        SetupSession LoadSession();

        /// <summary>진행 상태를 PC에 저장한다(재시작 대비).</summary>
        void SaveSession(SetupSession session);

        /// <summary>GET /api/smt/feederlist?wo={작업지시}. 조회 실패면 null.</summary>
        FeederList GetFeederList(string workOrder);

        /// <summary>GET /api/smt/reel?id={릴 바코드}. 조회 실패면 null.</summary>
        ReelInfo GetReel(string reelBarcode);

        /// <summary>마운터 운전 중 (PLC M210, 읽기).</summary>
        bool IsMounterRunning();

        /// <summary>생산 시작 허가 (PLC M200, 쓰기). 셋업 완료 ON, 새 작업 지시 스캔 시 OFF.</summary>
        void SetProductionPermit(bool on);

        /// <summary>사원증이 반장 권한을 가졌는지 MES 권한 조회로 확인한다. 조회 실패는 false(완료 불가).</summary>
        bool IsSupervisor(string badge);

        /// <summary>스캔 기록(거부 포함)을 이력에 남긴다.</summary>
        void AddScanRecord(ScanRecord record);

        /// <summary>POST /api/smt/setup-result. 실패하면 3회 재시도, 그래도 실패면 PC에 저장하고 false.</summary>
        bool SaveSetupResult(SetupResult result);

        /// <summary>MES에 아직 못 보낸(PC에 저장된) 셋업 결과의 작업 지시.</summary>
        IList<string> GetUnsentWorkOrders();

        IList<string> GetHistoryWorkOrders();

        /// <summary>최신이 앞.</summary>
        IList<ScanRecord> QueryHistory(HistoryQuery query);
    }
}
