using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>① 작업지시: 진행 판정판 + 진행 수량 카드 + 선택 지시의 BOM + 오늘 작업지시 목록(시작·마감·재전송).</summary>
    internal sealed class WorkOrderView : ApcTemplateView
    {
        private const string IconSend = "icon_play";

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _loaded = Card("자재 투입"), _op10 = Card("OP10 완료"), _op20 = Card("OP20 완료"),
            _good = Card("양품"), _defect = Card("불량"), _packed = Card("포장");
        private readonly ApcGrid _orders = Ui.Grid("작업지시", "품번", "*품명", "지시(EA)", "납기", "@", "@");
        private readonly ApcGrid _bom = Ui.Grid("자재", "품번", "소요(개)", "현재 LOT", "잔량(개)");
        private readonly Panel _bomCell;
        private readonly ApcButton _start = Button("작업 시작", ApcButtonVariant.Normal, 130);
        private readonly ApcButton _close = Button("작업지시 마감", ApcButtonVariant.Primary, 150);
        private readonly Label _startReason = Caption(""), _closeReason = Caption("");

        public WorkOrderView() : this(new SampleMainViewSource()) { }

        public WorkOrderView(IMainViewSource source) : base("작업지시")
        {
            _source = source;
            _orders.Columns[5].HeaderText = "상태";
            _orders.Columns[6].HeaderText = "실적 전송";
            _orders.Columns.Add(new ApcIconColumn { IconName = IconSend, HeaderText = "재전송", AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells });
            _orders.ClearInitialSelection = false;
            _orders.FillRows = true;

            foreach (WorkOrderInfo w in source.WorkOrders())
            {
                StatusKind s = w.Status == "진행" ? StatusKind.Run : w.Status == "마감" ? StatusKind.Info : StatusKind.Stop;
                object sent = w.Sent.Length == 0 ? null : new ApcLampValue(w.Sent == "전송됨" ? StatusKind.Run : StatusKind.Warn, w.Sent);
                _orders.Rows.Add(w.No, w.Part, w.Name, Spec.Qty(w.Qty), w.Due, new ApcLampValue(s, w.Status), sent, w.Sent == "미전송" ? (object)true : null);
            }

            _bomCell = Titled("BOM", _bom);
            Body.Controls.Add(Titled("오늘 작업지시", _orders, _startReason, _start, _closeReason, _close));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4)), new Control[] { _bomCell }));
            Body.Controls.Add(Columns(S(160), new Control[] { _loaded, _op10, _op20, _good, _defect, _packed }));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            ShowProgress();
            int active = source.WorkOrders().IndexOf(source.Current);
            if (active >= 0) { _orders.CurrentCell = _orders.Rows[active].Cells[0]; }
            ShowBom();
            UpdateButtons();

            _orders.SelectionChanged += (s, e) => { ShowBom(); UpdateButtons(); };
            _orders.CellClick += OnCellClick;
            _start.Click += (s, e) => Start();
            _close.Click += (s, e) => Close();
        }

        private WorkOrderInfo Selected
        {
            get { return _orders.CurrentRow == null ? null : _source.WorkOrders()[_orders.CurrentRow.Index]; }
        }

        private void ShowProgress()
        {
            WorkOrderInfo cur = _source.Current;
            if (cur == null)
            {
                _judge.Text = "대기"; _judge.Status = StatusKind.Stop; _judge.SubText = "진행 중 작업지시 없음";
                return;
            }
            WorkProgress p = _source.Progress();
            _judge.Text = "진행 중";
            _judge.Status = StatusKind.Run;
            _judge.SubText = cur.No + " · 양품 " + Spec.Qty(p.Good) + " / " + Spec.Qty(p.Ordered) + " EA";
            Fill(_loaded, p.Loaded); Fill(_op10, p.Op10Done); Fill(_op20, p.Op20Done); Fill(_good, p.Good); Fill(_packed, p.Packed);
            Fill(_defect, p.Defect);
            _defect.ValueStatus = p.Defect > 0 ? StatusKind.Alarm : (StatusKind?)null;   // 하루 집계 — 글자색만
            _good.Footer = p.Ordered == 0 ? "" : "지시 대비 " + Spec.F1(100.0 * p.Good / p.Ordered) + " %";
        }

        private static void Fill(ApcValueCard card, int value)
        {
            card.Value = Spec.Qty(value);
            card.Status = StatusKind.Run;
        }

        private void ShowBom()
        {
            _bom.Rows.Clear();
            WorkOrderInfo w = Selected;
            if (w == null) return;
            _bomCell.Text = "BOM · " + w.No;
            bool active = _source.Current != null && w.No == _source.Current.No;
            foreach (BomLine b in _source.Bom())
                _bom.Rows.Add(b.Material, b.Code, b.PerUnit.ToString(), active ? b.Lot : "", active ? Spec.Qty(b.Remain) : "");
        }

        private void UpdateButtons()
        {
            WorkOrderInfo w = Selected;
            bool running = _source.Current != null;
            string reason = w == null ? "작업지시를 고르세요" : w.Status != "대기" ? "대기 작업지시만 시작" : running ? "진행 중 작업지시 먼저 마감" : "";
            _start.Enabled = reason.Length == 0;
            _startReason.Text = reason;

            string block = running ? _source.CloseBlockReason() : "진행 중 작업지시 없음";
            _close.Enabled = running && block == null;
            _closeReason.Text = block ?? "";
            _closeReason.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
        }

        private void OnCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != 7) return;
            DataGridViewCell cell = _orders.Rows[e.RowIndex].Cells[7];
            if (!ApcIconColumn.IsEnabled(cell)) return;
            WorkOrderInfo w = _source.WorkOrders()[e.RowIndex];
            if (!ApcDialog.Confirm(FindForm(), w.No + " 실적을 MES로 다시 보낼까요?", "재전송", ApcButtonVariant.Primary)) return;
            _source.ResendResult(w.No);
        }

        private void Start()
        {
            WorkOrderInfo w = Selected;
            if (w == null) return;
            using (var dlg = new StartCheckDialog(w, _source.ToolCalibrationDate(), _source.Now, _source.Bom()))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.StartWork(w.No, dlg.Worker);
                ShowProgress(); UpdateButtons();
            }
        }

        private void Close()
        {
            using (var dlg = new WorkOrderCloseDialog(_source.Current, _source.Progress(), _source.LotUsage(), 8, 2, _source.CloseBlockReason()))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.CloseWorkOrder(dlg.Supervisor);
                ShowProgress(); UpdateButtons();
            }
        }

        private static ApcValueCard Card(string title)
        {
            return new ApcValueCard { Title = title, Unit = "EA", Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
