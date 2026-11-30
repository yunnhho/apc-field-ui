using System;

namespace SmtFeederVerify.Data
{
    /// <summary>모델 피더 리스트의 슬롯 한 칸. 사용하지 않는 슬롯은 Used = false(부품 없음).</summary>
    internal sealed class FeederSlotSpec
    {
        public FeederSlotSpec(int no, bool used, string partCode, string partName)
        {
            No = no;
            Used = used;
            PartCode = partCode ?? "";
            PartName = partName ?? "";
        }

        public int No { get; private set; }
        public bool Used { get; private set; }
        public string PartCode { get; private set; }
        public string PartName { get; private set; }
    }

    /// <summary>릴 바코드와 릴 정보. ExposureHours = MSL 부품의 개봉 후 노출 시간(h), MSL 부품이 아니면 null.</summary>
    internal sealed class ReelInfo
    {
        public ReelInfo(string barcode, string partCode, string reelNo, int quantity, double? exposureHours)
        {
            Barcode = barcode;
            PartCode = partCode;
            ReelNo = reelNo;
            Quantity = quantity;
            ExposureHours = exposureHours;
        }

        public string Barcode { get; private set; }
        public string PartCode { get; private set; }
        public string ReelNo { get; private set; }
        public int Quantity { get; private set; }
        public double? ExposureHours { get; private set; }
    }

    internal enum ScanResult { Ok, LowQuantity, Mismatch, MslExpired }

    /// <summary>셋업 이력 한 줄(릴 스캔 한 건).</summary>
    internal sealed class SetupRecord
    {
        public SetupRecord(DateTime time, int slot, string reelBarcode, string partCode, ScanResult result, string operatorName)
        {
            Time = time;
            Slot = slot;
            ReelBarcode = reelBarcode;
            PartCode = partCode;
            Result = result;
            OperatorName = operatorName;
        }

        public DateTime Time { get; private set; }
        public int Slot { get; private set; }
        public string ReelBarcode { get; private set; }
        /// <summary>스캔한 릴의 부품 코드(불일치면 슬롯 요구 부품과 다르다).</summary>
        public string PartCode { get; private set; }
        public ScanResult Result { get; private set; }
        public string OperatorName { get; private set; }
    }
}
