using System;
using System.Drawing;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CellMatchStack.Data;

namespace CellMatchStack.Views
{
    /// <summary>
    /// 셀 매칭 적층 화면(JudgeView 골격): 판정판(다음 자리·직전 판정) → 스캔 + 버튼 → 모듈 정보 → 적층 지그 · 전압 편차 막대 · 적층 셀 표.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly Regex CellId = new Regex(@"^CL-\d{6}-\d{6}$");

        private readonly IMainViewSource _source;
        private ModuleStack _stack = new ModuleStack();

        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _remove = Button("거부 셀 빼기", ApcButtonVariant.Normal, 150);
        private readonly ApcButton _confirm = Button("적층 확정", ApcButtonVariant.Primary, 130);
        private readonly Label _confirmReason = Caption("");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly StackBoard _board = new StackBoard { Dock = DockStyle.Fill };
        private readonly DeviationBoard _devBoard = new DeviationBoard { Dock = DockStyle.Fill };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("셀 매칭 적층")
        {
            _source = source;
            foreach (var cell in _source.GetStackedCells()) _stack.Place(cell);

            _scan.Width = S(300);
            _strip.SetItems("모듈 시리얼", "기준 셀 전압", "적층");

            var lamp = new ApcLampColumn { HeaderText = "판정" };
            _grid.Columns.Add(lamp);
            _grid.Columns.Add("slot", "자리");
            _grid.Columns.Add("id", "셀 ID");
            _grid.Columns.Add("volt", "전압(V)");
            _grid.Columns.Add("res", "저항(mΩ)");
            _grid.Columns.Add("vdev", "전압 편차(mV)");
            _grid.Columns.Add("rdev", "저항 편차(mΩ)");
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["id"].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;   // 셀 ID는 잘리지 않게 글자 폭

            Reload();
            _strip.Dock = DockStyle.None;
            _strip.Width = Math.Max(_strip.PreferredWidth, S(900));

            Body.Controls.Add(FillColumns(new Control[]
            {
                Titled("적층 지그 (아래 → 위)", _board),
                Titled("전압 편차 (mV) · 매칭 범위 ±" + Fmt.VoltDevAbs(MatchRules.VoltTolDmv), _devBoard),
                Titled("적층 셀", _grid),
            }, new[] { 20f, 30f, 50f }));
            Body.Controls.Add(Row(_strip));
            Body.Controls.Add(Row(Caption("셀 스캔"), _scan, _remove, _confirm, _confirmReason));
            Body.Controls.Add(Columns(S(160), new Control[] { _judge }));

            _scan.Scanned += OnScanned;
            _remove.Click += (s, e) => { _stack.RemoveReject(); Reload(); };
            _confirm.Click += (s, e) => OpenConfirm();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            string warn = null;
            if (!CellId.IsMatch(code)) warn = "셀 ID(CL-yyMMdd-nnnnnn)가 아닌 바코드입니다.";
            else if (_stack.BlockReason() != null) warn = _stack.BlockReason();
            else
            {
                var cell = _source.FindCell(code);
                if (cell == null) warn = "검사 이력에 없는 셀입니다 · " + code;
                else
                {
                    var slot = _stack.Place(cell);
                    e.Accepted = slot.State == SlotState.Ok;
                    if (slot.Kind == RejectKind.Duplicate) warn = slot.Reason + "입니다.";
                    Reload();
                }
            }
            if (warn == null) return;
            if (e.Accepted && !_stack.HasReject) e.Accepted = false;
            WarnAfterScan(warn);
        }

        // 스캔 이벤트 처리 중에 대화상자를 열면 스캔 입력이 꼬인다 → 처리 뒤에 띄운다
        private void WarnAfterScan(string message)
        {
            BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void OpenConfirm()
        {
            using (var dlg = new ConfirmStackDialog(_source.ModuleSerial, _stack.OkCount, ModuleStack.SlotCount,
                Fmt.VoltDevAbs(_stack.MaxVoltDevDmv), _stack.HasReject))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                var ids = new string[ModuleStack.SlotCount];
                var slots = _stack.Slots;
                for (int i = 0; i < ids.Length; i++) ids[i] = slots[i].Cell.Id;
                _source.ConfirmModule(_source.ModuleSerial, dlg.OperatorBadge, ids);
            }
            ApcDialog.Alert(FindForm(), "적층이 확정되었습니다. 다음 모듈을 시작합니다.");
            _stack = new ModuleStack();
            Reload();
        }

        // 화면 전체를 현재 적층 상태로 다시 그린다
        private void Reload()
        {
            var slots = _stack.Slots;
            ShowJudge();
            ShowStrip();
            ShowBoard(slots);
            _devBoard.SetSlots(slots);
            ShowGrid(slots);
            _remove.Enabled = _stack.HasReject;
            string block = _stack.ConfirmBlockReason();
            _confirm.Enabled = block.Length == 0;
            _confirmReason.Text = block;
        }

