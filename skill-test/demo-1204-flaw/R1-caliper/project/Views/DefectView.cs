using System;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// ⑤ 불량·재작업: 미처리 불량 판정판 → [불량 등록] Primary(표에서 고른 불량) → 미처리 불량 표 → 오늘 처리 이력.
    /// 처분을 정하기 전까지 NG 시리얼은 다음 공정으로 못 간다. 폐기·재작업 모두 반장 승인 후 확정(DefectRegisterDialog·ReworkApproveDialog).
    /// </summary>
    internal sealed class DefectView : CaliperView
    {
        private const string NoSelection = "미처리 불량을 표에서 고르세요";
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _register = Button("불량 등록", ApcButtonVariant.Primary, 130);
        private readonly Label _reason = ReasonCaption();
        private readonly ApcGrid _pending = NewGrid(), _done = NewGrid();

        public DefectView() : this(new SampleMainViewSource()) { }

        public DefectView(IMainViewSource source) : base("불량 · 재작업", source)
        {
            var pending = source.PendingDefects();
            BuildPending(pending);
            BuildDone();
            ShowJudge(pending);

            Body.Controls.Add(Titled("오늘 처리 이력", _done));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(Math.Max(pending.Count, 2))), new Control[] { Titled("미처리 불량", _pending) }));
            Body.Controls.Add(Row(_register, _reason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            AddHeader(4);

            _register.Click += (s, e) => Register();
            _pending.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Register(); };
            _pending.SelectionChanged += (s, e) => ShowRegisterState();
            ShowRegisterState();
        }

        private void ShowJudge(System.Collections.Generic.IList<DefectRow> pending)
        {
            if (pending.Count == 0) { _judge.Status = StatusKind.Run; _judge.Text = "미처리 불량 없음"; _judge.SubText = "NG 시리얼 모두 처분 완료"; return; }
            _judge.Status = StatusKind.Warn;
            _judge.Text = "미처리 불량 " + pending.Count + "건";
            _judge.SubText = string.Join(" · ", pending.Take(2).Select(d => d.Serial).ToArray());
        }

        private void BuildPending(System.Collections.Generic.IList<DefectRow> pending)
        {
            _pending.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _pending.Columns.Add("serial", "시리얼");
            _pending.Columns.Add("op", "공정");
            _pending.Columns.Add("item", "NG 항목");
            _pending.Columns.Add("value", "측정값");
            _pending.Columns.Add("time", "발생 시각");
            FinishColumns(_pending);
            foreach (var d in pending)
                _pending.Rows.Add(new ApcLampValue(StatusKind.Warn, "미처리"), d.Serial, d.Op, d.Item, d.Value, Judges.Time(d.At));
        }

        /// <summary>처분 이력: 불량 한 건마다 단계(등록·승인·확정·재작업·재시험)를 한 줄씩. 폐기 3단계, 재작업 4단계.</summary>
        private void BuildDone()
        {
            _done.Columns.Add("time", "시각");
            _done.Columns.Add("serial", "시리얼");
            _done.Columns.Add("op", "공정");
            _done.Columns.Add("item", "NG 항목");
            _done.Columns.Add("type", "불량 유형");
            _done.Columns.Add(new ApcLampColumn { HeaderText = "처분 단계" });
            _done.Columns.Add("who", "담당 사원증");
            FinishColumns(_done);
            const string worker = "EMP-31207", supervisor = "EMP-80012";
            var events = new System.Collections.Generic.List<object[]>();
            foreach (var d in Source.DefectHistory())
            {
                DefectRow defect = d;
                Action<int, StatusKind, string, string> add = (min, kind, word, who) =>
                    events.Add(new object[] { defect.At.AddMinutes(min), defect.Serial, defect.Op, defect.Item, defect.DefectType, kind, word, who });
                add(0, StatusKind.Info, "불량 등록", worker);
                if (d.Disposition == "폐기")
                {
                    add(1, StatusKind.Info, "반장 승인", supervisor);
                    add(2, StatusKind.Stop, "폐기 확정", supervisor);
                    continue;
                }
                add(2, StatusKind.Info, "재작업 승인", supervisor);
                add(27, StatusKind.Info, "재작업 완료", worker);
                add(33, StatusKind.Run, "재시험 OK", worker);
            }
            foreach (var e in events.OrderByDescending(x => (DateTime)x[0]))
                _done.Rows.Add(Judges.Time((DateTime)e[0]), e[1], e[2], e[3], e[4], new ApcLampValue((StatusKind)e[5], (string)e[6]), e[7]);
        }

        private void ShowRegisterState()
        {
            bool picked = _pending.CurrentRow != null;
            _register.Enabled = picked;
            _reason.Text = picked ? "" : NoSelection;
        }

        private void Register()
        {
            if (_pending.CurrentRow == null) return;
            string serial = (string)_pending.CurrentRow.Cells[1].Value;
            var defect = Source.PendingDefects().First(d => d.Serial == serial);
            using (var dlg = new DefectRegisterDialog(defect))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                if (dlg.Disposition == "폐기")
                {
                    ApcDialog.Alert(FindForm(), serial + " 폐기를 확정했습니다. 피스톤 1개 · 볼트 2개를 불량 손실로 기록합니다.");
                    return;
                }
                using (var approve = new ReworkApproveDialog(defect, dlg.DefectType))
                    if (approve.ShowDialog(FindForm()) == DialogResult.OK)
                        ApcDialog.Alert(FindForm(), serial + " 재작업을 승인했습니다. " + defect.Op + "부터 다시 진행합니다.");
                    else
                        ApcDialog.Alert(FindForm(), serial + " 재작업 승인 대기: 반장 승인 전까지 미처리 불량으로 남습니다.");
            }
        }
    }
}
