using System;
using System.Collections.Generic;

namespace LineBalanceBoard.Data
{
    /// <summary>화면 확인·render용 샘플. 병목 OP50(65.8초), 경고 경계 OP20(57.0)·OP80(60.0), OP30 배치 작업자는 자격 만료.</summary>
    internal sealed class SampleMainViewSource : IMainViewSource
    {
        private readonly List<ProcessInfo> _processes = new List<ProcessInfo>
        {
            new ProcessInfo("OP10", "부품 투입", 52.4, "EMP-10231"),
            new ProcessInfo("OP20", "하우징 압입", 57.0, "EMP-10245"),
            new ProcessInfo("OP30", "기판 체결", 48.9, "EMP-10302"),
            new ProcessInfo("OP40", "커넥터 조립", 54.7, "EMP-10318"),
            new ProcessInfo("OP50", "센서 정렬·용접", 65.8, "EMP-10377"),
            new ProcessInfo("OP60", "기능 검사", 58.3, "EMP-10390"),
            new ProcessInfo("OP70", "외관 검사", 44.6, "EMP-10412"),
            new ProcessInfo("OP80", "포장", 60.0, "EMP-10426"),
        };

        private readonly Dictionary<string, Worker> _workers = new Dictionary<string, Worker>();

        public SampleMainViewSource()
        {
            Add("EMP-10231", "박지훈", "OP10", "2027-06-30", "OP20", "2027-02-28");
            Add("EMP-10245", "이서연", "OP20", "2027-01-15", "OP10", "2026-12-02");
            Add("EMP-10302", "최도윤", "OP30", "2026-11-20", "OP40", "2027-05-31");
            Add("EMP-10318", "정하은", "OP40", "2027-03-31", "OP30", "2027-08-31");
            Add("EMP-10377", "김민호", "OP50", "2027-04-30", "OP60", "2027-04-30");
            Add("EMP-10388", "강태오", "OP50", "2026-10-31", "OP60", "2027-06-30");
            Add("EMP-10390", "한지우", "OP60", "2027-09-30", "OP70", "2027-09-30");
            Add("EMP-10412", "오세진", "OP70", "2027-01-31", "OP80", "2027-01-31");
            Add("EMP-10426", "윤채원", "OP80", "2027-07-31", "OP10", "2027-07-31");
            Add("EMP-10451", "송가은", "OP50", "2027-08-31", "OP40", "2027-02-28", "OP30", "2027-03-31");
            Add("EMP-10463", "임도현", "OP10", "2027-05-31");
        }

        public double TaktSec { get { return 60.0; } }

        public DateTime Today { get { return new DateTime(2026, 12, 2); } }

        public IList<ProcessInfo> GetProcesses() { return _processes.ToArray(); }

        public Worker FindWorker(string badge)
        {
            Worker w;
            return _workers.TryGetValue(badge, out w) ? w : null;
        }

        public void AssignWorker(string processId, string badge)
        {
            int i = _processes.FindIndex(x => x.Id == processId);
            if (i < 0) throw new ArgumentException("알 수 없는 공정: " + processId);
            var p = _processes[i];
            _processes[i] = new ProcessInfo(p.Id, p.Work, p.CycleSec, badge);
        }

        // 자격: (공정, 만료일) 짝을 이어서
        private void Add(string badge, string name, params string[] processAndExpiry)
        {
            var expiry = new Dictionary<string, DateTime>();
            for (int i = 0; i + 1 < processAndExpiry.Length; i += 2)
                expiry[processAndExpiry[i]] = DateTime.ParseExact(processAndExpiry[i + 1], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
            _workers[badge] = new Worker(badge, name, expiry);
        }
    }
}
