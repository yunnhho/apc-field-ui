using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RubberWeighing.Data;

namespace RubberWeighing.Views
{
    /// <summary>원료 계량 화면. 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).</summary>
    internal sealed class MainView : ApcTemplateView
    {
        // 진행 막대 눈금 = 목표 ±5 % 구간(허용 구간이 가운데에 보이게)
        private const double BarSpan = 0.05;

        private readonly IMainViewSource _source;
        private readonly ApcScanBox _scan = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("ML-") };
        private readonly ApcInfoStrip _batch = new ApcInfoStrip();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _confirm = Button("계량 확정", ApcButtonVariant.Primary, 200);
        private readonly Label _reason = Caption("");
        private readonly ApcBar _bar = new ApcBar { Dock = DockStyle.Fill };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false, FillRows = true };
        private Panel _barCell;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("원료 계량")
        {
            _source = source;

            _scan.Width = S(300);
            _batch.SetItems("레시피", "배치 번호", "배치 진행");
            _batch.SetValue("레시피", source.RecipeName);
            _batch.SetValue("배치 번호", source.BatchNo);
            _batch.Dock = DockStyle.None;

            _grid.Columns.Add("no", "순번");
            _grid.Columns.Add("name", "원료명");
            _grid.Columns.Add("target", "목표(kg)");
            _grid.Columns.Add("actual", "실측(kg)");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            _barCell = Titled("현재 원료 계량 진행", _bar);

            // Fill 먼저, 그다음 아래 줄부터 위로
            Body.Controls.Add(Titled("원료 순서", _grid));
            Body.Controls.Add(Columns(TitledHeight(S(52)), new Control[] { _barCell }));
            Body.Controls.Add(Row(_confirm, _reason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));
            Body.Controls.Add(Row(Caption("원료 LOT"), _scan, _batch));

            Reload();
            _batch.Width = _batch.PreferredWidth;

            _scan.Scanned += (s, e) => OnLotScanned(e);
            _confirm.Click += (s, e) => OnConfirm();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        private void OnLotScanned(ScanEventArgs e)
        {
            int idx = _source.CurrentIndex;
            if (idx >= _source.Materials.Count)
            {
                e.Accepted = false;
                WarnAfterScan("계량할 원료가 남아 있지 않습니다");
                return;
            }
            string reason;
            if (!WeighRules.CheckLot(e.Code, _source.Materials[idx], out reason))
            {
                e.Accepted = false;
                WarnAfterScan(reason);
                return;
            }
            _source.RegisterLot(e.Code);
            Reload();
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke(new MethodInvoker(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void OnConfirm()
        {
            int idx = _source.CurrentIndex;
            if (idx >= _source.Materials.Count || _source.CurrentLot == null) return;
            var line = _source.Materials[idx];
            decimal actual = _source.ReadScale();
            if (WeighRules.Judge(line.Target, actual) != WeighVerdict.Within) return;
            using (var dlg = new WeighConfirmDialog(line, actual))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.Confirm(actual, dlg.Badge);
            }
            Reload();
        }

        private void Reload()
        {
            int total = _source.Materials.Count, idx = _source.CurrentIndex;
            _batch.SetValue("배치 진행", idx + " / " + total + " 완료");
            if (idx >= total) { ShowDone(); }
            else { ShowCurrent(_source.Materials[idx]); }
            FillGrid();
        }

        private void ShowDone()
        {
            _judge.Text = "완료";
            _judge.Status = StatusKind.Run;
            _judge.SubText = "원료 " + _source.Materials.Count + "종 계량 완료 · " + _source.BatchNo;
            _scan.Text = "";
            _confirm.Enabled = false;
            SetReason("", false);
            _bar.Value = double.NaN;
            _bar.Text = "";
            _barCell.Text = "현재 원료 계량 진행";
        }

        private void ShowCurrent(MaterialLine line)
        {
            decimal low = WeighRules.Low(line.Target), high = WeighRules.High(line.Target);
            string range = line.Name + " 목표 " + WeighRules.Weight(line.Target, line.Target) + " kg · 허용 "
                + WeighRules.Weight(line.Target, low) + " ~ " + WeighRules.Weight(line.Target, high);
            _barCell.Text = line.Name + " 계량 진행";
            _bar.Minimum = (double)line.Target * (1 - BarSpan);
            _bar.Maximum = (double)line.Target * (1 + BarSpan);
            _bar.BandLow = (double)low;
            _bar.BandHigh = (double)high;
            _bar.Reference = (double)line.Target;
            _scan.Text = _source.CurrentLot ?? "";

            if (_source.CurrentLot == null)
            {
                _judge.Text = "LOT 스캔";
                _judge.Status = StatusKind.Stop;
                _judge.SubText = line.Name + " 원료 LOT을 스캔하세요 · 목표 " + WeighRules.Weight(line.Target, line.Target) + " kg";
                _bar.Value = double.NaN;
                _bar.Text = "";
                _bar.Status = StatusKind.Stop;
                _confirm.Enabled = false;
                SetReason("LOT 스캔 필요", false);
                return;
            }

            decimal w = _source.ReadScale();
            var verdict = WeighRules.Judge(line.Target, w);
            string wText = WeighRules.Weight(line.Target, w);
            StatusKind kind = verdict == WeighVerdict.Within ? StatusKind.Run : verdict == WeighVerdict.Over ? StatusKind.Alarm : StatusKind.Stop;
            _judge.Text = wText + " kg";
            _judge.Status = kind;
            _judge.SubText = range;
            _bar.Value = (double)w;
            _bar.Text = wText;
            _bar.Status = kind;
            _confirm.Enabled = verdict == WeighVerdict.Within;
            SetReason(verdict == WeighVerdict.Over ? "허용 상한 초과 · 확정 불가"
                    : verdict == WeighVerdict.Under ? "허용 하한 미만 · 확정 불가" : "", verdict == WeighVerdict.Over);
        }

        private void SetReason(string text, bool alarm)
        {
            _reason.Text = text;
            _reason.ForeColor = alarm ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        private void FillGrid()
        {
            _grid.Rows.Clear();
            int idx = _source.CurrentIndex;
            for (int i = 0; i < _source.Materials.Count; i++)
            {
                var line = _source.Materials[i];
                decimal? actual = _source.GetActual(i);
                bool live = i == idx && _source.CurrentLot != null;
                if (live) actual = _source.ReadScale();
                bool over = live && WeighRules.Judge(line.Target, actual.Value) == WeighVerdict.Over;
                ApcLampValue state = i < idx ? new ApcLampValue(StatusKind.Run, "OK")
                                   : i == idx ? new ApcLampValue(over ? StatusKind.Alarm : StatusKind.Warn, over ? "초과" : "계량 중")
                                   : new ApcLampValue(StatusKind.Stop, "대기");
                _grid.Rows.Add(i + 1, line.Name, WeighRules.Weight(line.Target, line.Target),
                    actual.HasValue ? WeighRules.Weight(line.Target, actual.Value) : "", state);
                if (over)
                {
                    var cell = _grid.Rows[i].Cells[3];
                    cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                    cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
                }
            }
            if (idx < _source.Materials.Count) _grid.CurrentCell = _grid.Rows[idx].Cells[1];
        }
    }
}
