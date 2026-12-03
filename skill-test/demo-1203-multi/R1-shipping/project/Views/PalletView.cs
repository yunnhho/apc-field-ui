using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using ShipPalletCheck.Data;
using ShipPalletCheck.Dialogs;

namespace ShipPalletCheck.Views
{
    /// <summary>
    /// ② 팔레트 적재·계량: 스캔 → 판정판(저울 판정) + 중량 카드 → [팔레트 마감] → 팔레트 정보 → 표 2개 → 적재 도식.
    /// 저울은 1초마다 읽는다(RS-232 송신 주기).
    /// </summary>
    internal sealed class PalletView : ShipScreen
    {
        private const int ScalePollMs = 1000;
        private const int TableRows = 8;   // 한 팔레트에 품번 최대 8개, 한 지시의 팔레트도 같은 칸 수로 맞춘다
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill, Text = "READY", Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcValueCard _calc = Card("계산 중량", "kg");
        private readonly ApcValueCard _measured = Card("실측 중량", "kg");
        private readonly ApcValueCard _diff = Card("중량 차이", "%");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcButton _close = Button("팔레트 마감", ApcButtonVariant.Primary, 150);
        private readonly Label _closeReason = Caption("");
        private readonly Label _hint = Caption("");
        private readonly ApcGrid _parts = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly ApcGrid _pallets = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly PalletBoard _board = new PalletBoard();
        private readonly Timer _scaleTimer = new Timer { Interval = ScalePollMs };
        private bool _canClose;

        public PalletView() : this(new SampleMainViewSource()) { }

        public PalletView(IMainViewSource source) : base("팔레트 적재·계량", source, TabPallet, true)
        {
            _strip.SetItems("팔레트", "납품처", "박스", "단");
            _strip.Dock = DockStyle.None;
            _hint.Font = ApcTheme.GetFont();

            _parts.Columns.Add("part", "품번");
            _parts.Columns.Add("name", "품명");
            _parts.Columns.Add("boxes", "적재 박스");
            _parts.Columns.Add("kg", "박스 중량 합(kg)");
            _parts.Columns["name"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _parts.Columns["name"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            _parts.Columns["name"].HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleLeft;

            _pallets.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _pallets.Columns.Add("no", "팔레트");
            _pallets.Columns.Add("boxes", "박스 수");
            _pallets.Columns.Add("calc", "계산 중량(kg)");
            _pallets.Columns.Add("measured", "실측 중량(kg)");
            _pallets.Columns.Add("diff", "차이(%)");
            _pallets.Columns.Add("label", "라벨 발행");
            foreach (DataGridViewColumn c in _pallets.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            Reload();

            int tableHeight = TitledHeight(ApcGrid.HeightForRows(TableRows));
            Body.Controls.Add(Titled("적재 현황 · 번호는 적재 순서", _board,
                Legend()));
            Body.Controls.Add(Columns(tableHeight, new Control[] { Titled("품번별 적재", _parts), Titled("이 지시의 팔레트", _pallets) }, new[] { 40f, 60f }));
            Body.Controls.Add(Row(_strip, _close, _closeReason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _calc, _measured, _diff }, new[] { 40f, 20f, 20f, 20f }));
            Body.Controls.Add(Row(Tabs, Caption("스캔"), ScanField, _hint));

            _close.Click += (s, e) => ClosePallet();
            _scaleTimer.Tick += (s, e) => Reload();
            _scaleTimer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _scaleTimer.Dispose();
            base.Dispose(disposing);
        }

        private static ApcStatusLegend Legend()
        {
            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "적재됨"), new ApcLampValue(StatusKind.Warn, "다음 자리"), new ApcLampValue(StatusKind.Stop, "빈 자리"));
            return legend;
        }

        protected override void Reload()
        {
            ShipOrder order = Source.GetOrder();
            PalletInfo open = Source.GetOpenPallet();
            ScaleReading scale = Source.ReadScale();
            ShowWeight(open, scale);

            int layer = open == null ? 0 : Math.Min(ShipRules.PalletLayers, open.BoxCount / ShipRules.PalletColumns + 1);
            _strip.SetValue("팔레트", open == null ? "" : open.PalletNo);
            _strip.SetValue("납품처", open == null ? "" : open.CustomerName);
            _strip.SetValue("박스", open == null ? "" : open.BoxCount + " / " + ShipRules.MaxBoxesPerPallet);
            _strip.SetValue("단", open == null ? "" : layer + " / " + ShipRules.PalletLayers);
            _strip.Width = _strip.PreferredWidth;

            _hint.Text = order == null ? "출하 지시는 ① 화면에서 스캔" : open == null ? "팔레트를 스캔해 여세요" : open.BoxCount >= ShipRules.MaxBoxesPerPallet ? "팔레트가 가득 찼습니다" : "박스 라벨을 스캔하세요";
            _board.Show(open);
            ShowParts(open);
            ShowPallets(open, scale);
        }

