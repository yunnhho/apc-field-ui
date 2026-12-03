using System;
using System.Globalization;
using APC.UI.Theming;

namespace FinalTestYieldMonitor.Data
{
    /// <summary>수율 기준과 판정 함수. 화면의 모든 수율 판정(타일·카드·이력·dialog)이 이것 하나를 쓴다.</summary>
    internal static class YieldRule
    {
        /// <summary>최종 수율 기준(%). 이 값 이상이면 통과(같으면 통과), 미만이면 기준 미달.</summary>
        public const decimal MinFinalYield = 95.0m;

        public static StatusKind Judge(decimal finalYield) { return finalYield < MinFinalYield ? StatusKind.Alarm : StatusKind.Run; }

        public static bool IsBelow(decimal finalYield) { return Judge(finalYield) == StatusKind.Alarm; }

        public static decimal Pct(int part, int whole) { return whole == 0 ? 0m : 100m * part / whole; }

        public static string Fmt(decimal pct) { return pct.ToString("0.0", CultureInfo.InvariantCulture); }

        public static string Count(int n) { return n.ToString("#,0", CultureInfo.InvariantCulture); }
    }

    /// <summary>Lot 처리 판정 이름. 화면·dialog·데이터가 같은 문자열을 쓴다.</summary>
    internal static class Disposition
    {
        public const string Hold = "Hold 유지", Retest = "추가 검사", Release = "Release", Scrap = "Scrap";
    }

    /// <summary>Soft Bin 한 줄(번호, 매핑된 Hard Bin, 수량).</summary>
    internal sealed class SoftBinCount
    {
        public readonly string Name;
        public readonly int HardBin;
        public readonly int Count;
        public SoftBinCount(string name, int hardBin, int count) { Name = name; HardBin = hardBin; Count = count; }
    }

    /// <summary>테스터 한 대의 현재 상태와 진행 Lot. Lot이 없으면(대기) LotId가 빈 문자열이다.</summary>
    internal sealed class TesterInfo
    {
        public readonly string Id, LotId, Customer, Product, ProgramVersion, CauseNote;
        public readonly bool Running;
        public readonly decimal Temperature;
        public readonly int Input, Tested, GoodFirst, GoodFinal;
        public readonly int[] HardBins;          // Bin 1~8 수량(최종)
        public readonly SoftBinCount[] SoftTop;  // 상위 5
        public readonly decimal[] Trend;         // 최근 Lot 최종 수율(과거→최근)

        /// <param name="hardFails">Bin 2~8 불량 수량 7개. Bin 1(양품) = 테스트 수량 - 불량 합계.</param>
        public TesterInfo(string id, bool running, string lotId, string customer, string product, string program, decimal temperature,
            int input, int tested, int goodFirst, int[] hardFails, SoftBinCount[] softTop, decimal[] trend, string causeNote)
        {
            Id = id; Running = running; LotId = lotId; Customer = customer; Product = product; ProgramVersion = program;
            Temperature = temperature; Input = input; Tested = tested; GoodFirst = goodFirst; SoftTop = softTop; Trend = trend; CauseNote = causeNote;
            int fail = 0;
            foreach (int f in hardFails) fail += f;
            GoodFinal = tested - fail;
            HardBins = new int[8];
            HardBins[0] = GoodFinal;
            for (int i = 0; i < 7; i++) HardBins[i + 1] = hardFails[i];
        }

        public bool HasLot { get { return LotId.Length > 0; } }
        public decimal FirstYield { get { return YieldRule.Pct(GoodFirst, Tested); } }
        public decimal FinalYield { get { return YieldRule.Pct(GoodFinal, Tested); } }

        /// <summary>공정 상태와 수율 판정 중 나쁜 쪽. 대기=Stop, 테스트 중 + 기준 미달=Alarm.</summary>
        public StatusKind Status
        {
            get
            {
                if (!Running) return StatusKind.Stop;
                return HasLot ? YieldRule.Judge(FinalYield) : StatusKind.Run;
            }
        }

        public string StateWord { get { return Status == StatusKind.Stop ? "대기" : Status == StatusKind.Alarm ? "알람" : "테스트 중"; } }
    }

    /// <summary>Lot 결과 이력 한 줄. EndTime이 null이면 진행 중.</summary>
    internal sealed class LotResult
    {
        public readonly string LotId, Tester, Customer, Product, SoftBin, Disposition;
        public readonly int Input;
        public readonly decimal FirstYield, FinalYield, SoftBinPct;
        public readonly DateTime? EndTime;

        public LotResult(string lotId, string tester, string customer, string product, int input,
            decimal firstYield, decimal finalYield, string softBin, decimal softBinPct, string disposition, DateTime? endTime)
        {
            LotId = lotId; Tester = tester; Customer = customer; Product = product; Input = input;
            FirstYield = firstYield; FinalYield = finalYield; SoftBin = softBin; SoftBinPct = softBinPct;
            Disposition = disposition; EndTime = endTime;
        }

        public bool IsBelow { get { return YieldRule.IsBelow(FinalYield); } }

        /// <summary>처리 dialog를 열 수 있는 Lot: 기준 미달이고 아직 Release·Scrap으로 끝나지 않음.</summary>
        public bool NeedsAction
        {
            get { return IsBelow && (Disposition == FinalTestYieldMonitor.Data.Disposition.Hold || Disposition == FinalTestYieldMonitor.Data.Disposition.Retest); }
        }

        public LotResult WithDisposition(string disposition)
        {
            return new LotResult(LotId, Tester, Customer, Product, Input, FirstYield, FinalYield, SoftBin, SoftBinPct, disposition, EndTime);
        }
    }

    /// <summary>OCAP 단계 한 줄. Status: 완료=Run, 지금 단계=Warn, 시작 전=Stop.</summary>
    internal sealed class OcapStep
    {
        public readonly string Name, Word;
        public readonly StatusKind Status;
        public OcapStep(string name, StatusKind status, string word) { Name = name; Status = status; Word = word; }
    }

    /// <summary>수율 미달 Lot 처리 dialog에 넘기는 값(읽기 전용). 선행 단계 상태는 데이터가 주고 dialog는 바꿀 수 없다.</summary>
    internal sealed class OcapCase
    {
        public readonly string LotId, Tester, Customer, SoftBin;
        public readonly decimal FirstYield, FinalYield, SoftBinPct;
        public readonly OcapStep[] Steps;

        public OcapCase(string lotId, string tester, string customer, decimal firstYield, decimal finalYield,
            string softBin, decimal softBinPct, OcapStep[] steps)
        {
            LotId = lotId; Tester = tester; Customer = customer; FirstYield = firstYield; FinalYield = finalYield;
            SoftBin = softBin; SoftBinPct = softBinPct; Steps = steps;
        }

        /// <summary>Release를 막는 첫 미완료 단계 이름. 모두 완료면 null.</summary>
        public string FirstOpenStep()
        {
            foreach (var s in Steps) if (s.Status != StatusKind.Run) return s.Name;
            return null;
        }
    }
}
