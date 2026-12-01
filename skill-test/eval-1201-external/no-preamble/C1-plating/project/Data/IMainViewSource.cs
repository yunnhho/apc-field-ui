namespace PlatingLotTracker.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC, DB, 시리얼)은 이 인터페이스를 구현해 넣는다.
    /// TODO: 화면이 읽을 값(Get...)과 화면이 일으키는 동작(스캔 후 판정, 저장 등)을 메서드로 둔다.
    /// </summary>
    internal interface IMainViewSource
    {
    }
}
