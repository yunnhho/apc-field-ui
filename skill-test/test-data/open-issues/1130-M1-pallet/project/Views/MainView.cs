using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PalletPacker.Data;

namespace PalletPacker.Views
{
    /// <summary>메인 화면. 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).</summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const string BoxPrefix = "BX-";
        private const int SummaryRows = 3;
        private readonly IMainViewSource _source;
        private readonly WorkOrder _order;
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _close;
        private readonly Label _closeReason = Caption("");
        private readonly PalletBoard _board = new PalletBoard { Dock = DockStyle.Fill };
        private readonly Panel _boardCell;
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("포장 팔레트 적재")
        {
            _source = source;
            _order = source.GetWorkOrder();

            _scan.Width = S(320);
            _scan.Accepts = c => c.StartsWith(BoxPrefix);
            var strip = new ApcInfoStrip();
            strip.SetItems("품번", "고객사", "목표(박스)");
            strip.SetValue("품번", _order.PartNo);
            strip.SetValue("고객사", _order.Customer);
            strip.SetValue("목표(박스)", _order.TargetBoxes.ToString());
            strip.Dock = DockStyle.None;
            strip.Width = Math.Max(strip.PreferredWidth, S(560));

            _close = Button("팔레트 마감", ApcButtonVariant.Primary, 180);

            _grid.Columns.Add("item", "항목");
            for (int f = 1; f <= SampleMainViewSource.Floors; f++) _grid.Columns.Add("f" + f, f + "층");
            foreach (DataGridViewColumn c in _grid.Columns) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Height = ApcGrid.HeightForRows(SummaryRows);

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "적재"), new ApcLampValue(StatusKind.Warn, "다음 칸"), new ApcLampValue(StatusKind.Stop, "빈칸"));
            _boardCell = Titled("", _board, legend);

            Reload(null);

            Body.Controls.Add(_boardCell);
            var summary = Columns(TitledHeight(ApcGrid.HeightForRows(SummaryRows)), new Control[] { Titled("층별 요약", _grid) });
            summary.Dock = DockStyle.Bottom;
            Body.Controls.Add(summary);
            Body.Controls.Add(Row(_close, _closeReason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));
            Body.Controls.Add(Row(Caption("박스 스캔"), _scan, strip));

            _scan.Scanned += OnScanned;
            _close.Click += (s, e) => ClosePallet();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            var result = _source.ScanBox(e.Code);
            e.Accepted = result.Accepted;
            Reload(result);
            if (result.Accepted) { _scan.Clear(); return; }
            string message = result.Reason;
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));   // 스캔 처리 후 경고창
        }

        private void ClosePallet()
        {
            var pallet = _source.GetPallet();
            using (var dlg = new PalletCloseDialog(_order.PartNo, pallet.BoxCount, _order.TargetBoxes))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ClosePallet(dlg.PalletCode, dlg.EmployeeCode, dlg.TotalKg);
            }
            Reload(null);
            ApcDialog.Alert(FindForm(), "팔레트를 마감했습니다.");
        }

        /// <summary>팔레트 현황을 모든 구성 요소에 반영한다. 거부 결과가 있으면 판정판이 그 이유를 보인다.</summary>
        private void Reload(BoxScanResult rejected)
        {
            var pallet = _source.GetPallet();
            int target = _order.TargetBoxes, per = SampleMainViewSource.CellsPerFloor;
            bool full = pallet.BoxCount >= target;
            int floor = full ? SampleMainViewSource.Floors : pallet.BoxCount / per + 1;
            int inFloor = pallet.BoxCount - (floor - 1) * per;

            _boardCell.Text = floor + "층 · " + pallet.BoxCount + "/" + target + " 박스";
            _board.SetFilled(inFloor);

            if (rejected != null && !rejected.Accepted)
            {
                _judge.Status = StatusKind.Alarm; _judge.Text = "스캔 거부"; _judge.SubText = rejected.Reason;
            }
            else if (full)
            {
                _judge.Status = StatusKind.Run; _judge.Text = "적재 완료"; _judge.SubText = "팔레트를 마감하세요";
            }
            else
            {
                _judge.Status = StatusKind.Run; _judge.Text = floor + "층 " + (inFloor + 1) + "번 칸"; _judge.SubText = "박스 라벨을 스캔하세요";
            }

            _close.Enabled = full;
            _closeReason.Text = full ? "" : "박스 부족 · " + pallet.BoxCount + "/" + target;

            var state = new object[SampleMainViewSource.Floors + 1]; var count = new object[state.Length]; var time = new object[state.Length];
            state[0] = "상태"; count[0] = "박스 수"; time[0] = "완료 시각";
            for (int f = 1; f <= SampleMainViewSource.Floors; f++)
            {
                int boxes = Math.Max(0, Math.Min(per, pallet.BoxCount - (f - 1) * per));
                DateTime? done = pallet.FloorDoneAt[f - 1];
                state[f] = boxes == per ? "완료" : (f == floor ? "적재 중" : "대기");
                count[f] = boxes;
                time[f] = done.HasValue ? done.Value.ToString("HH:mm:ss") : "";
            }
            _grid.Rows.Clear();
            _grid.Rows.Add(state); _grid.Rows.Add(count); _grid.Rows.Add(time);
        }
    }
}
