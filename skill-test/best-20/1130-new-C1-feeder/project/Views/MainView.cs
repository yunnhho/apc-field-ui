using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>
    /// SMT 피더 셋업 검증 화면. 슬롯 바코드(FS-nn) → 릴 바코드(RL-…) 순서로 스캔하고, 판정은 FeederRules.JudgeReel 하나로 한다.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private enum SlotState { Waiting, Ok, Mismatch, Unused }

        /// <summary>슬롯 한 칸의 화면 상태. 릴 정보는 OK로 꽂힌 릴의 것.</summary>
        private sealed class Slot
        {
            public FeederSlotSpec Spec;
            public SlotState State;
            public ReelInfo Reel;
            public ApcStatusTile Tile;
        }

        private const int TileColumns = 5, TileRows = 4, TileHeight = 64;

        private readonly IMainViewSource _source;
        private readonly List<Slot> _slots = new List<Slot>();
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _progress = new ApcValueCard { Title = "셋업 진행", Unit = "슬롯 완료", Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox { Width = S(360) };
        private readonly ApcButton _complete = Button("셋업 완료", ApcButtonVariant.Primary, 150);
        private readonly Label _reason = Caption("");
        private readonly ApcInfoStrip _info = new ApcInfoStrip();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private int _pending;    // 슬롯 바코드를 읽은 슬롯(0 = 없음)
        private int _selected;   // 선택 슬롯 정보를 보여 줄 슬롯
        private bool _done;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("SMT 피더 셋업 검증")
        {
            _source = source;
            foreach (FeederSlotSpec spec in source.GetFeederList())
                _slots.Add(new Slot
                {
                    Spec = spec,
                    State = spec.Used ? SlotState.Waiting : SlotState.Unused,
                    Tile = new ApcStatusTile { Dock = DockStyle.Fill }
                });

            _info.SetItems("슬롯", "부품 코드", "품명", "릴 잔량(개)", "MSL 노출(h)");
            _info.Width = _info.PreferredWidth;

            BuildGrid();
            ReplayRecords();   // 판정판은 마지막 이력에서 복원한다(아래 RestoreJudge)
            RestoreJudge();

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Run, "OK"), new ApcLampValue(StatusKind.Warn, "지금 꽂을 슬롯"),
                new ApcLampValue(StatusKind.Alarm, "불일치"), new ApcLampValue(StatusKind.Stop, "대기 · 미사용"));
            var bank = new Panel { Dock = DockStyle.Fill, BackColor = System.Drawing.Color.Transparent };
            for (int r = TileRows - 1; r >= 0; r--)   // Top 도킹: 아래 줄부터 Add
            {
                var cells = new Control[TileColumns];
                for (int c = 0; c < TileColumns; c++) cells[c] = _slots[r * TileColumns + c].Tile;
                bank.Controls.Add(Columns(S(TileHeight), cells));
            }

            // Top 도킹은 나중에 Add한 것이 위 → 이력(Fill) 먼저, 그다음 아래 줄부터
            Body.Controls.Add(Titled("셋업 이력", _grid));
            Body.Controls.Add(Columns(_info.Height, new Control[] { _info }));
            Body.Controls.Add(Columns(TitledHeight((S(TileHeight) + S(12)) * TileRows, true), new Control[] { Titled("피더 뱅크 (마운터 앞면 순서)", bank, legend) }));
            Body.Controls.Add(Row(Caption("스캔"), _scan, _complete, _reason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _progress }, new[] { 70f, 30f }));
            Refresh2();

            // 이벤트는 마지막에 연결한다(위 갱신이 이벤트를 일으키지 않게)
            _scan.Scanned += OnScanned;
            _complete.Click += (s, e) => OpenComplete();
            foreach (Slot slot in _slots)
            {
                Slot captured = slot;
                if (slot.Spec.Used) slot.Tile.Click += (s, e) => { _selected = captured.Spec.No; Refresh2(); };
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ---- 구성 ----

        private void BuildGrid()
        {
            _grid.Columns.Add("time", "시각");
            _grid.Columns.Add("slot", "슬롯");
            _grid.Columns.Add("reel", "릴 바코드");
            _grid.Columns.Add("part", "부품 코드");
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _grid.Columns.Add("worker", "작업자");
            foreach (DataGridViewColumn c in _grid.Columns)
                if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void ReplayRecords()
        {
            foreach (SetupRecord rec in _source.GetRecords())
            {
                Slot slot = _slots[rec.Slot - 1];
                ReelInfo reel = _source.FindReel(rec.ReelBarcode);
                if (rec.Result == ScanResult.Ok || rec.Result == ScanResult.LowQuantity) { slot.State = SlotState.Ok; slot.Reel = reel; }
                else if (rec.Result == ScanResult.Mismatch && slot.State != SlotState.Ok) slot.State = SlotState.Mismatch;
                _grid.Rows.Insert(0, rec.Time.ToString("HH:mm:ss"), "FS-" + rec.Slot.ToString("00"), rec.ReelBarcode, rec.PartCode, Lamp(rec.Result), rec.OperatorName);
            }
        }

        private void RestoreJudge()
        {
            IList<SetupRecord> records = _source.GetRecords();
            SetupRecord last = records.Count == 0 ? null : records[records.Count - 1];
            if (last != null && last.Result != ScanResult.Ok && last.Result != ScanResult.LowQuantity)
            {
                _pending = last.Slot;
                _selected = last.Slot;
                Slot slot = _slots[last.Slot - 1];
                ShowRejection(slot, FeederRules.JudgeReel(slot.Spec, _source.FindReel(last.ReelBarcode)));
            }
            else ShowNext("");
        }

        // ---- 스캔 ----

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            int slotNo;
            string error;
            if (_done) error = "셋업이 이미 완료되었습니다";
            else if (FeederRules.TryParseSlot(code, out slotNo)) error = ScanSlot(slotNo);
            else if (code.StartsWith("RL-", StringComparison.Ordinal)) error = ScanReel(code);
            else error = "슬롯(FS-nn) 또는 릴(RL-…) 바코드가 아닙니다 · " + code;

            if (error == null) return;
            e.Accepted = false;
        }

        private string ScanSlot(int no)
        {
            Slot slot = _slots[no - 1];
            string error = !slot.Spec.Used ? "슬롯 " + No2(no) + "은 이 모델에서 사용하지 않습니다"
                : slot.State == SlotState.Ok ? "슬롯 " + No2(no) + "은 이미 완료되었습니다"
                : no != NextSlot() ? "지금 꽂을 슬롯은 " + No2(NextSlot()) + "번입니다"
                : null;
            if (error != null)
            {
                SetJudge("슬롯 거부", error, StatusKind.Alarm);
                return error;
            }
            _pending = no;
            _selected = no;
            SetJudge("슬롯 " + No2(no), slot.Spec.PartCode + " · 릴 바코드를 스캔하세요", StatusKind.Run);
            Refresh2();
            return null;
        }

        private string ScanReel(string code)
        {
            if (_pending == 0)
            {
                string msg = "슬롯 바코드(FS-nn)를 먼저 스캔하세요";
                SetJudge("슬롯 먼저", msg, StatusKind.Alarm);
                return msg;
            }
            ReelInfo reel = _source.FindReel(code);
            if (reel == null)
            {
                string msg = "릴 바코드 형식이 아닙니다 · " + code;
                SetJudge("릴 형식 오류", msg, StatusKind.Alarm);
                return msg;
            }
            Slot slot = _slots[_pending - 1];
            ReelVerdict verdict = FeederRules.JudgeReel(slot.Spec, reel);
            var rec = new SetupRecord(DateTime.Now, slot.Spec.No, code, reel.PartCode, verdict.Result, _source.OperatorName);
            _source.SaveRecord(rec);
            _grid.Rows.Insert(0, rec.Time.ToString("HH:mm:ss"), "FS-" + No2(rec.Slot), code, reel.PartCode, Lamp(verdict.Result), rec.OperatorName);

            if (!verdict.Accepted)
            {
                if (verdict.Result == ScanResult.Mismatch) slot.State = SlotState.Mismatch;
                ShowRejection(slot, verdict);
                Refresh2();
                return "슬롯 " + No2(slot.Spec.No) + " · " + verdict.Reason;
            }
            slot.State = SlotState.Ok;
            slot.Reel = reel;
            _pending = 0;
            _selected = slot.Spec.No;
            string head = "슬롯 " + No2(slot.Spec.No) + (verdict.Result == ScanResult.LowQuantity ? " 경고 · " + verdict.Reason : " OK");
            ShowNext(head);
            if (verdict.Result == ScanResult.LowQuantity && NextSlot() != 0) _judge.Status = StatusKind.Warn;
            Refresh2();
            return null;
        }

        // ---- 판정판 ----

        private void SetJudge(string text, string sub, StatusKind status)
        {
            _judge.Text = text;
            _judge.SubText = sub;
            _judge.Status = status;
        }

        private void ShowRejection(Slot slot, ReelVerdict verdict)
        {
            SetJudge(verdict.Result == ScanResult.Mismatch ? "불일치" : "사용 금지",
                "슬롯 " + No2(slot.Spec.No) + " · " + verdict.Reason, StatusKind.Alarm);
        }

        /// <summary>정상 진행 판정판: 지금 꽂을 슬롯을 가장 크게. head = 방금 한 일(비면 안내만).</summary>
        private void ShowNext(string head)
        {
            int next = NextSlot();
            if (next == 0)
            {
                SetJudge("완료 가능", "사용 " + UsedCount() + "슬롯 모두 OK · 셋업 완료를 누르세요", StatusKind.Run);
                return;
            }
            string guide = "슬롯 바코드를 스캔하세요";
            SetJudge("슬롯 " + No2(next), head.Length == 0 ? _slots[next - 1].Spec.PartCode + " · " + guide : head + " · " + guide, StatusKind.Run);
        }

        // ---- 갱신 ----

        private int NextSlot()
        {
            foreach (Slot s in _slots) if (s.Spec.Used && s.State != SlotState.Ok) return s.Spec.No;
            return 0;
        }

        private int UsedCount() { int n = 0; foreach (Slot s in _slots) if (s.Spec.Used) n++; return n; }
        private int OkCount() { int n = 0; foreach (Slot s in _slots) if (s.State == SlotState.Ok) n++; return n; }
        private static string No2(int n) { return n.ToString("00", CultureInfo.InvariantCulture); }

        /// <summary>타일·진행·완료 버튼·선택 슬롯 정보를 현재 상태로 맞춘다.</summary>
        private void Refresh2()
        {
            int next = NextSlot(), ok = OkCount(), used = UsedCount();
            if (_selected == 0) _selected = next;
            foreach (Slot s in _slots)
            {
                int no = s.Spec.No;
                if (s.State == SlotState.Unused) { s.Tile.Text = No2(no) + "  미사용"; s.Tile.Status = StatusKind.Stop; }
                else if (s.State == SlotState.Ok) { s.Tile.Text = No2(no) + "  " + FeederRules.Last4(s.Spec.PartCode) + "  OK"; s.Tile.Status = StatusKind.Run; }
                else
                {
                    bool mismatch = s.State == SlotState.Mismatch;
                    s.Tile.Text = No2(no) + "  " + FeederRules.Last4(s.Spec.PartCode) + (mismatch ? "  불일치" : "  대기");
                    s.Tile.Status = mismatch ? StatusKind.Alarm : no == next ? StatusKind.Warn : StatusKind.Stop;
                }
                s.Tile.Selected = no == _selected;
            }
            _progress.Value = ok + " / " + used;
            _progress.Status = StatusKind.Run;
            _complete.Enabled = ok == used && !_done;
            _reason.Text = _done ? "셋업 완료됨" : ok == used ? "" : "남은 슬롯 " + (used - ok) + "개";
            ShowInfo();
        }

        private void ShowInfo()
        {
            Slot s = _slots[_selected == 0 ? 0 : _selected - 1];
            _info.SetValue("슬롯", No2(s.Spec.No));
            _info.SetValue("부품 코드", s.Spec.PartCode);
            _info.SetValue("품명", s.Spec.PartName);
            ReelInfo reel = s.State == SlotState.Ok ? s.Reel : null;
            _info.SetValue("릴 잔량(개)", reel == null ? "" : FeederRules.Count(reel.Quantity));
            _info.SetValue("MSL 노출(h)", reel == null || !reel.ExposureHours.HasValue ? "" : FeederRules.Hours(reel.ExposureHours.Value));
        }

        private static ApcLampValue Lamp(ScanResult r)
        {
            switch (r)
            {
                case ScanResult.Ok: return new ApcLampValue(StatusKind.Run, "OK");
                case ScanResult.LowQuantity: return new ApcLampValue(StatusKind.Warn, "잔량 경고");
                case ScanResult.Mismatch: return new ApcLampValue(StatusKind.Alarm, "불일치");
                default: return new ApcLampValue(StatusKind.Alarm, "MSL 초과");
            }
        }

        // ---- 셋업 완료 ----

        private void OpenComplete()
        {
            int ok = OkCount(), used = UsedCount();
            using (var dlg = new SetupCompleteDialog(_source.ModelName, used, ok))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.CompleteSetup(dlg.ForemanBadge, ok);
                _done = true;
                SetJudge("셋업 완료", _source.ModelName + " · 사용 " + used + "슬롯 OK", StatusKind.Run);
                Refresh2();
            }
        }
    }
}
