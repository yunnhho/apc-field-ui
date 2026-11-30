using System.Collections.Generic;

namespace RubberWeighing.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(저울 시리얼, DB)은 이 인터페이스를 구현해 넣는다.
    /// 화면은 읽기(Recipe·Batch·진행·저울값)와 두 동작(LOT 스캔 등록, 계량 확정)만 부른다.
    /// </summary>
    internal interface IMainViewSource
    {
        string RecipeName { get; }
        string BatchNo { get; }
        IList<MaterialLine> Materials { get; }

        /// <summary>지금 계량할 원료 순번(0부터). Materials.Count면 배치 완료.</summary>
        int CurrentIndex { get; }

        /// <summary>현재 원료로 스캔·승인된 LOT. 스캔 전이면 null.</summary>
        string CurrentLot { get; }

        /// <summary>순번 index 원료의 확정 실측. 아직이면 null.</summary>
        decimal? GetActual(int index);

        /// <summary>저울 현재값(kg). 현재 원료에 LOT이 등록된 뒤에만 의미가 있다.</summary>
        decimal ReadScale();

        /// <summary>LOT 등록(형식·원료코드 검사는 호출 전에 끝낸다).</summary>
        void RegisterLot(string lot);

        /// <summary>현재 원료 계량 확정 → 다음 원료로 진행, LOT 초기화.</summary>
        void Confirm(decimal actual, string badge);
    }
}
