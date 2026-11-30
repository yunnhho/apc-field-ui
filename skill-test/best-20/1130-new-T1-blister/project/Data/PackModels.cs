namespace BlisterPackOutput.Data
{
    /// <summary>수량 입력 구분. 양품 + 불량 유형 4가지(모두 블리스터 단위).</summary>
    internal enum QtyKind { Good, SealingDefect, PocketEmpty, PrintDefect, FoilTear }

    /// <summary>작업 지시(읽기 전용 값 객체). 목표는 정, 입력·표시 수량은 블리스터.</summary>
    internal sealed class WorkOrder
    {
        public WorkOrder(string code, string productName, string batchNo, int targetPieces, int piecesPerBlister, int blistersPerPack)
        {
            Code = code;
            ProductName = productName;
            BatchNo = batchNo;
            TargetPieces = targetPieces;
            PiecesPerBlister = piecesPerBlister;
            BlistersPerPack = blistersPerPack;
        }

        public string Code { get; private set; }
        public string ProductName { get; private set; }
        public string BatchNo { get; private set; }
        public int TargetPieces { get; private set; }
        /// <summary>블리스터 1장의 정 수(환산 계수).</summary>
        public int PiecesPerBlister { get; private set; }
        public int BlistersPerPack { get; private set; }

        public int TargetBlisters { get { return TargetPieces / PiecesPerBlister; } }
        public string PackLabel { get { return PiecesPerBlister + "정×" + BlistersPerPack + "블리스터"; } }
    }

    /// <summary>시간대 한 칸의 실적(블리스터). Hour = 시작 시각(0~23).</summary>
    internal sealed class HourlyRecord
    {
        public HourlyRecord(int hour, int good, int sealing, int pocketEmpty, int print, int foilTear)
        {
            Hour = hour;
            Good = good;
            Sealing = sealing;
            PocketEmpty = pocketEmpty;
            Print = print;
            FoilTear = foilTear;
        }

        public int Hour { get; private set; }
        public int Good { get; private set; }
        public int Sealing { get; private set; }
        public int PocketEmpty { get; private set; }
        public int Print { get; private set; }
        public int FoilTear { get; private set; }
        public int Defect { get { return Sealing + PocketEmpty + Print + FoilTear; } }

        public int Get(QtyKind kind)
        {
            switch (kind)
            {
                case QtyKind.Good: return Good;
                case QtyKind.SealingDefect: return Sealing;
                case QtyKind.PocketEmpty: return PocketEmpty;
                case QtyKind.PrintDefect: return Print;
                default: return FoilTear;
            }
        }

        /// <summary>해당 구분에 수량을 더한 새 기록.</summary>
        public HourlyRecord Add(QtyKind kind, int blisters)
        {
            return new HourlyRecord(Hour,
                Good + (kind == QtyKind.Good ? blisters : 0),
                Sealing + (kind == QtyKind.SealingDefect ? blisters : 0),
                PocketEmpty + (kind == QtyKind.PocketEmpty ? blisters : 0),
                Print + (kind == QtyKind.PrintDefect ? blisters : 0),
                FoilTear + (kind == QtyKind.FoilTear ? blisters : 0));
        }
    }
}