        private void ShowJudge()
        {
            var last = _stack.LastFilled;
            if (last == null)
            {
                _judge.Status = StatusKind.Stop;
                _judge.Text = "1번 자리 · 기준 셀 스캔";
                _judge.SubText = "첫 번째로 쌓는 셀이 기준 셀입니다";
            }
            else if (last.State == SlotState.Reject)
            {
                _judge.Status = StatusKind.Alarm;
                _judge.Text = last.Number + "번 셀 거부";
                _judge.SubText = last.Reason + " · 셀을 빼고 다시 스캔";
            }
            else if (_stack.IsFull)
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = ModuleStack.SlotCount + "장 적층 완료";
                _judge.SubText = "적층 확정을 누르세요 · 최대 전압 편차 " + Fmt.VoltDevAbs(_stack.MaxVoltDevDmv) + " mV";
            }
            else
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "다음 " + _stack.NextNumber + "번 자리";
                _judge.SubText = last.Number == 1
                    ? "직전 1번 기준 셀 · 전압 " + Fmt.Volt(last.Cell.VoltageDmv) + " V"
                    : "직전 " + last.Number + "번 OK · 전압 편차 " + Fmt.VoltDev(last.VoltDevDmv) + " mV";
            }
        }

        private void ShowStrip()
        {
            var reference = _stack.Reference;
            _strip.SetValue("모듈 시리얼", _source.ModuleSerial);
            _strip.SetValue("기준 셀 전압", reference == null ? "" : Fmt.Volt(reference.VoltageDmv) + " V");
            _strip.SetValue("적층", _stack.OkCount + "/" + ModuleStack.SlotCount);
        }

        private void ShowBoard(StackSlot[] slots)
        {
            var texts = new string[slots.Length];
            var kinds = new StatusKind[slots.Length];
            var bold = new bool[slots.Length];
            for (int i = 0; i < slots.Length; i++)
            {
                texts[i] = slots[i].Number + "번  " + SlotWord(slots[i]);
                kinds[i] = SlotKind(slots[i]);
                bold[i] = slots[i].Number == _stack.NextNumber && !_stack.HasReject;
            }
            _board.SetSlots(texts, kinds, bold);
        }

        // 지그·표가 같이 쓰는 상태 글자와 색. 완료 = Run, 다음 = Warn, 아직 = Stop, 거부 = Alarm
        private string SlotWord(StackSlot s)
        {
            if (s.State == SlotState.Reject) return "거부";
            if (s.State == SlotState.Ok) return s.Number == 1 ? "기준 셀" : "OK";
            return IsNext(s) ? "다음" : "빈 자리";
        }

        private StatusKind SlotKind(StackSlot s)
        {
            if (s.State == SlotState.Reject) return StatusKind.Alarm;
            if (s.State == SlotState.Ok) return StatusKind.Run;
            return IsNext(s) ? StatusKind.Warn : StatusKind.Stop;
        }

        private bool IsNext(StackSlot s) { return s.State == SlotState.Empty && s.Number == _stack.NextNumber && !_stack.HasReject; }

        private void ShowGrid(StackSlot[] slots)
        {
            _grid.Rows.Clear();
            foreach (var s in slots)
            {
                string word = SlotWord(s);
                if (s.State == SlotState.Reject) word += " · " + MatchRules.ShortReason(s.Kind);
                bool filled = s.State != SlotState.Empty;
                int row = _grid.Rows.Add(new ApcLampValue(SlotKind(s), word), s.Number.ToString(),
                    filled ? s.Cell.Id : "", filled ? Fmt.Volt(s.Cell.VoltageDmv) : "", filled ? Fmt.Res(s.Cell.ResistanceCmo) : "",
                    filled ? Fmt.VoltDev(s.VoltDevDmv) : "", filled ? Fmt.ResDev(s.ResDevCmo) : "");
                MarkOutOfSpec(_grid.Rows[row], s);
            }
        }

        // 거부 사유가 된 값 칸만 굵은 알람 글자색
        private static void MarkOutOfSpec(DataGridViewRow row, StackSlot s)
        {
            int col = -1;
            switch (s.Kind)
            {
                case RejectKind.Duplicate: col = 2; break;
                case RejectKind.VoltageRange: col = 3; break;
                case RejectKind.ResistanceRange: col = 4; break;
                case RejectKind.VoltageDeviation: col = 5; break;
                case RejectKind.ResistanceDeviation: col = 6; break;
            }
            if (col < 0) return;
            row.Cells[col].Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            row.Cells[col].Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }
    }
}
