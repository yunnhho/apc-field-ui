using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>⑤ 불량·재작업: 미처리 불량(처분 전) + 오늘 처리 이력. 폐기는 불량 등록 dialog에서 바로, 재작업은 반장 승인 dialog.</summary>
    internal sealed class DefectView : ApcTemplateView
    {
        private const string WaitDisposal = "처분 대기", WaitApproval = "재작업 승인 대기";
        private const int OpenRows = 4;

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcGrid _open = Ui.Grid("시리얼", "공정", "*NG 항목", "측정값", "발생 시각", "@");
        private readonly ApcGrid _history = Ui.Grid("시각", "시리얼", "공정", "유형", "처분", "승인(반장)");
        private readonly ApcButton _register = Button("불량 등록", ApcButtonVariant.Primary, 130);
        private readonly ApcButton _approve = Button("재작업 승인", ApcButtonVariant.Normal, 130);
        private readonly Label _registerReason = Caption(""), _approveReason = Caption("");

        public DefectView() : this(new SampleMainViewSource()) { }

        public DefectView(IMainViewSource source) : base("불량·재작업")
        {
            _source = source;
            _open.Columns[5].HeaderText = "상태";
            _open.ClearInitialSelection = false;
            _register.Enabled = false; _approve.Enabled = false;

            Body.Controls.Add(Titled("오늘 처리 이력", _history));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(OpenRows), true),
                new Control[] { Titled("미처리 불량", _open, _registerReason, _register, _approveReason, _approve) }));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            Reload();
            _open.SelectionChanged += (s, e) => UpdateButtons();
            _open.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Act(); };
            _register.Click += (s, e) => Register();
            _approve.Click += (s, e) => Approve();
        }

        private string[] Selected
        {
            get { return _open.CurrentRow == null ? null : _source.OpenDefects()[_open.CurrentRow.Index]; }
        }

        private void Reload()
        {
            _open.Rows.Clear();
            string[][] open = _source.OpenDefects();
            foreach (string[] d in open)
                _open.Rows.Add(d[0], d[1], d[2], d[3], d[4], new ApcLampValue(d[5] == WaitApproval ? StatusKind.Warn : StatusKind.Alarm, d[5]));
            _history.Rows.Clear();
            foreach (string[] h in _source.DefectHistory()) _history.Rows.Add(h[0], h[1], h[2], h[3], h[4], h[5]);

            if (open.Length == 0) { _judge.Text = "미처리 불량 없음"; _judge.Status = StatusKind.Run; _judge.SubText = "작업지시 마감 가능"; }
            else
            {
                _judge.Text = "미처리 불량 " + open.Length + "건";
                _judge.Status = StatusKind.Alarm;
                _judge.SubText = open[0][0] + " · " + open[0][1] + " " + open[0][2];
            }
            UpdateButtons();
        }

        private void UpdateButtons()
        {
            string[] d = Selected;
            string pick = "불량을 고르세요";
            _register.Enabled = d != null && d[5] == WaitDisposal;
            _registerReason.Text = d == null ? pick : d[5] == WaitDisposal ? "" : "이미 재작업 처분됨";
            _approve.Enabled = d != null && d[5] == WaitApproval;
            _approveReason.Text = d == null ? "" : d[5] == WaitApproval ? "" : "승인 대기 건만";
        }

        private void Act()
        {
            if (_register.Enabled) Register(); else if (_approve.Enabled) Approve();
        }

        private void Register()
        {
            string[] d = Selected;
            if (d == null) return;
            using (var dlg = new DefectDialog(d[0], d[1], d[2], d[3]))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.RegisterDefect(d[0], dlg.DefectType, dlg.Disposition, dlg.Worker);
                Reload();
            }
        }

        private void Approve()
        {
            string[] d = Selected;
            if (d == null) return;
            using (var dlg = new ReworkApprovalDialog(d[0], d[1], d[2]))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ApproveRework(d[0], dlg.Supervisor);
                Reload();
            }
        }
    }
}
