using System;
using System.Collections.Generic;

namespace LineBalanceBoard.Data
{
    /// <summary>공정 하나: 번호, 작업 내용, 실제 사이클 타임(초), 배치된 작업자 사원증.</summary>
    internal sealed class ProcessInfo
    {
        public ProcessInfo(string id, string work, double cycleSec, string workerBadge)
        {
            Id = id; Work = work; CycleSec = cycleSec; WorkerBadge = workerBadge;
        }

        public string Id { get; private set; }
        public string Work { get; private set; }
        public double CycleSec { get; private set; }
        public string WorkerBadge { get; private set; }
    }

    /// <summary>작업자: 사원증, 이름, 공정별 자격 만료일(없는 공정 = 자격 없음).</summary>
    internal sealed class Worker
    {
        private readonly Dictionary<string, DateTime> _expiry;

        public Worker(string badge, string name, Dictionary<string, DateTime> expiryByProcess)
        {
            Badge = badge; Name = name; _expiry = expiryByProcess;
        }

        public string Badge { get; private set; }
        public string Name { get; private set; }

        public DateTime? ExpiryOf(string processId)
        {
            DateTime d;
            return _expiry.TryGetValue(processId, out d) ? d : (DateTime?)null;
        }
    }

    internal enum QualState { Valid, Expired, None }
}
