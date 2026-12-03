namespace KilnCarLoader.Data
{
    /// <summary>소성 지시(제품·소성 프로그램·목표 온도). 값 객체.</summary>
    internal sealed class FiringOrder
    {
        public readonly string ProductCode;
        public readonly string ProductName;
        public readonly string Program;
        public readonly int TargetTemp;

        public FiringOrder(string productCode, string productName, string program, int targetTemp)
        {
            ProductCode = productCode;
            ProductName = productName;
            Program = program;
            TargetTemp = targetTemp;
        }
    }

    /// <summary>
    /// 메인 화면 데이터. 실제 연결(PLC, DB, 시리얼)은 이 인터페이스를 구현해 넣는다.
    /// 자리 번호는 적재 순번 1~6(1·2·3 아래 단 왼쪽부터, 4·5·6 위 단).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>현재 대차 번호 (예 "K-07").</summary>
        string GetCartNo();

        /// <summary>대차 라벨 (예 "KC-07"). 투입 dialog가 스캔값과 맞춘다.</summary>
        string GetCartLabel();

        /// <summary>자리 1~6에 올린 세터 라벨(빈 자리 = null). 길이 6.</summary>
        string[] GetLoadedLabels();

        FiringOrder GetOrder();

        /// <summary>세터를 다음 자리에 올렸다고 기록한다.</summary>
        void Load(string setterLabel);

        /// <summary>대차를 소성로에 투입한다. 이후 다음 대차(빈 자리 6)로 바뀐다.</summary>
        void Dispatch(string cartLabel, string badge);
    }
}
