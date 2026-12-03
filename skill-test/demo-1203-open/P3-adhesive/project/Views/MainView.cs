using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using AdhesiveMixWeigh.Data;

namespace AdhesiveMixWeigh.Views
{
    /// <summary>메인 화면: 라벨 스캔 → 판정판 → [배합 완료] → 배합 지시 → 원료 2개 계량 → 오늘 이력. 데이터는 IMainViewSource에서만 받는다.</summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int BarTextWidth = 90;
        private const double ScaleHeadroom = 1.05;   // 막대 눈금 0 ~ 목표 × 1.05 (허용 상한 + 여유)

        private readonly IMainViewSource _source;
        private readonly MixOrder _order;
        private readonly MaterialSpec[] _specs;
        private readonly ApcScanBox _scan = new ApcScanBox { ScanOnly = true, Width = 300 };
        private readonly Label _scanNote = Caption("");
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _complete;
        private readonly Label _completeNote = Caption("");
        private readonly ApcValueCard[] _cards = new ApcValueCard[2];
        private readonly ApcBar[] _bars = new ApcBar[2];
        private readonly Label[] _verdicts = new Label[2];
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private MaterialReading[] _readings;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("배합 계량")
        {
            _source = source;
            _order = source.GetOrder();
            _specs = MaterialSpec.FromOrder(_order);
            _readings = source.GetReadings();
            _scan.Width = S(300);
            _scan.Accepts = c => c.StartsWith("RM-", StringComparison.Ordinal);

            var strip = new ApcInfoStrip();
            strip.SetItems("제품", "배치", "배합량", "비율 A:B");
            strip.SetValue("제품", _order.Product);
            strip.SetValue("배치", _order.BatchNo);
            strip.SetValue("배합량", MaterialSpec.Kg(_order.TotalKg) + " kg");
            strip.SetValue("비율 A:B", _order.RatioA + " : " + _order.RatioB);
            strip.Dock = DockStyle.None;
            strip.Width = strip.PreferredWidth;
            strip.Height = S(ApcLayout.FieldHeight);

            _complete = Button("배합 완료", ApcButtonVariant.Primary, 160);
            _complete.Margin = new Padding(0, 0, S(12), 0);

            BuildGrid();
            Body.Controls.Add(Titled("오늘 배합 이력", _grid));
            Body.Controls.Add(MaterialRow(1));
            Body.Controls.Add(MaterialRow(0));
            Body.Controls.Add(Row(strip));
            Body.Controls.Add(Row(_complete, _completeNote));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));
            Body.Controls.Add(Row(Caption("원료 라벨"), _scan, _scanNote));

            Reload();
            _scan.Scanned += OnLabelScanned;   // 이벤트는 컨트롤을 다 만든 뒤에 연결
            _complete.Click += (s, e) => OpenComplete();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private Control MaterialRow(int i)
        {
            _cards[i] = new ApcValueCard { Dock = DockStyle.Fill, Unit = "kg", ShowLamp = true, Margin = new Padding(0, 0, S(12), 0) };
            var spec = _specs[i];
            _bars[i] = new ApcBar
            {
                Dock = DockStyle.Top, Height = S(44), Minimum = 0, Maximum = (double)spec.TargetKg * ScaleHeadroom,
                BandLow = (double)spec.LowKg, BandHigh = (double)spec.HighKg, Reference = (double)spec.TargetKg, TextWidth = S(BarTextWidth)
            };
            _verdicts[i] = new Label { Dock = DockStyle.Top, Height = S(34), Font = ApcTheme.GetFont(FontStyle.Bold), AutoSize = false, TextAlign = ContentAlignment.MiddleLeft };
            var panel = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent, Padding = new Padding(0, S(8), 0, 0) };
            panel.Controls.Add(_bars[i]);
            panel.Controls.Add(_verdicts[i]);
            return Columns(S(120), new Control[] { _cards[i], panel }, new[] { 32f, 68f });
        }

        private void BuildGrid()
        {
            _grid.Columns.Add(new ApcLampColumn());
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("batch", "배치");
            _grid.Columns.Add("a", "A액(kg)");
            _grid.Columns.Add("b", "B액(kg)");
            _grid.Columns.Add("result", "판정");
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (var r in _source.GetTodayHistory()) AddHistoryRow(r, false);
        }

        private void AddHistoryRow(MixRecord r, bool atTop)
        {
            string reason = null;
            decimal[] kg = { r.KgA, r.KgB };
            for (int i = 0; i < 2 && reason == null; i++)
            {
                var s = _specs[i].Judge(kg[i]);
                if (s == WeighState.Over) reason = _specs[i].Name + " 상한 초과";
                else if (s == WeighState.Filling) reason = _specs[i].Name + " 하한 미달";
            }
            var kind = reason == null ? StatusKind.Run : StatusKind.Alarm;
            object[] cells = { kind, r.Time.ToString("HH:mm:ss"), r.BatchNo, MaterialSpec.Kg(r.KgA), MaterialSpec.Kg(r.KgB), reason == null ? "OK" : "NG · " + reason };
            if (atTop) _grid.Rows.Insert(0, cells); else _grid.Rows.Add(cells);
        }

        private static StatusKind Kind(WeighState s, bool current)
        {
            switch (s)
            {
                case WeighState.InRange: return StatusKind.Run;
                case WeighState.Over: return StatusKind.Alarm;
                case WeighState.Filling: return StatusKind.Warn;   // 지금 채우는 중(순서 표식: 현재 = Warn)
                default: return current ? StatusKind.Warn : StatusKind.Stop;
            }
        }

        private WeighState StateOf(int i)
        {
            return _readings[i].Label == null ? WeighState.Waiting : _specs[i].Judge(_readings[i].Kg);
        }

        /// <summary>지금 계량할 원료: A액이 범위 안이면 B액, 아니면 A액.</summary>
        private int CurrentIndex() { return StateOf(0) == WeighState.InRange ? 1 : 0; }

        private string VerdictText(int i)
        {
            var spec = _specs[i];
            decimal? kg = _readings[i].Kg;
            switch (StateOf(i))
            {
                case WeighState.InRange: return "범위 안";
                case WeighState.Over: return "상한 초과 " + MaterialSpec.Kg(kg.Value) + " (상한 " + MaterialSpec.Kg(spec.HighKg) + ")";
                case WeighState.Filling: return "계량 중 · 하한 " + MaterialSpec.Kg(spec.LowKg) + " 까지 " + MaterialSpec.Kg(spec.LowKg - kg.Value);
                default: return i > 0 && StateOf(i - 1) != WeighState.InRange ? "대기 · A액 완료 후" : "대기 · 라벨 스캔 전";
            }
        }

        private void Reload()
        {
            int cur = CurrentIndex();
            for (int i = 0; i < 2; i++)
            {
                var state = StateOf(i);
                var kind = Kind(state, i == cur);
                decimal? kg = state == WeighState.Waiting ? null : _readings[i].Kg;
                var spec = _specs[i];
                _cards[i].Title = spec.Name + (i == 0 ? " (주제)" : " (경화제)") + (_readings[i].Label != null ? " · " + _readings[i].Label : "");
                _cards[i].Value = kg.HasValue ? MaterialSpec.Kg(kg.Value) : "";
                _cards[i].Status = kind;
                _cards[i].Footer = "목표 " + MaterialSpec.Kg(spec.TargetKg) + " · 허용 " + spec.RangeText + " kg";
                _bars[i].Value = kg.HasValue ? (double)kg.Value : double.NaN;
                _bars[i].Status = kind;
                _bars[i].Text = kg.HasValue ? MaterialSpec.Kg(kg.Value) : "";
                _verdicts[i].Text = "판정  " + VerdictText(i);
                _verdicts[i].ForeColor = ApcTheme.StatusText(kind);
            }
            ShowJudge(cur);
            ShowActions(cur);
        }

        private void ShowJudge(int cur)
        {
            for (int i = 0; i < 2; i++)
            {
                if (StateOf(i) != WeighState.Over) continue;
                SetJudge(_specs[i].Name + " 허용 초과", VerdictText(i), StatusKind.Alarm);
                return;
            }
            if (StateOf(0) == WeighState.InRange && StateOf(1) == WeighState.InRange)
                SetJudge("계량 완료", "A액 · B액 모두 허용 범위 안", StatusKind.Run);
            else if (_readings[cur].Label == null)
                SetJudge(_specs[cur].Name + " 라벨 대기", _specs[cur].LabelPrefix + "nnnn 용기 라벨을 스캔하세요", StatusKind.Stop);
            else
                SetJudge(_specs[cur].Name + " 계량 중", MaterialSpec.Kg(_readings[cur].Kg ?? 0m) + " kg · 목표 " + MaterialSpec.Kg(_specs[cur].TargetKg) + " kg", StatusKind.Run);
        }

        private void SetJudge(string text, string sub, StatusKind kind)
        {
            _judge.Text = text; _judge.SubText = sub; _judge.Status = kind;
        }

        private void ShowActions(int cur)
        {
            bool ready = StateOf(0) == WeighState.InRange && StateOf(1) == WeighState.InRange;
            _complete.Enabled = ready;
            string over = StateOf(0) == WeighState.Over ? _specs[0].Name : StateOf(1) == WeighState.Over ? _specs[1].Name : null;
            _completeNote.Text = ready ? "" : over != null ? over + " 허용 초과 · 배합 불가" : _specs[cur].Name + (_readings[cur].Label == null ? " 라벨 스캔 전" : " 계량 중 · 허용 범위 도달 전");
            bool needLabel = StateOf(0) != WeighState.Over && StateOf(1) != WeighState.Over && !ready && _readings[cur].Label == null;
            _scan.Enabled = needLabel;
            _scan.Text = needLabel ? "" : (_readings[cur].Label ?? "");
            _scanNote.Text = needLabel ? "지금 " + _specs[cur].LabelPrefix + "nnnn (" + _specs[cur].Name + ")" : "라벨 확인 완료";
            if (needLabel) _scan.Focus();
        }

        private void OnLabelScanned(object sender, ScanEventArgs e)
        {
            int cur = CurrentIndex();
            if (_specs[cur].AcceptsLabel(e.Code))
            {
                _source.SaveLabel(cur, e.Code);
                _readings = _source.GetReadings();
                BeginInvoke((MethodInvoker)Reload);
                return;
            }
            e.Accepted = false;   // 지금 계량할 원료와 다른 라벨(또는 형식 오류)은 거부
            string msg = "지금은 " + _specs[cur].Name + " 순서입니다. " + _specs[cur].LabelPrefix + "nnnn 라벨을 스캔하세요. 스캔한 라벨: " + e.Code;
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), msg)));
        }

        private void OpenComplete()
        {
            using (var dlg = new MixCompleteDialog(_order, new[] { _readings[0].Kg, _readings[1].Kg }))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.CompleteBatch(dlg.OperatorId, dlg.PotLifeStart);
                AddHistoryRow(new MixRecord(dlg.PotLifeStart, _order.BatchNo, _readings[0].Kg.Value, _readings[1].Kg.Value), true);
                _complete.Enabled = false;
                _completeNote.Text = "배합 완료 · 가사 시간 종료 " + dlg.PotLifeEnd.ToString("HH:mm:ss");
            }
        }
    }
}
