using System.Collections.Generic;

namespace SmtFeederVerify.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(MES·피더 리스트 DB, 릴 정보 서버)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        string ModelName { get; }
        string OperatorName { get; }

        /// <summary>모델 피더 리스트: 슬롯 1~20 전부(미사용 포함), 마운터 앞면 순서.</summary>
        IList<FeederSlotSpec> GetFeederList();

        /// <summary>오늘 셋업 이력(오래된 것부터). 화면이 슬롯 상태를 이어서 복원한다.</summary>
        IList<SetupRecord> GetRecords();

        /// <summary>릴 바코드(RL-부품코드-릴번호-잔량)로 릴 정보를 받는다. 형식이 틀리면 null.</summary>
        ReelInfo FindReel(string reelBarcode);

        void SaveRecord(SetupRecord record);

        /// <summary>반장 확인 후 셋업 완료를 기록한다.</summary>
        void CompleteSetup(string foremanBadge, int okSlots);
    }
}
