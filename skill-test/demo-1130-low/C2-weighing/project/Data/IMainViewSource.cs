using System.Collections.Generic;

namespace RubberWeighing.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(저울 시리얼, DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        string RecipeName { get; }
        string BatchNo { get; }
        IList<Material> Materials { get; }

        /// <summary>지금 계량할 원료 순번(0부터). Materials.Count이면 배치 완료.</summary>
        int CurrentIndex { get; }

        /// <summary>확정된 원료의 결과. 아직이면 null.</summary>
        WeighingResult GetResult(int index);

        /// <summary>현재 원료에서 이미 스캔 통과한 LOT. 아직이면 null.</summary>
        string CurrentLot { get; }

        /// <summary>스캔 통과한 LOT 기록(null = 스캔 무효화).</summary>
        void SetLot(string lot);

        /// <summary>저울 현재값(kg).</summary>
        decimal ReadScale();

        /// <summary>현재 원료의 계량을 확정하고 다음 원료로 넘어간다.</summary>
        void Confirm(decimal actual, string lot, string badge);
    }
}
