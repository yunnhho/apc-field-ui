using System;
using System.Collections.Generic;

namespace BumperPaintBoothMonitor.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(PLC, DB)은 이 인터페이스를 구현해 넣는다.
    /// 이탈 이력·영향 행거 범위는 데이터 쪽이 계산해 준다(화면은 표시만).
    /// </summary>
    internal interface IMainViewSource
    {
        /// <summary>기준 현재 시각(샘플은 고정).</summary>
        DateTime Now { get; }

        /// <summary>부스 5곳의 현재값, PaintSpec.BoothNames 순서.</summary>
        IList<BoothReading> GetBooths();

        /// <summary>부스·항목의 최근 8시간 값(5분 간격, 과거 → 현재). 관리 안 하는 항목은 빈 배열. 마지막 값 = 현재값.</summary>
        double[] GetTrend(int booth, int item);

        /// <summary>현재 컨베이어에 투입 중인 행거·도료 Lot·색상 코드.</summary>
        LineInput GetLineInput();

        /// <summary>환경 이탈 이력, 최근 것이 먼저.</summary>
        IList<Deviation> GetDeviations();

        /// <summary>이탈 조치 등록. 로그인한 확인자 이름을 돌려준다.</summary>
        string RegisterAction(int deviationId, string action, string remark);
    }
}
