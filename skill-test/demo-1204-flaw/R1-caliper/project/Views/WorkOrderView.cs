using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;

namespace CaliperMES.Views
{
    /// <summary>
    /// ① 작업지시: 시간당 실적 판정판 → [마감 / 시작] Primary 하나 → 진행 카드 → 오늘 지시 + 선택 지시 BOM → MES 전송 이력.
    /// 진행 중 지시가 있으면 Primary는 "작업지시 마감"(열린 박스·미처리 불량이면 이유와 함께 비활성), 없으면 "작업 시작".
    /// </summary>
    internal sealed class WorkOrderView : CaliperView
    {
        private const int OrderRows = 6;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _main = Button("작업지시 마감", ApcButtonVariant.Primary, 170);
        private readonly Label _reason = ReasonCaption();
        private readonly ApcGrid _orders = NewGrid("name"), _bom = NewGrid(), _sent = NewGrid("content");

        public WorkOrderView() : this(new SampleMainViewSource()) { }

        public WorkOrderView(IMainViewSource source) : base("작업지시", source)
        {
            var counts = source.Counts();
            ShowJudge(counts);

            BuildOrders();
            BuildBom();
            BuildSent();

            Body.Controls.Add(Titled("MES 실적 전송 이력", _sent));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(OrderRows)),
                new Control[] { Titled("오늘 작업지시", _orders), Titled("선택 지시 BOM", _bom) }, new[] { 66f, 34f }));
            Body.Controls.Add(Columns(S(130), BuildCards(counts), null));
            Body.Controls.Add(Row(_main, _reason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            AddHeader(0);

            _main.Click += (s, e) => OnMain();
            _orders.SelectionChanged += (s, e) => ShowBom();
            _orders.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) StartSelected(true); };
            _orders.CellClick += OnOrderCellClick;
            ShowBom();
            ShowMain();
        }

        private void ShowJudge(DayCounts c)
        {
            bool low = Judges.HourlyLow(c.ThisHour);
            _judge.Text = low ? "시간당 실적 미달" : "진행 중";
            _judge.Status = low ? StatusKind.Warn : StatusKind.Run;
            _judge.SubText = "이번 시간 " + Judges.Qty(c.ThisHour) + " EA · 목표 " + Judges.HourlyTarget + " EA";
        }

        private Control[] BuildCards(DayCounts c)
        {
            var started = Card("투입", "EA");
            var op10 = Card("OP10 완료", "EA");
            var op20 = Card("OP20 완료", "EA");
            var good = Card("양품", "EA");
            var bad = Card("불량", "EA");
            var packed = Card("포장", "EA", "마감 박스 " + Source.ClosedBoxes + "개 · 열린 " + Source.CurrentBox.No);
            started.Value = Judges.Qty(c.Started);
            op10.Value = Judges.Qty(c.Op10Ok);
            op20.Value = Judges.Qty(c.Op20Ok);
            good.Value = Judges.Qty(c.Op30Ok);
            bad.Value = Judges.Qty(c.Defects);
            bad.ValueStatus = c.Defects > 0 ? StatusKind.Alarm : (StatusKind?)null;   // 하루 집계: 빨간 숫자만, 테두리 없음
            packed.Value = Judges.Qty(c.Packed);
            packed.Margin = new Padding(0);
            foreach (var card in new[] { started, op10, op20, good, bad, packed }) card.Status = StatusKind.Run;
            return new Control[] { started, op10, op20, good, bad, packed };
        }

        private void BuildOrders()
        {
            _orders.ClearInitialSelection = false;
            _orders.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _orders.Columns.Add("no", "작업지시");
            _orders.Columns.Add("part", "품번");
            _orders.Columns.Add("name", "품명");
            _orders.Columns.Add("qty", "지시(EA)");
            _orders.Columns.Add("good", "양품(EA)");
            _orders.Columns.Add("due", "납기");
            _orders.Columns.Add(new ApcLampColumn { HeaderText = "전송" });
            _orders.Columns.Add(new ApcIconColumn { HeaderText = "재전송", IconName = "icon_play", Width = S(80) });
            FinishColumns(_orders);
            foreach (var o in Source.TodayOrders())
            {
                object sent = o.Transmit == "전송됨" ? new ApcLampValue(StatusKind.Run, "전송됨")
                            : o.Transmit == "미전송" ? new ApcLampValue(StatusKind.Alarm, "미전송") : null;
                object icon = o.Transmit == "미전송" ? (object)true : null;
                _orders.Rows.Add(new ApcLampValue(o.State, o.StateWord), o.No, o.PartNo, o.PartName,
                    Judges.Qty(o.Qty), Judges.Qty(o.Good), Judges.Date(o.Due), sent, icon);
            }
            if (_orders.Rows.Count > 0) _orders.CurrentCell = _orders.Rows[0].Cells[1];
        }

        private void BuildBom()
        {
            _bom.Columns.Add("name", "자재");
            _bom.Columns.Add("code", "품번");
            _bom.Columns.Add("per", "소요(개/EA)");
            FinishColumns(_bom);
        }

        private void BuildSent()
        {
            _sent.Columns.Add("time", "시각");
            _sent.Columns.Add("no", "작업지시");
            _sent.Columns.Add("content", "전송 내용");
            _sent.Columns.Add("try", "시도");
            _sent.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            FinishColumns(_sent);
            foreach (var r in Source.TransmissionHistory())
            {
                StatusKind k = r[4] == "전송됨" ? StatusKind.Run : r[4] == "실패" ? StatusKind.Warn : StatusKind.Alarm;
                _sent.Rows.Add(r[0], r[1], r[2], r[3], new ApcLampValue(k, r[4]));
            }
        }

        private WorkOrderInfo SelectedOrder()
        {
            if (_orders.CurrentRow == null) return null;
            string no = (string)_orders.CurrentRow.Cells[1].Value;
            foreach (var o in Source.TodayOrders()) if (o.No == no) return o;
            return null;
        }

        private void ShowBom()
        {
            var order = SelectedOrder();
            _bom.Rows.Clear();
            if (order != null)
                foreach (var b in Source.Bom(order.No)) _bom.Rows.Add(b.Name, b.Code, b.PerUnit);
            ShowMain();
        }

        private void ShowMain()
        {
            if (Source.CurrentOrder != null)
            {
                _main.Text = "작업지시 마감";
                var gate = Source.CloseGate();
                _main.Enabled = gate.Allowed;
                ShowReason(_reason, gate);
                return;
            }
            _main.Text = "작업 시작";
            var sel = SelectedOrder();
            _main.Enabled = sel != null && sel.State == StatusKind.Stop;
            _reason.Text = _main.Enabled ? "" : "대기 중인 작업지시를 고르세요";
        }

        private void OnMain()
        {
            if (Source.CurrentOrder != null)
            {
                using (var dlg = new OrderCloseDialog(Source.CurrentOrder, Source.Counts(), Source.LotUsage(), Source.ClosedBoxes + 1, Source.CloseGate()))
                    if (dlg.ShowDialog(FindForm()) == DialogResult.OK) ApcDialog.Alert(FindForm(), "작업지시를 마감했습니다. MES로 실적을 보냅니다.");
                return;
            }
            StartSelected(false);
        }

        private void StartSelected(bool fromDoubleClick)
        {
            var order = SelectedOrder();
            var gate = Source.StartGate(order);
            if (order == null || order.State != StatusKind.Stop)
            {
                if (fromDoubleClick) ApcDialog.Warn(FindForm(), gate.Reason);
                return;
            }
            if (Source.CurrentOrder != null) { ApcDialog.Warn(FindForm(), gate.Reason); return; }
            using (var dlg = new StartCheckDialog(order, Source.ToolCalibratedOn, DateTime.Today, Source.LoadedLots().Count, Source.Bom(order.No).Count))
                dlg.ShowDialog(FindForm());
        }

        private void OnOrderCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || !(_orders.Columns[e.ColumnIndex] is ApcIconColumn)) return;
            if (!ApcIconColumn.IsEnabled(_orders.Rows[e.RowIndex].Cells[e.ColumnIndex])) return;
            ApcDialog.Alert(FindForm(), _orders.Rows[e.RowIndex].Cells[1].Value + " 실적을 다시 보냈습니다.");
        }
    }
}
