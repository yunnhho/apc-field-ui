using System;
using System.Collections.Generic;

namespace LineBalanceBoard.Data
{
    /// <summary>메인 화면 데이터 자리. 실제 연결(PLC, MES, DB)은 이 인터페이스를 구현해 넣는다.</summary>
    internal interface IMainViewSource
    {
        /// <summary>택트 타임(초).</summary>
        double TaktSec { get; }

        /// <summary>오늘 날짜(자격 만료 판정 기준).</summary>
        DateTime Today { get; }

        /// <summary>공정 목록(OP10부터 라인 순서).</summary>
        IList<ProcessInfo> GetProcesses();

        /// <summary>사원증으로 작업자 조회. 없으면 null.</summary>
        Worker FindWorker(string badge);

        /// <summary>공정에 작업자 배치(자격 검사는 호출 전에 끝나 있다).</summary>
        void AssignWorker(string processId, string badge);
    }
}
