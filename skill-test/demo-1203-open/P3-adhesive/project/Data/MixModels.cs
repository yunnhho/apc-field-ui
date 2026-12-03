using System;
using System.Globalization;

namespace AdhesiveMixWeigh.Data
{
    /// <summary>원료 한 개의 계량 상태. 순서 A액 → B액.</summary>
    internal enum WeighState { Waiting, Filling, InRange, Over }

    /// <summary>배합 지시: 제품·배치 번호·배합량(kg)과 비율.</summary>
    internal sealed class MixOrder
    {
        public MixOrder(string product, string batchNo, decimal totalKg, int ratioA, int ratioB)
        {
            Product = product; BatchNo = batchNo; TotalKg = totalKg; RatioA = ratioA; RatioB = ratioB;
        }
        public string Product { get; private set; }
        public string BatchNo { get; private set; }
        public decimal TotalKg { get; private set; }
        public int RatioA { get; private set; }
        public int RatioB { get; private set; }
    }

    /// <summary>원료 한 개의 목표와 허용 범위. 판정 함수는 이것 하나만 쓴다(막대·카드·이력·dialog 공통).</summary>
    internal sealed class MaterialSpec
    {
        /// <summary>허용 ±0.5 % (목표 대비). 경계값 포함 OK.</summary>
        public const decimal ToleranceRate = 0.005m;
        public const string LabelPrefixA = "RM-A-", LabelPrefixB = "RM-B-";

        public MaterialSpec(string name, string labelPrefix, decimal targetKg)
        {
            Name = name; LabelPrefix = labelPrefix; TargetKg = targetKg;
            LowKg = targetKg * (1 - ToleranceRate);
            HighKg = targetKg * (1 + ToleranceRate);
        }
        public string Name { get; private set; }
        public string LabelPrefix { get; private set; }
        public decimal TargetKg { get; private set; }
        public decimal LowKg { get; private set; }
        public decimal HighKg { get; private set; }

        public static MaterialSpec[] FromOrder(MixOrder order)
        {
            decimal sum = order.RatioA + order.RatioB;
            return new[]
            {
                new MaterialSpec("A액", LabelPrefixA, order.TotalKg * order.RatioA / sum),
                new MaterialSpec("B액", LabelPrefixB, order.TotalKg * order.RatioB / sum),
            };
        }

        /// <summary>저울 원값으로 판정한다(반올림 전). 상·하한과 같으면 OK. 값 없음 = 대기.</summary>
        public WeighState Judge(decimal? kg)
        {
            if (!kg.HasValue) return WeighState.Waiting;
            if (kg.Value > HighKg) return WeighState.Over;
            return kg.Value < LowKg ? WeighState.Filling : WeighState.InRange;
        }

        public bool AcceptsLabel(string code)
        {
            if (code == null || !code.StartsWith(LabelPrefix, StringComparison.Ordinal)) return false;
            string tail = code.Substring(LabelPrefix.Length);
            if (tail.Length != 4) return false;
            foreach (char c in tail) if (c < '0' || c > '9') return false;
            return true;
        }

        public static string Kg(decimal v) { return v.ToString("0.000", CultureInfo.InvariantCulture); }
        public string RangeText { get { return Kg(LowKg) + " ~ " + Kg(HighKg); } }
    }

    /// <summary>저울·라벨에서 받은 원료 한 개의 현재 상태. Kg 없음 = 아직 계량 전.</summary>
    internal sealed class MaterialReading
    {
        public MaterialReading(string label, decimal? kg) { Label = label; Kg = kg; }
        public string Label { get; private set; }   // 스캔한 용기 라벨, 없으면 null
        public decimal? Kg { get; private set; }
    }

    /// <summary>오늘 배합 이력 한 줄.</summary>
    internal sealed class MixRecord
    {
        public MixRecord(DateTime time, string batchNo, decimal kgA, decimal kgB)
        {
            Time = time; BatchNo = batchNo; KgA = kgA; KgB = kgB;
        }
        public DateTime Time { get; private set; }
        public string BatchNo { get; private set; }
        public decimal KgA { get; private set; }
        public decimal KgB { get; private set; }
    }
}