        private void ShowWeight(PalletInfo open, ScaleReading scale)
        {
            _canClose = false;
            if (open == null)
            {
                _judge.Text = "READY"; _judge.Status = StatusKind.Stop; _judge.SubText = "팔레트 바코드를 스캔하세요";
                foreach (ApcValueCard c in new[] { _calc, _measured, _diff }) { c.Value = ""; c.Footer = ""; c.Status = StatusKind.Stop; c.ValueStatus = null; }
                _closeReason.Text = "열린 팔레트 없음"; _close.Enabled = false;
                return;
            }
            decimal calc = open.CalcKg;
            decimal diff = ShipRules.DiffPercent(scale.Kg, calc);
            bool unstable = !scale.Stable && scale.UnstableSeconds >= ShipRules.UnstableSecondsLimit;
            bool ok = ShipRules.WeightOk(scale.Kg, calc);

            _calc.Value = ShipRules.Kg(calc); _calc.Status = StatusKind.Run;
            _calc.Footer = "박스 " + open.BoxCount + "개 · 빈 팔레트 " + ShipRules.Kg(ShipRules.EmptyPalletKg);
            _measured.Value = ShipRules.Kg(scale.Kg); _measured.Status = unstable ? StatusKind.Warn : StatusKind.Run;
            _measured.Footer = unstable ? "불안정 " + scale.UnstableSeconds + "초" : "저울 안정";
            _diff.Value = ShipRules.SignedPct(diff); _diff.Status = ShipRules.WeightStatus(scale.Kg, calc);
            _diff.Footer = "허용 " + ShipRules.Tolerance;

            if (unstable)
            {
                _judge.Text = "저울 불안정"; _judge.Status = StatusKind.Warn;
                _judge.SubText = "안정 신호 대기 · 안정되면 마감";
                _closeReason.Text = "저울 불안정 " + scale.UnstableSeconds + "초";
            }
            else if (!ok)
            {
                _judge.Text = "중량 NG"; _judge.Status = StatusKind.Alarm;
                _judge.SubText = "허용 " + ShipRules.Tolerance + " % 밖 · 박스 재검수";
                _closeReason.Text = "중량 차이 " + ShipRules.SignedPct(diff) + " % · 재검수 필요";
            }
            else
            {
                _judge.Text = "중량 OK"; _judge.Status = StatusKind.Run;
                _judge.SubText = "차이 " + ShipRules.SignedPct(diff) + " % · 마감 가능";
                _closeReason.Text = "";
            }
            _canClose = !unstable && ok && open.BoxCount > 0;
            if (open.BoxCount == 0) _closeReason.Text = "적재한 박스 없음";
            _close.Enabled = _canClose;
        }

        private void ShowParts(PalletInfo open)
        {
            _parts.Rows.Clear();
            if (open == null) return;
            foreach (var g in open.BoxPartNos.GroupBy(p => p).OrderBy(g => g.Key))
                _parts.Rows.Add(g.Key, open.NameByPart[g.Key], ShipRules.Count(g.Count()), ShipRules.Kg(g.Count() * open.BoxKgByPart[g.Key]));
        }

        private void ShowPallets(PalletInfo open, ScaleReading scale)
        {
            _pallets.Rows.Clear();
            foreach (PalletInfo p in Source.GetPallets())
            {
                decimal kg = p.Closed ? p.MeasuredKg.Value : scale.Kg;
                decimal diff = ShipRules.DiffPercent(kg, p.CalcKg);
                var lamp = p.Closed ? new ApcLampValue(StatusKind.Run, "마감") : new ApcLampValue(StatusKind.Warn, "적재 중");
                int row = _pallets.Rows.Add(lamp, p.PalletNo, ShipRules.Count(p.BoxCount), ShipRules.Kg(p.CalcKg), ShipRules.Kg(kg),
                    ShipRules.SignedPct(diff), p.LabelTime.HasValue ? p.LabelTime.Value.ToString("HH:mm:ss") : "");
                if (!ShipRules.WeightOk(kg, p.CalcKg))
                {
                    var cell = _pallets.Rows[row].Cells["diff"];
                    cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                    cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
                }
            }
        }

        private void ClosePallet()
        {
            PalletInfo open = Source.GetOpenPallet();
            if (open == null) return;
            using (var dlg = new PalletCloseDialog(open, Source.ReadScale(), Source.ClosePallet, Source.ReprintLabel))
            {
                dlg.ShowDialog(FindForm());
            }
            Reload();
        }
    }
}
