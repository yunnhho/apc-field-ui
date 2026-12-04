using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CaliperMES.Data;
using CaliperMES.Dialogs;

namespace CaliperMES.Views
{
    /// <summary>② 자재 투입: LOT 스캔 + BOM 4종 투입 현황(잔량 경고) + 투입·교체 이력. 잔량이 남은 LOT 교체는 dialog.</summary>
    internal sealed class MaterialView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcGrid _bom = Ui.Grid("자재", "품번", "소요(개)", "현재 LOT", "@", "잔량(개)", "투입 시각", "유효기간");
        private readonly ApcButton _replace = Button("LOT 교체", ApcButtonVariant.Normal, 130);
        private readonly Label _replaceReason = Caption("표에서 자재를 고르세요");

        public MaterialView() : this(new SampleMainViewSource()) { }

        public MaterialView(IMainViewSource source) : base("자재 투입")
        {
            _source = source;
            _scan.Width = S(300);
            _scan.Accepts = c => !c.StartsWith("EMP-") && !c.StartsWith("CP2-");
            string block = source.MaterialBlockReason();
            _scan.Enabled = block == null;
            var scanReason = Caption(block ?? "선입선출 · 이전 LOT 잔량이 남으면 교체 dialog로");
            if (block != null) scanReason.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);

            _bom.Columns[4].HeaderText = "상태";
            _replace.Enabled = false;
            var history = Ui.Grid("시각", "자재", "LOT", "구분", "잔량(개)");
            foreach (string[] e in source.LotEvents()) history.Rows.Add(e[0], e[1], e[2], e[3], e[4]);

            Body.Controls.Add(Titled("투입·교체 이력", history));
            Body.Controls.Add(Columns(TitledHeight(ApcGrid.HeightForRows(4), true),
                new Control[] { Titled("투입 자재 (BOM 4종)", _bom, _replaceReason, _replace) }));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            Body.Controls.Add(Row(Caption("자재 LOT"), _scan, scanReason));

            Reload();
            _scan.Scanned += OnScanned;
            _bom.SelectionChanged += (s, e) => UpdateReplace();
            _bom.CellDoubleClick += (s, e) => { if (e.RowIndex >= 0) Replace(); };
            _replace.Click += (s, e) => Replace();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        private void Reload()
        {
            _bom.Rows.Clear();
            int loaded = 0;
            BomLine worst = null;
            foreach (BomLine b in _source.Bom())
            {
                bool none = b.Lot.Length == 0;
                StatusKind s = none ? StatusKind.Alarm : Spec.Remain(b.Remain);
                string word = none ? "미투입" : s == StatusKind.Alarm ? "소진" : s == StatusKind.Warn ? "잔량 부족" : "정상";
                if (!none) loaded++;
                if (s != StatusKind.Run && (worst == null || (WordRank(s) > WordRank(Verdict(worst))))) worst = b;
                int i = _bom.Rows.Add(b.Material, b.Code, b.PerUnit.ToString(), b.Lot, new ApcLampValue(s, word), none ? "" : Spec.Qty(b.Remain),
                    b.LoadedAt.HasValue ? Ui.Time(b.LoadedAt.Value) : "", b.Expiry.HasValue ? b.Expiry.Value.ToString("yyyy-MM-dd") : "");
                if (!none) Ui.Mark(_bom.Rows[i].Cells[5], s);
            }
            string total = "투입 " + loaded + "/" + _source.Bom().Count;
            if (_source.MaterialBlockReason() != null) { _judge.Text = "대기"; _judge.Status = StatusKind.Stop; _judge.SubText = _source.MaterialBlockReason(); return; }
            _judge.Text = total;
            if (worst == null) { _judge.Status = StatusKind.Run; _judge.SubText = "LOT를 스캔하세요"; return; }
            StatusKind ws = Verdict(worst);
            _judge.Status = ws;
            _judge.SubText = worst.Material + (worst.Lot.Length == 0 ? " 미투입" : " 잔량 " + Spec.Qty(worst.Remain) + "개 · " + (ws == StatusKind.Alarm ? "조립 막힘" : "곧 소진"));
        }

        private static StatusKind Verdict(BomLine b) { return b.Lot.Length == 0 ? StatusKind.Alarm : Spec.Remain(b.Remain); }
        private static int WordRank(StatusKind s) { return s == StatusKind.Alarm ? 2 : s == StatusKind.Warn ? 1 : 0; }

        private void UpdateReplace()
        {
            bool picked = _bom.CurrentRow != null;
            _replace.Enabled = picked && _source.Started;
            _replaceReason.Text = picked ? "" : "표에서 자재를 고르세요";
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string reject = _source.LoadLot(e.Code);
            if (reject != null) { e.Accepted = false; Ui.WarnAfter(this, reject); return; }
            Reload();
        }

        private void Replace()
        {
            if (_bom.CurrentRow == null) return;
            BomLine line = _source.Bom()[_bom.CurrentRow.Index];
            using (var dlg = new LotReplaceDialog(line))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ReplaceLot(line.Material, dlg.NewLot, dlg.Reason, dlg.Supervisor);
                Reload();
            }
        }
    }
}
