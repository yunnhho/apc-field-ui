using System.Collections.Generic;

namespace GrindingBarcode.Data
{
    /// <summary>
    /// 메인 화면 데이터 자리. 실제 연결(CT·LP Modbus RTU, SAP 게이트웨이)은 이 인터페이스를 구현해 넣는다.
    /// 주소·RFC 이름은 구현 쪽 상수로 둔다: CT 시간 SV 400001~2 / PV 301004~5 / RESET 000001, LP RPM PV 31003~4,
    /// LOT 조회 ZAPC_YEONMA_MASTER, 결과 전송 ZAPC_YEONMA_WORK(리턴 RFC ZWORK3033_A).
    /// </summary>
    internal interface IMainViewSource
    {
        IList<BlockInfo> GetBlocks();

        /// <summary>블럭의 설비 행(저속 24 · 24, 고속 8).</summary>
        IList<EquipmentRow> GetRows(int block);

        /// <summary>LOT 1건 SAP 조회(연마 마스터). 동기 호출 — 실제 구현은 작업 스레드 + 대기.</summary>
        LotInfo LookupLot(string lot, string equipmentName);

        /// <summary>입력 창 [확인] 결과를 행에 저장(값만). 운전 중인 행은 거부된다.</summary>
        void SetLots(int block, int row, IList<SlotInput> slots, int targetMinutes);

        /// <summary>[전송] → CT에 운전목표시간 쓰기. 막힌 이유를 돌려주고, 보냈으면 null.</summary>
        string Send(int block, int row);

        /// <summary>[초기화] → CT 0 쓰기, 모든 칸 비움.</summary>
        void Reset(int block, int row);

        /// <summary>운전·정지 중 설비 [초기화]: CT 0 쓰기 + 모든 칸 비움 + 기록(설비·시각·사유). 사유는 선택 항목 글 또는 "기타 · 내용".</summary>
        void ResetRunning(int block, int row, string reason);

        /// <summary>운전·정지 중 초기화 기록(오래된 것부터).</summary>
        IList<ResetRecord> GetResetLog();

        /// <summary>관리자 비밀번호(숫자 4자리, 공용 1개) 확인.</summary>
        bool CheckAdminPassword(string password);

        SystemSettings GetSettings();
        void SaveSettings(SystemSettings settings, string newPasswordOrNull);

        /// <summary>시스템 설정 [연결 시도] 결과 글(블럭별 CT·LP 연결 대수).</summary>
        string TryConnect(int block);
    }
}
