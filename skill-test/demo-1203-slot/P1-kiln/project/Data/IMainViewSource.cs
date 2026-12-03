namespace KilnCarLoader.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC, DB, 시리얼)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>대차 번호 (예: "K-07"). 대차 라벨은 "KC-07" 형식.</summary>
        string CarNo { get; }

        /// <summary>현재 소성 지시: 제품 코드(세터 라벨의 코드와 비교), 제품 이름, 소성 프로그램, 목표 온도(℃).</summary>
        string ProductCode { get; }
        string ProductName { get; }
        string FiringProgram { get; }
        int TargetTempC { get; }

        /// <summary>자리 1~6에 올린 세터 라벨(순번 순서, 빈 자리는 null).</summary>
        string[] LoadedLabels { get; }

        /// <summary>세터 라벨을 다음 자리에 올린다. 거부하면 사유를 돌려준다(null = 올림).</summary>
        string TryLoad(string setterLabel);

        /// <summary>대차를 소성로에 투입한다(대차 라벨·사원증 포함 기록).</summary>
        void Dispatch(string carLabel, string badge);
    }
}
