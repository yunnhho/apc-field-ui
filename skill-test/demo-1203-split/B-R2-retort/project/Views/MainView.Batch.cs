using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RetortBatchRecorder.Data;
using RetortBatchRecorder.Logic;

namespace RetortBatchRecorder.Views
{
    // 왼쪽 열: 배치 투입(호기 선택 → 카트 스캔 → 배치 시작) + 오늘 이벤트
    internal sealed partial class MainView
    {
        private readonly ApcComboBox _target = new ApcComboBox { Width = 170 };
        private readonly ApcScanBox _scan = new ApcScanBox { Width = 230 };
        private readonly ApcButton _start = Button("▶ 배치 시작", ApcButtonVariant.Primary, 170);
        private readonly Label _reason = Caption("");
        private readonly ApcGrid _cartGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcGrid _eventGrid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly List<CartInfo> _staged = new List<CartInfo>();
        private string _scanMessage = "";   // 마지막 스캔 거부 사유(성공하면 지운다)
        private bool _rebuildingTarget;

        private Control BuildLeft()
        {
            _target.Width = S(170);
            _scan.Width = S(230);
            _start.Click += (s, e) => StartBatch();

            _cartGrid.Columns.Add("cart", "카트");
            _cartGrid.Columns.Add("lot", "생산 Lot");
            _cartGrid.Columns.Add("product", "제품");
            _cartGrid.Columns.Add("qty", "수량");
            _cartGrid.Columns.Add("elapsed", "충전 후(분)");
            FixedWidth(_cartGrid, "cart", 90); FixedWidth(_cartGrid, "lot", 110); FixedWidth(_cartGrid, "qty", 80); FixedWidth(_cartGrid, "elapsed", 110);
            LongTextColumn(_cartGrid, "product");

            _eventGrid.Columns.Add(new ApcLampColumn());
            _eventGrid.Columns.Add("start", "시작");
            _eventGrid.Columns.Add("end", "종료");
            _eventGrid.Columns.Add("unit", "호기");
            _eventGrid.Columns.Add("text", "내용");
            FixedWidth(_eventGrid, "start", 170); FixedWidth(_eventGrid, "end", 90); FixedWidth(_eventGrid, "unit", 70);
            LongTextColumn(_eventGrid, "text");
            foreach (EventRecord e in _source.GetRecentEvents())
                _eventGrid.Rows.Add(e.AlarmLevel ? StatusKind.Alarm : StatusKind.Warn, e.Start.ToString("yyyy-MM-dd HH:mm:ss"),
                    e.End.HasValue ? e.End.Value.ToString("HH:mm:ss") : "", e.Unit + "호기", e.Item + " · " + e.ValueText);

            var clear = Button("목록 비우기", ApcButtonVariant.Normal, 130);
            clear.Click += (s, e) => { _staged.Clear(); _scanMessage = ""; ShowStaged(); UpdateInputState(); };
            var history = Button("배치 기록 조회", ApcButtonVariant.Normal, 150);
            history.Click += (s, e) => OpenHistory();

            var panel = new Panel { Dock = DockStyle.Fill };
            panel.Padding = new Padding(0, 0, S(12), 0);
            panel.Controls.Add(Titled("최근 이벤트", _eventGrid, history));
            panel.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(SlotRows), true), new Control[] { Titled("투입 카트 (최대 " + BatchRules.MaxCarts + "대)", _cartGrid, clear) }));
            panel.Controls.Add(Row(_start, _reason));
            panel.Controls.Add(Row(Caption("투입 호기"), _target, Caption("카트"), _scan));
            var title = SectionTitle("배치 투입");
            title.Dock = DockStyle.Top;
            panel.Controls.Add(title);
            return panel;
        }

        private const int SlotRows = BatchRules.MaxCarts;

        private static void FixedWidth(ApcGrid g, string name, int px)
        {
            g.Columns[name].Width = ApcTheme.Px(px);
        }

        private static void LongTextColumn(ApcGrid g, string name)
        {
            g.Columns[name].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            g.Columns[name].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        // 호기 목록: "n호기 · 단계". 다시 그려도 선택과 카트 목록은 그대로(이벤트 막음)
        private void RefreshTargetItems()
        {
            _rebuildingTarget = true;
            int keep = _target.SelectedIndex;
            _target.Items.Clear();
            int firstStandby = 0;
            for (int i = _units.Count - 1; i >= 0; i--) if (_units[i].Stage == Stage.Standby) firstStandby = i;
            foreach (UnitSnapshot u in _units) _target.Items.Add(u.Unit + "호기 · " + BatchRules.StageText(u.Stage));
            _target.SelectedIndex = keep >= 0 ? keep : firstStandby;
            _rebuildingTarget = false;
        }

        private UnitSnapshot TargetUnit()
        {
            return _units[Math.Max(0, _target.SelectedIndex)];
        }

        private void LoadStaged()
        {
            if (_rebuildingTarget) return;
            _staged.Clear();
            _staged.AddRange(_source.GetStagedCarts(TargetUnit().Unit));
            _scanMessage = "";
            ShowStaged();
        }

        private void ShowStaged()
        {
            _cartGrid.Rows.Clear();
            foreach (CartInfo c in _staged)
                _cartGrid.Rows.Add(c.Cart, c.Lot, c.ProductName, BatchRules.Qty(c.Qty), ElapsedMinutes(c));
        }

        private int ElapsedMinutes(CartInfo c)
        {
            return (int)Math.Floor((_source.Now - c.FillEnd).TotalMinutes);
        }

        // 스캔 칸·시작 버튼이 지금 되는지 + 막힌 이유를 글로(버튼 옆)
        private void UpdateInputState()
        {
            if (_rebuildingTarget) return;
            UnitSnapshot u = TargetUnit();
            bool standby = u.Stage == Stage.Standby;
            _scan.Enabled = standby;
            string text; bool alarm = false;
            if (!standby)
            {
                text = u.Unit + "호기 " + BatchRules.StageText(u.Stage) + " 중 · 대기 중인 호기를 고르세요";
                _start.Enabled = false;
            }
            else if (_staged.Count == 0)
            {
                text = _scanMessage.Length > 0 ? _scanMessage : "카트 스캔 필요 · 0/" + BatchRules.MaxCarts;
                alarm = _scanMessage.Length > 0;
                _start.Enabled = false;
            }
            else
            {
                text = _scanMessage;
                alarm = _scanMessage.Length > 0;
                _start.Enabled = true;
            }
            _reason.Text = text;
            _reason.ForeColor = alarm ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void OnCartScanned(object sender, ScanEventArgs e)
        {
            if (TargetUnit().Stage != Stage.Standby) { e.Accepted = false; return; }
            string reject = Evaluate(e.Code);
            if (reject != null)
            {
                e.Accepted = false;
                _scanMessage = reject;
                UpdateInputState();
                BeginInvoke((Action)(() => ApcDialog.Warn(FindForm(), reject)));   // 스캔 처리가 끝난 뒤 경고창
                return;
            }
            _staged.Add(_source.FindCart(e.Code));
            _scanMessage = "";
            ShowStaged();
            UpdateInputState();
        }

        private string Evaluate(string code)
        {
            if (!BatchRules.IsCartCode(code)) return code + " 거부 · 카트 바코드가 아닙니다 (CT-0000)";
            CartInfo cart = _source.FindCart(code);
            if (cart == null) return code + " 거부 · 등록되지 않은 카트";
            return BatchRules.RejectReason(cart, _staged, _source.Now);
        }

        private void StartBatch()
        {
            UnitSnapshot u = TargetUnit();
            if (u.Stage != Stage.Standby || _staged.Count == 0) return;   // 버튼이 막힌 조건과 같다
            string message = u.Unit + "호기 배치를 시작할까요? 카트 " + _staged.Count + "대 · " + _staged[0].ProductName;
            if (!ApcDialog.Confirm(FindForm(), message, "시작", ApcButtonVariant.Primary)) return;
            _source.StartBatch(u.Unit, _staged);
            _staged.Clear();
            _scanMessage = "";
            ShowStaged();
            _selected = u.Unit - 1;
            ShowAll();
        }
    }
}
