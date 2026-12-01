using System;
using System.Collections.Generic;

namespace SmtFeederVerify.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(MES REST, PLC)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>작업자 사원증(로그인 자리).</summary>
        string WorkerId { get; }
        string LineName { get; }

        /// <summary>MES 4-1 GET /api/smt/feederlist?wo=… (없으면 null)</summary>
        FeederList GetFeederList(string wo);

        /// <summary>MES 4-2 GET /api/smt/reel?id=… (없으면 null)</summary>
        ReelInfo GetReel(string reelBarcode);

        /// <summary>PLC M210 마운터 운전 중(읽기).</summary>
        bool IsMounterRunning();

        /// <summary>MES 권한 조회: 이 사원증이 반장 권한을 가졌는가.</summary>
        bool HasForemanRole(string empBarcode);

        /// <summary>PLC M200 생산 시작 허가(쓰기).</summary>
        void SetProductionPermit(bool on);

        /// <summary>MES 4-3 POST. 3회 재시도 후에도 실패하면 PC에 저장하고 false.</summary>
        bool SaveSetupResult(SetupResult result);

        /// <summary>이어하던 셋업의 스캔 기록(앱 재시작 복원). 샘플에서는 진행 중인 셋업을 보여 준다.</summary>
        IList<string> GetRestoredScans();

        /// <summary>셋업 이력(거부 스캔 포함).</summary>
        IList<HistoryRecord> GetHistory(DateTime from, DateTime to);
    }
}
