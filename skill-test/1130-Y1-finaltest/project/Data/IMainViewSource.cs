using System.Collections.Generic;

namespace FinalTestYieldMonitor.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(MES·DB·테스터 통신)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>테스터 T01~T06 현재 상태.</summary>
        IList<TesterInfo> GetTesters();

        /// <summary>Lot 결과 이력(최근 순, 진행 중 Lot 포함).</summary>
        IList<LotResult> GetLotResults();

        /// <summary>기준 미달 Lot의 OCAP 진행 상태. 선행 단계는 여기서 오며 화면은 바꾸지 않는다.</summary>
        OcapCase GetOcapCase(string lotId);

        /// <summary>판정 확정(Hold 유지·추가 검사·Release·Scrap)과 사유를 기록한다.</summary>
        void RecordDisposition(string lotId, string decision, string reason);
    }
}
