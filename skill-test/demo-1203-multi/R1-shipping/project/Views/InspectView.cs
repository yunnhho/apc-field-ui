using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ShipPalletCheck.Data;
using ShipPalletCheck.Dialogs;

namespace ShipPalletCheck.Views
{
    /// <summary>
    /// ① 출하 검수: 스캔 → 판정판(마지막 스캔 OK/NG) → [출하 마감] → 지시 정보 → 품목별 진행 → 최근 스캔.
    /// 박스 스캔은 현재 열린 팔레트에 적재로 기록된다.
    /// </summary>
    internal sealed class InspectView : ShipScreen
    {
        private const int MaxItemRows = 8;   // 한 지시에 품번 3~8개
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill, Text = "READY", Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcValueCard _deadline = Card("남은 시간", "");
        private readonly ApcValueCard _progress = Card("검수 박스", "박스");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcButton _close = Button("출하 마감", ApcButtonVariant.Primary, 130);
        private readonly Label _closeReason = Caption("");
        private readonly Label _hint = Caption("");
        private readonly ApcGrid _items = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcGrid _log = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public InspectView() : this(new SampleMainViewSource()) { }

        public InspectView(IMainViewSource source) : base("출하 검수", source, TabInspect, true)
        {
            _strip.SetItems("출하 지시", "납품처", "마감", "팔레트");
            _strip.Dock = DockStyle.None;
            _hint.Font = ApcTheme.GetFont();

            _items.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _items.Columns.Add("part", "품번");
            _items.Columns.Add("name", "품명");
            _items.Columns.Add("order", "지시 박스");
            _items.Columns.Add("done", "스캔 박스");
            _items.Columns.Add("left", "남은 박스");
            _items.Columns.Add("qty", "박스당 수량");
            _items.Columns.Add("kg", "박스 중량(kg)");
            ColumnStyle(_items, "name");

            _log.Columns.Add(new ApcLampColumn());
            _log.Columns.Add("time", "시각");
            _log.Columns.Add("code", "박스 라벨");
            _log.Columns.Add("part", "품번");
            _log.Columns.Add("pallet", "팔레트");
            _log.Columns.Add("content", "내용");
            ColumnStyle(_log, "content");
            _log.Columns["code"].Width = S(280);

            Reload();

            int itemsHeight = TitledHeight(ApcGrid.HeightForRows(MaxItemRows));
            Body.Controls.Add(Titled("최근 스캔 (거부 포함)", _log));
            Body.Controls.Add(Columns(itemsHeight, new Control[] { Titled("품목별 검수 진행", _items) }));
            Body.Controls.Add(Row(_strip, _close, _closeReason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _deadline, _progress }, new[] { 50f, 25f, 25f }));
            Body.Controls.Add(Row(Tabs, Caption("스캔"), ScanField, _hint));
            _close.Click += (s, e) => CloseShipment();   // 이벤트는 마지막에
        }

        private static void ColumnStyle(ApcGrid grid, string fillColumn)
        {
            grid.Columns[fillColumn].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            grid.Columns[fillColumn].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            grid.Columns[fillColumn].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        protected override void Reload()
        {
            ShipOrder order = Source.GetOrder();
            PalletInfo open = Source.GetOpenPallet();
            ShowJudge(order, Source.GetLastScan());
            ShowDeadline(_deadline, order);

            _progress.Status = order == null ? StatusKind.Stop : StatusKind.Run;
            _progress.Value = order == null ? "" : ShipRules.Count(order.ScannedBoxes);
            _progress.Footer = order == null ? "" : "지시 " + ShipRules.Count(order.OrderBoxes) + "박스 · 남음 " + ShipRules.Count(order.OrderBoxes - order.ScannedBoxes);

            _strip.SetValue("출하 지시", order == null ? "" : order.OrderNo);
            _strip.SetValue("납품처", order == null ? "" : order.CustomerName);
            _strip.SetValue("마감", order == null ? "" : order.DueTime.ToString("HH:mm") + " · " + order.Dock);
            _strip.SetValue("팔레트", open == null ? "" : open.PalletNo + " · " + open.BoxCount + "/" + ShipRules.MaxBoxesPerPallet + "박스");
            _strip.Width = _strip.PreferredWidth;

            _close.Enabled = order != null;
            _closeReason.Text = order == null ? "출하 지시 스캔 필요" : "";
            _hint.Text = order == null ? "출하 지시서 바코드를 스캔하세요" : open == null ? "팔레트를 스캔해 여세요" : "박스 라벨을 스캔하세요";

            ShowItems(order);
            ShowLog();
        }

        private void ShowJudge(ShipOrder order, ScanResult last)
        {
            if (last == null)
            {
                _judge.Text = "READY"; _judge.Status = StatusKind.Stop;
                _judge.SubText = order == null ? "출하 지시서 바코드를 스캔하세요" : "박스 라벨을 스캔하세요";
                return;
            }
            _judge.Text = last.Accepted ? "OK" : "NG";
            _judge.Status = last.Accepted ? StatusKind.Run : StatusKind.Alarm;
            _judge.SubText = last.Message;
        }

        private void ShowItems(ShipOrder order)
        {
            _items.Rows.Clear();
            if (order == null) return;
            foreach (ShipItem i in order.Items)
            {
                bool done = i.RemainingBoxes == 0, started = i.ScannedBoxes > 0;
                var state = done ? new ApcLampValue(StatusKind.Run, "완료")
                          : started ? new ApcLampValue(StatusKind.Warn, "진행") : new ApcLampValue(StatusKind.Stop, "대기");
                _items.Rows.Add(state, i.PartNo, i.Name, ShipRules.Count(i.OrderBoxes), ShipRules.Count(i.ScannedBoxes),
                    ShipRules.Count(i.RemainingBoxes), ShipRules.Count(i.QtyPerBox), ShipRules.Kg(i.BoxKg));
            }
        }

        private void ShowLog()
        {
            _log.Rows.Clear();
            foreach (ScanLogRow r in Source.GetScanLog())
                _log.Rows.Add(r.Accepted ? StatusKind.Run : StatusKind.Alarm, r.At.ToString("HH:mm:ss"), r.Code, r.PartNo, r.PalletNo, r.Content);
        }

        private void CloseShipment()
        {
            using (var dlg = new ShipCloseDialog(Source.GetShipCloseInfo(), Source.CloseShipment))
            {
                dlg.ShowDialog(FindForm());
            }
            Reload();
        }
    }
}
