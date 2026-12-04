using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// ④ OP30 누설 시험: 판정판(스캔 거부 이유 또는 시험 결과) → 스캔 + [불량 등록] Primary → 값 카드 + 오늘 집계 → 최근 시험 결과.
    /// OP10·OP20가 모두 OK인 시리얼만 시험한다. 시험 압력이 범위 밖이면 판정 없이 "시험 무효 · 재시험".
    /// 같은 시리얼 재시험 횟수 제한은 요구사항서에 없어 두지 않았다(확인 질문).
    /// </summary>
    internal sealed class LeakView : CaliperView
    {
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan;
        private readonly ApcButton _defect = Button("불량 등록", ApcButtonVariant.Primary, 130);
        private readonly Label _reason = ReasonCaption();
        private readonly ApcValueCard _leakCard = Card("누설량", "cc/min", "기준 0.50 이하 · 경고 0.40 이상"),
            _pressCard = Card("시험 압력", "bar", "기준 9.8 ~ 10.2"), _okCard = Card("오늘 OK", "EA"), _ngCard = Card("오늘 NG", "EA");
        private readonly ApcGrid _grid = NewGrid("note");
        private string _ngSerial;

        public LeakView() : this(new SampleMainViewSource()) { }

        public LeakView(IMainViewSource source) : base("누설 시험 · OP30", source)
        {
            _scan = NewScan(320, OnScanned);
            var counts = source.Counts();
            _okCard.Value = Judges.Qty(counts.Op30Ok);
            _ngCard.Value = Judges.Qty(counts.Op30Ng);
            _okCard.Status = StatusKind.Run;
            _ngCard.Status = StatusKind.Run;
            _ngCard.ValueStatus = counts.Op30Ng > 0 ? StatusKind.Alarm : (StatusKind?)null;
            _leakCard.Status = StatusKind.Stop;
            _pressCard.Status = StatusKind.Stop;
            BuildGrid();

            Body.Controls.Add(Titled("최근 시험 결과", _grid));
            Body.Controls.Add(Columns(S(130), new Control[] { _leakCard, _pressCard, _okCard, _ngCard }));
            Body.Controls.Add(Row(Caption("시리얼"), _scan, _defect, _reason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            AddHeader(3);

            _defect.Click += (s, e) => RegisterDefect();
            // 마지막으로 스캔한 시리얼이 OP20 NG였던 상태로 시작: 막힌 이유가 판정판에 보인다.
            string lastSerial = source.RecentAssembly()[0].Serial;
            _scan.Text = lastSerial;   // 거부된 코드는 스캔 칸에 남는다
            ShowBlock(source.LeakGate(lastSerial));
        }

        private void BuildGrid()
        {
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("serial", "시리얼");
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("leak", "누설량(cc/min)");
            _grid.Columns.Add("press", "시험 압력(bar)");
            _grid.Columns.Add("note", "내용");
            FinishColumns(_grid);
            foreach (var r in Source.RecentLeaks())
            {
                StatusKind k = Judges.Leak(r.Leak, r.Pressure);
                bool invalid = !Judges.PressureValid(r.Pressure);
                StatusKind lamp = invalid ? StatusKind.Warn : k;
                string note = invalid ? "시험 압력 " + Judges.Bar(r.Pressure) + " bar (기준 9.8 ~ 10.2) · 재시험"
                    : k == StatusKind.Alarm ? "누설량 " + Judges.Cc(r.Leak) + " cc/min (상한 " + Judges.Cc(Judges.LeakMax) + ")"
                    : k == StatusKind.Warn ? "누설량 " + Judges.Cc(r.Leak) + " cc/min (경고 " + Judges.Cc(Judges.LeakWarnFrom) + " 이상)" : "";
                int row = _grid.Rows.Add(new ApcLampValue(lamp, Judges.LeakWord(r.Leak, r.Pressure)), r.Serial, Judges.Time(r.At),
                    Judges.Cc(r.Leak), Judges.Bar(r.Pressure), note);
                if (invalid) MarkBad(_grid.Rows[row].Cells[4], StatusKind.Warn);
                else if (k == StatusKind.Alarm || k == StatusKind.Warn) MarkBad(_grid.Rows[row].Cells[3], k);
            }
        }

        private void ShowBlock(Gate gate)
        {
            _judge.Status = StatusKind.Warn;
            _judge.Text = "시험 불가";
            _judge.SubText = gate.Reason;
            _defect.Enabled = false;
            _ngSerial = null;   // NG 결과가 들어오면(설비 푸시) 그 시리얼을 담아 [불량 등록]을 켠다
            _reason.Text = "시험 NG 없음";
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            var gate = Source.LeakGate(code);
            if (!gate.Allowed)
            {
                e.Accepted = false;
                ShowBlock(gate);
                WarnAfterScan(gate.Reason);
                return;
            }
            _judge.Status = StatusKind.Stop;
            _judge.Text = "시험 대기";
            _judge.SubText = code + " · 시험기 결과 대기";
            _defect.Enabled = false;
            _ngSerial = null;   // NG 결과가 들어오면(설비 푸시) 그 시리얼을 담아 [불량 등록]을 켠다
            _reason.Text = "시험 NG 없음";
        }

        private void RegisterDefect()
        {
            var d = Source.PendingDefects().FirstOrDefault(p => p.Serial == _ngSerial);
            if (d == null) return;
            using (var dlg = new DefectRegisterDialog(d)) dlg.ShowDialog(FindForm());
        }
    }
}
