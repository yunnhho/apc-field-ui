using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 셀 매칭 적층 화면. 위에서부터: 판정판(직전 셀 판정) + 다음 자리 → 스캔·확정 줄 → 모듈 정보 → 적층 도식 · 편차 막대 · 적층 셀 표.
    /// 거부 셀은 마지막 자리에만 있을 수 있고, 빼기 전에는 스캔과 확정이 막힌다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly Regex CellIdFormat = new Regex(@"^CL-\d{6}-\d{6}$");

        private readonly IMainViewSource _source;
        private readonly List<StackedCell> _stack = new List<StackedCell>();
        private string _serial;

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _next = new ApcValueCard { Title = "다음 적층 자리", Unit = "번", Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox { Width = 320 };
        private readonly ApcButton _remove = Button("거부 셀 제거", ApcButtonVariant.Normal, 150);
        private readonly ApcButton _confirm = Button("모듈 적층 확정", ApcButtonVariant.Primary, 170);
        private readonly Label _scanReason = Caption("");
        private readonly Label _confirmReason = Caption("");
        private readonly ApcInfoStrip _info = new ApcInfoStrip();
        private readonly StackBoard _board = new StackBoard { Dock = DockStyle.Fill };
        private readonly BarBoard _bars = new BarBoard { Dock = DockStyle.Fill };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("셀 매칭 적층")
        {
            _source = source;
            _serial = source.GetModuleSerial();
            _stack.AddRange(source.GetInitialStack());

            _scan.Width = S(320);
            _judge.Margin = new Padding(0, 0, S(12), 0);
            _next.Margin = new Padding(0, 0, S(12), 0);
            _info.SetItems("모듈 시리얼", "기준 셀 전압(V)", "적층(장)", "매칭 범위");

            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("slot", "자리");
            _grid.Columns.Add("cell", "셀 ID");
            _grid.Columns.Add("volt", "전압(V)");
            _grid.Columns.Add("res", "내부저항(mΩ)");
            _grid.Columns.Add("dv", "전압 편차(mV)");
            _grid.Columns.Add("dr", "저항 편차(mΩ)");
            _grid.Columns.Add("verdict", "판정");
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["cell"].FillWeight = 260; _grid.Columns["verdict"].FillWeight = 230; _grid.Columns["slot"].FillWeight = 50; _grid.Columns["volt"].FillWeight = 100; foreach (string k in new[] { "res", "dv", "dr" }) _grid.Columns[k].FillWeight = 150;

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "OK"), new ApcLampValue(StatusKind.Warn, "다음"),
                new ApcLampValue(StatusKind.Alarm, "거부"), new ApcLampValue(StatusKind.Stop, "빈 자리"));

            Reload(null);

            // 오른쪽 둘: 편차 막대는 도식과 같은 높이, 표는 12자리 고정 행
            Body.Controls.Add(FillColumns(new Control[]
            {
                Titled("적층 도식", _board, legend),
                Titled("전압 편차 크기(mV) · 띠 = 매칭 범위 ±" + StackRules.VoltageTolMv.ToString("0.0"), _bars),
                Titled("적층 셀", _grid),
            }, new[] { 25f, 25f, 50f }));
            Body.Controls.Add(Columns(_info.Height, new Control[] { _info }));
            Body.Controls.Add(Row(Caption("셀 스캔"), _scan, _remove, _scanReason, _confirm, _confirmReason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _next }, new[] { 80f, 20f }));

            _remove.Click += (s, e) => RemoveRejected();
            _confirm.Click += (s, e) => ConfirmStack();
            _scan.Scanned += (s, e) => e.Accepted = OnScan(e.Code);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        private StackedCell Last { get { return _stack.Count == 0 ? null : _stack[_stack.Count - 1]; } }
        private bool RejectedLeft { get { return StackRules.HasRejected(_stack); } }

        private bool OnScan(string code)
        {
            if (RejectedLeft) { WarnAfterScan("거부 셀을 먼저 빼 주세요 · 자리 " + _stack.Count); return false; }
            if (_stack.Count >= StackRules.SlotCount) { WarnAfterScan("12장이 다 쌓였습니다 · 모듈 적층 확정을 누르세요"); return false; }
            if (!CellIdFormat.IsMatch(code)) { WarnAfterScan("셀 ID 형식이 아닙니다 · " + code); return false; }
            CellMeasurement m;
            if (!_source.TryGetMeasurement(code, out m)) { WarnAfterScan("검사 이력에 없는 셀입니다 · " + code); return false; }

            StackedCell cell = StackRules.Place(_stack, code, m.Voltage, m.Resistance);
            _stack.Add(cell);
            Reload(null);
            return cell.Accepted;   // 거부 셀은 빨간 피드백
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void RemoveRejected()
        {
            if (!RejectedLeft) return;
            int slot = _stack.Count;
            if (!ApcDialog.Confirm(FindForm(), "자리 " + slot + "의 거부 셀을 지그에서 뺐습니까?", "뺐습니다", ApcButtonVariant.Primary)) return;
            _stack.RemoveAt(_stack.Count - 1);
            Reload("자리 " + slot + " 거부 셀 제거됨 · 다음 셀을 스캔하세요");
            _scan.Focus();
        }

        private void ConfirmStack()
        {
            string reason = StackRules.ConfirmBlockReason(_stack);
            if (reason.Length > 0) { ApcDialog.Warn(FindForm(), "확정할 수 없습니다 · " + reason); return; }
            string maxDev = StackRules.DevMv(StackRules.MaxAbsDevMv(_stack));
            using (var dlg = new ConfirmStackDialog(_serial, _stack.Count + " / " + StackRules.SlotCount, maxDev, reason))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                string done = _serial;
                _serial = _source.ConfirmStack(_serial, dlg.Employee, _stack);
                _stack.Clear();
                Reload("모듈 " + done + " 확정 완료 · 새 모듈 첫 셀을 스캔하세요");
            }
        }

        /// <summary>화면 전체를 _stack 상태에 맞춘다. waiting이 있으면 판정판은 대기 문구.</summary>
        private void Reload(string waiting)
        {
            int n = StackRules.AcceptedCount(_stack);
            StackedCell last = Last;
            bool rejected = RejectedLeft;

            if (waiting != null) SetJudge("READY", StatusKind.Stop, waiting);
            else if (last == null) SetJudge("READY", StatusKind.Stop, "첫 셀(기준 셀)을 스캔하세요");
            else if (rejected) SetJudge("거부", StatusKind.Alarm, "자리 " + last.Slot + " " + last.CellId + " · " + last.Detail);
            else if (n == StackRules.SlotCount) SetJudge("적층 완료", StatusKind.Run, "12장 · 모듈 적층 확정을 누르세요");
            else SetJudge("OK", StatusKind.Run, "자리 " + last.Slot + " " + last.CellId + " · " + (last.Slot == 1 ? "기준 셀 등록" : "전압 편차 " + StackRules.DevMv(last.VoltageDevMv) + " mV"));

            bool full = n == StackRules.SlotCount;
            _next.Value = full ? "" : (n + 1).ToString();
            _next.Status = full ? StatusKind.Stop : StatusKind.Run;
            _next.Footer = full ? "적층 완료" : "";

            _info.SetValue("모듈 시리얼", _serial);
            _info.SetValue("기준 셀 전압(V)", _stack.Count > 0 && _stack[0].Accepted ? StackRules.Volt(_stack[0].Voltage) : "");
            _info.SetValue("적층(장)", n + " / " + StackRules.SlotCount);
            _info.SetValue("매칭 범위", "전압 ±" + StackRules.VoltageTolMv.ToString("0.0") + " mV · 저항 ±" + StackRules.ResistanceTol.ToString("0.00") + " mΩ");

            _board.SetStack(_stack);
            _bars.SetStack(_stack);
            FillGrid();

            _remove.Enabled = rejected;
            _scanReason.Text = rejected ? "거부 셀 제거 전에는 스캔 불가" : (full ? "12장 완료 · 스캔 불가" : "");
            string block = StackRules.ConfirmBlockReason(_stack);
            _confirm.Enabled = block.Length == 0;
            _confirmReason.Text = block;
        }

        private void SetJudge(string text, StatusKind kind, string sub)
        {
            _judge.Text = text; _judge.Status = kind; _judge.SubText = sub;
        }

        private void FillGrid()
        {
            _grid.Rows.Clear();
            for (int i = 0; i < StackRules.SlotCount; i++)
            {
                if (i < _stack.Count)
                {
                    StackedCell c = _stack[i];
                    _grid.Rows.Add(c.Accepted ? StatusKind.Run : StatusKind.Alarm, c.Slot.ToString(), c.CellId, StackRules.Volt(c.Voltage), StackRules.Res(c.Resistance),
                        StackRules.DevMv(c.VoltageDevMv), StackRules.DevRes(c.ResistanceDev),
                        c.Accepted ? (c.Slot == 1 ? "기준" : "OK") : "거부 · " + c.ShortReason);
                }
                else
                {
                    bool next = i == _stack.Count && !RejectedLeft;
                    _grid.Rows.Add(next ? StatusKind.Warn : StatusKind.Stop, (i + 1).ToString(), "", "", "", "", "", next ? "다음" : "빈 자리");
                }
            }
        }
    }
}
