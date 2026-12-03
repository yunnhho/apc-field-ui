using System;
using System.Collections.Generic;

namespace AdhesiveMixWeigh.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(저울 시리얼, DB)은 이 인터페이스를 구현해 넣는다.
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>지금 계량 중인 배합 지시.</summary>
        MixOrder GetOrder();

        /// <summary>원료별 현재 상태(순서 A액, B액). 저울값은 현재 계량 중인 원료에만 실시간으로 들어온다.</summary>
        MaterialReading[] GetReadings();

        /// <summary>오늘 배합 이력(최근 것이 앞).</summary>
        IList<MixRecord> GetTodayHistory();

        /// <summary>용기 라벨 스캔을 기록한다. 순서·형식 검사는 화면이 한다.</summary>
        void SaveLabel(int materialIndex, string label);

        /// <summary>배합 완료를 기록한다(작업자 사원증, 가사 시간 시작 시각).</summary>
        void CompleteBatch(string operatorId, DateTime potLifeStart);
    }
}
