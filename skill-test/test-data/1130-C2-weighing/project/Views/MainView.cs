using System;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using RubberWeighing.Data;

namespace RubberWeighing.Views
{
    /// <summary>
    /// 고무 배합 원료 계량 화면: 저울 현재값(판정판) → 계량 확정 버튼 → 현재 원료 정보 + 진행 막대 → 원료 순서 표.
    /// 원료 LOT를 스캔해야 계량이 시작되고, 허용 범위 안일 때만 확정할 수 있다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly Regex LotPattern = new Regex(@"^ML-([A-Z]+)-\d{6}-\d{2}$");
        private const int PollMs = 700;
        private const int ColSeq = 0, ColName = 1, ColStatus = 6;

        private readonly IMainViewSource _source;
        private readonly Timer _timer = new Timer { Interval = PollMs };
        private readonly ApcScanBox _scan = new ApcScanBox { ScanOnly = true };
        private readonly Label _scanMsg = Caption("");
        private readonly ApcInfoStrip _batch = new ApcInfoStrip();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _confirm = Button("계량 확정", ApcButtonVariant.Primary, 180);
        private readonly Label _confirmReason = Caption("");
        private readonly ApcInfoStrip _current = new ApcInfoStrip { Dock = DockStyle.Fill };
        private readonly ApcBar _bar = new ApcBar { Dock = DockStyle.Fill, Minimum = 0 };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, ClearInitialSelection = false, FillRows = true };
        private decimal _weight;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("원료 계량")
        {
            _source = source;

            _scan.Width = S(340);
            _confirm.Margin = new Padding(0, 0, S(12), 0);
            _batch.SetItems("레시피", "배치 번호", "진행");
            _current.SetItems("원료", "목표(kg)", "허용 범위(kg)", "LOT");

            _grid.Columns.Add("seq", "순번");
            _grid.Columns.Add("name", "원료명");
            _grid.Columns.Add("target", "목표(kg)");
            _grid.Columns.Add("actual", "실측(kg)");
            _grid.Columns.Add("error", "오차(%)");
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            foreach (DataGridViewColumn c in _grid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            // Fill 먼저, Top 줄은 화면 아래쪽 것부터
            Body.Controls.Add(Titled("원료 순서", _grid));
            Body.Controls.Add(Columns(S(ApcLayout.FieldHeight * 3 / 2), new Control[] { _bar }));
            Body.Controls.Add(Columns(S(ApcLayout.FieldHeight), new Control[] { _current }));
            Body.Controls.Add(Row(_confirm, _confirmReason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));
            Body.Controls.Add(Row(Caption("원료 LOT"), _scan, _scanMsg, _batch));

            Reload();

            // 이벤트는 생성이 끝난 뒤에 연결
            _scan.Scanned += OnScanned;
            _confirm.Click += (s, e) => ConfirmWeighing();
            _timer.Tick += (s, e) => ShowLive();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
            _timer.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _timer.Dispose();
            base.Dispose(disposing);
        }

        private bool IsComplete { get { return _source.CurrentIndex >= _source.Materials.Count; } }

        // 표·배치 정보·현재 원료 정보를 다시 그린다(확정 직후, 처음).
        private void Reload()
        {
            int index = _source.CurrentIndex;
            _batch.SetValue("레시피", _source.RecipeName);
            _batch.SetValue("배치 번호", _source.BatchNo);
            _batch.SetValue("진행", index + " / " + _source.Materials.Count + " 완료");
            _batch.Dock = DockStyle.None;
            _batch.Width = _batch.PreferredWidth;
            _batch.Margin = new Padding(S(24), 0, 0, 0);

            _grid.Rows.Clear();
            for (int i = 0; i < _source.Materials.Count; i++)
            {
                Material m = _source.Materials[i];
                WeighingResult r = _source.GetResult(i);
                ApcLampValue state = r != null ? new ApcLampValue(StatusKind.Run, "OK")
                    : i == index ? new ApcLampValue(StatusKind.Warn, "계량 중")
                    : new ApcLampValue(StatusKind.Stop, "대기");
                _grid.Rows.Add(i + 1, m.Name, WeighingRules.Format(m.Target, m.Target),
                    r == null ? "" : WeighingRules.Format(m.Target, r.Actual),
                    r == null ? "" : WeighingRules.ErrorText(m.Target, r.Actual),
                    r == null ? "" : r.Time.ToString("HH:mm:ss"), state);
            }
            if (!IsComplete) _grid.CurrentCell = _grid.Rows[index].Cells[ColName];
            else _grid.ClearSelection();

            if (IsComplete) _current.SetItems("원료", "목표(kg)", "허용 범위(kg)", "LOT");
            else
            {
                Material m = _source.Materials[index];
                _current.SetValue("원료", m.Name);
                _current.SetValue("목표(kg)", WeighingRules.Format(m.Target, m.Target));
                _current.SetValue("허용 범위(kg)", WeighingRules.RangeText(m.Target));
                _current.SetValue("LOT", _source.CurrentLot ?? "");
                _bar.Maximum = (double)WeighingRules.High(m.Target);
                _bar.BandLow = (double)WeighingRules.Low(m.Target);
                _bar.BandHigh = (double)WeighingRules.High(m.Target);
                _bar.Reference = (double)m.Target;
            }
            _scan.Text = _source.CurrentLot ?? "";
            ShowLive();
        }

        // 저울 현재값을 읽어 판정판·막대·확정 버튼에 반영한다. LOT를 스캔하기 전에는 계량하지 않는다.
        private void ShowLive()
        {
            if (IsComplete)
            {
                SetJudge("완료", StatusKind.Run, _source.RecipeName + " · " + _source.Materials.Count + "종 계량 끝");
                SetBar(double.NaN, StatusKind.Stop, "");
                SetConfirm(false, "배치 완료");
                return;
            }
            Material m = _source.Materials[_source.CurrentIndex];
            if (_source.CurrentLot == null)
            {
                SetJudge("LOT 스캔", StatusKind.Stop, m.Name + " · 원료 LOT를 스캔하세요");
                SetBar(double.NaN, StatusKind.Stop, "");
                SetConfirm(false, "LOT 스캔 필요");
                return;
            }
            _weight = _source.ReadScale();
            string text = WeighingRules.Format(m.Target, _weight);
            switch (WeighingRules.Judge(m.Target, _weight))
            {
                case Verdict.Under:
                    SetJudge(text + " kg", StatusKind.Warn, m.Name + " · 허용 하한 미달");
                    SetBar((double)_weight, StatusKind.Stop, text);
                    SetConfirm(false, "허용 범위 미달 · 확정 불가");
                    break;
                case Verdict.Over:
                    SetJudge(text + " kg", StatusKind.Alarm, m.Name + " · 허용 상한 초과");
                    SetBar((double)_weight, StatusKind.Alarm, text);
                    SetConfirm(false, "허용 범위 초과 · 확정 불가");
                    break;
                default:
                    SetJudge(text + " kg", StatusKind.Run, m.Name + " · 허용 범위 안");
                    SetBar((double)_weight, StatusKind.Run, text);
                    SetConfirm(true, "");
                    break;
            }
        }

        private void SetJudge(string text, StatusKind status, string sub)
        {
            _judge.Text = text;
            _judge.Status = status;
            _judge.SubText = sub;
        }

        private void SetBar(double value, StatusKind status, string text)
        {
            _bar.Value = value;
            _bar.Status = status;
            _bar.Text = text;
        }

        private void SetConfirm(bool enabled, string reason)
        {
            _confirm.Enabled = enabled;
            _confirmReason.Text = reason;
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string reason = RejectReason(e.Code);
            e.Accepted = reason == null;
            _source.SetLot(reason == null ? e.Code : null);   // 거부되면 이전 스캔도 무효: 다시 스캔해야 계량한다
            _scanMsg.Text = reason ?? "";
            if (reason != null) BeginInvoke(new MethodInvoker(() => ApcDialog.Warn(FindForm(), reason)));
            Reload();
        }

        private string RejectReason(string code)
        {
            if (IsComplete) return "배치 계량이 끝났습니다 · " + code;
            Match match = LotPattern.Match(code);
            if (!match.Success) return "원료 LOT 형식이 아닙니다 · " + code;
            Material m = _source.Materials[_source.CurrentIndex];
            if (match.Groups[1].Value != m.Code) return "원료 불일치 · " + code + " ≠ " + m.Name + " (" + m.Code + ")";
            return null;
        }

        private void ConfirmWeighing()
        {
            if (IsComplete || _source.CurrentLot == null) return;
            Material m = _source.Materials[_source.CurrentIndex];
            if (WeighingRules.Judge(m.Target, _weight) != Verdict.Ok) return;   // 버튼이 막혀 있지만 한 번 더 막는다
            _timer.Stop();
            try
            {
                using (var dlg = new ConfirmWeighingDialog(m, _weight))
                {
                    if (dlg.ShowDialog(FindForm()) == DialogResult.OK)
                    {
                        _source.Confirm(_weight, _source.CurrentLot, dlg.Badge);
                        _scanMsg.Text = "";
                        Reload();
                    }
                }
            }
            finally { _timer.Start(); }
        }
    }
}
