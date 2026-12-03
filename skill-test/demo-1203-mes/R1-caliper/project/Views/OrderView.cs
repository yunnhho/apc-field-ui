using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>① 작업지시: 진행 판정판 → 마감(Primary) → 진행 수치 카드 → 오늘 작업지시 목록 + BOM. 작업 시작·마감은 dialog.</summary>
    internal sealed class OrderView : MesView
    {
        private const int ColTransmit = 6, ColResend = 7, OrderRows = 8;
        private readonly ApcGrid _orders = NewGrid();
        private readonly ApcGrid _bom = NewGrid();
        private readonly ApcButton _start = Button("작업 시작", ApcButtonVariant.Normal);
        private readonly Label _startReason = Caption("");
        private readonly WorkOrderRow _current;

        public OrderView() : this(new SampleMainViewSource()) { }

        public OrderView(IMainViewSource source) : base("작업지시", source)
        {
            _current = source.CurrentOrder();
            var progress = source.Progress();

            var judge = new ApcJudgePanel { Dock = DockStyle.Fill };
            if (_current == null)
            {
                judge.Text = "대기"; judge.Status = StatusKind.Stop; judge.SubText = "작업지시를 골라 작업을 시작하세요";
            }
            else
            {
                judge.Text = "진행 중"; judge.Status = StatusKind.Run;
                judge.SubText = "양품 " + Rules.Count(progress.Good) + " / " + Rules.Count(_current.Qty) + " EA · 납기 " + Rules.Date(_current.Due);
            }

            string closeBlock = _current == null ? "진행 중인 작업지시 없음" : Rules.CloseBlock(progress.OpenBox, progress.OpenDefects);
            var close = Button("작업지시 마감", ApcButtonVariant.Primary, 160);
            close.Enabled = closeBlock == null;
            close.Click += (s, e) => CloseOrder();
            var closeReason = Caption(closeBlock ?? "");

            var top = BuildTopCards(progress, judge);
            BuildOrderGrid(source);
            BuildBomGrid(source);
            _orders.FillRows = true;
            _start.Enabled = false;
            _startReason.Text = _current == null ? "목록에서 대기 작업지시를 고르세요" : "진행 중 " + _current.Id + " · 먼저 마감";
            _start.Click += (s, e) => StartOrder();
            _orders.SelectionChanged += (s, e) => UpdateStart();
            _orders.CellClick += OnOrderCellClick;

            int qty = _current == null ? 1 : _current.Qty;
            var bars = new StageBars(new[] { "투입", "OP10 완료", "OP20 완료", "양품 (OP30 OK)", "포장" },
                new[] { progress.Started, progress.Op10Ok, progress.Op20Ok, progress.Good, progress.Packed }, qty);

            Body.Controls.Add(FillColumns(new Control[]
            {
                Titled("오늘 작업지시", _orders, _startReason, _start),
                Titled("BOM · " + (_current == null ? "" : _current.PartNo), _bom),
            }, new[] { 68f, 32f }));
            var barsRow = Columns(TitledHeight(StageBars.HeightFor(bars.RowCount)), new Control[] { Titled("진행 · 지시 수량 " + Rules.Count(qty) + " EA 기준", bars) });
            barsRow.Dock = DockStyle.Bottom;   // Fill 표 아래의 고정 높이 줄
            Body.Controls.Add(barsRow);
            Body.Controls.Add(Row(close, closeReason));
            Body.Controls.Add(Columns(S(140), top, new[] { 46f, 18f, 18f, 18f }));
            AddOrderHeader();
        }

        /// <summary>판정판과 같은 줄의 카드: 불량·폐기(하루 집계, 글자색만), 현재 시간대 실적(목표 80 % 미만 경고).</summary>
        private static Control[] BuildTopCards(OrderProgress p, ApcJudgePanel judge)
        {
            var ng = Card("불량 (이 작업지시)", "EA", ""); ShowCount(ng, p.Ng, true);
            var discarded = Card("폐기", "EA", ""); discarded.Value = Rules.Count(p.Discarded); discarded.Status = StatusKind.Run;
            var hour = Card("현재 시간대 실적", "EA", "목표 " + Rules.HourlyTarget + " · " + Rules.Pct(100.0 * p.HourDone / Rules.HourlyTarget) + " %");
            hour.Value = Rules.Count(p.HourDone);
            hour.Status = Rules.HourlyLow(p.HourDone) ? StatusKind.Warn : StatusKind.Run;
            hour.Margin = new Padding(0);
            judge.Margin = new Padding(0, 0, S(12), 0);
            return new Control[] { judge, ng, discarded, hour };
        }

        private void BuildOrderGrid(IMainViewSource source)
        {
            _orders.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _orders.Columns.Add("id", "작업지시");
            _orders.Columns.Add("part", "품번");
            _orders.Columns.Add("name", "품명");
            _orders.Columns.Add("qty", "지시(EA)");
            _orders.Columns.Add("due", "납기");
            _orders.Columns.Add(new ApcLampColumn { HeaderText = "실적 전송" });
            _orders.Columns.Add(new ApcIconColumn { HeaderText = "재전송", IconName = "icon_reset" });
            FillShortColumns(_orders);
            foreach (var o in source.TodayOrders())
                _orders.Rows.Add(new ApcLampValue(OrderKind(o.State), o.State), o.Id, o.PartNo, o.PartName, Rules.Count(o.Qty), Rules.Date(o.Due),
                    TransmitCell(o.Transmit), ResendCell(o.Transmit));
        }

        private static StatusKind OrderKind(string state)
        {
            return state == "진행" ? StatusKind.Run : state == "대기" ? StatusKind.Stop : StatusKind.Info;
        }

        private static object TransmitCell(string transmit)
        {
            if (transmit.Length == 0) return null;
            return new ApcLampValue(transmit == "전송됨" ? StatusKind.Run : StatusKind.Alarm, transmit);
        }

        private static object ResendCell(string transmit)
        {
            return transmit == "미전송" ? (object)true : transmit == "전송됨" ? (object)false : "";
        }

        private void BuildBomGrid(IMainViewSource source)
        {
            _bom.FillRows = true;
            _bom.Columns.Add("code", "품번");
            _bom.Columns.Add("name", "자재");
            _bom.Columns.Add("per", "소요(개/대)");
            FillShortColumns(_bom);
            foreach (var b in source.Bom()) _bom.Rows.Add(b.Code, b.Name, b.PerUnit);
        }

        private WorkOrderRow Selected()
        {
            if (_orders.CurrentRow == null) return null;
            string id = Convert.ToString(_orders.CurrentRow.Cells[1].Value);
            foreach (var o in Source.TodayOrders()) if (o.Id == id) return o;
            return null;
        }

        private void UpdateStart()
        {
            var sel = Selected();
            bool free = _current == null;
            _start.Enabled = free && sel != null && sel.State == "대기";
            _startReason.Text = !free ? "진행 중 " + _current.Id + " · 먼저 마감"
                : sel == null ? "목록에서 대기 작업지시를 고르세요"
                : sel.State == "대기" ? "" : "마감된 작업지시 · 시작 불가";
        }

        private void StartOrder()
        {
            var sel = Selected();
            if (sel == null) return;
            using (var dlg = new StartCheckDialog(sel, Source.ToolCalibrationDate(), Source.Now()) { WorkerName = Source.WorkerName })
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    ApcDialog.Alert(FindForm(), sel.Id + " 작업을 시작했습니다 · 작업자 " + dlg.Badge);
        }

        private void CloseOrder()
        {
            using (var dlg = new OrderCloseDialog(_current, Source.Progress(), Source.LotUsage()) { WorkerName = Source.WorkerName })
                if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    ApcDialog.Alert(FindForm(), _current.Id + " 마감 · MES 실적 전송을 요청했습니다.");
        }

        private void OnOrderCellClick(object sender, DataGridViewCellEventArgs e)
        {
            if (e.RowIndex < 0 || e.ColumnIndex != ColResend) return;
            var row = _orders.Rows[e.RowIndex];
            if (!ApcIconColumn.IsEnabled(row.Cells[ColResend])) return;
            if (!ApcDialog.Confirm(FindForm(), Convert.ToString(row.Cells[1].Value) + " 실적을 MES로 다시 전송할까요?", "재전송", ApcButtonVariant.Primary)) return;
            row.Cells[ColTransmit].Value = new ApcLampValue(StatusKind.Run, "전송됨");
            row.Cells[ColResend].Value = false;
        }
    }
}
