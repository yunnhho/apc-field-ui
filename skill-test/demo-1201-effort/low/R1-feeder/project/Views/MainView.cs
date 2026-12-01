using System;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>
    /// 메인 화면: 판정판(마지막 스캔 결과) → 스캔 + 셋업 완료 → 작업 정보 → 20슬롯 현황.
    /// 스캔 순서는 작업 지시 → (슬롯 → 릴)*. 판정은 FeederJudge 한 곳.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private static readonly Regex WoPattern = new Regex(@"^WO-\d{6}-\d{3}$");
        private static readonly Regex SlotPattern = new Regex(@"^FS-(\d{2})$");
        private const string ReadyText = "작업 지시를 스캔하세요";

        private sealed class SlotState
        {
            public bool Ok;
            public bool Warn;
            public string ReelBarcode = "";
            public ReelInfo Reel;
            public DateTime ScannedAt;
        }

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill, Text = "READY", SubText = ReadyText, Status = StatusKind.Stop };
        private readonly ApcValueCard _okCard = new ApcValueCard { Title = "OK 슬롯", Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcValueCard _warnCard = new ApcValueCard { Title = "잔량 경고", Unit = "개", Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcButton _complete = Button("셋업 완료", ApcButtonVariant.Primary, 130);
        private readonly Label _completeReason = Caption("");
        private readonly ApcNoticeBar _notice = new ApcNoticeBar { Dock = DockStyle.Fill };
        private readonly TableLayoutPanel _noticeRow;
        private readonly ApcInfoStrip _info = new ApcInfoStrip();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
        private readonly SlotState[] _slots = new SlotState[FeederList.SlotCount + 1];

        private FeederList _list;
        private int _pendingSlot;       // 슬롯을 스캔했고 릴을 기다리는 슬롯(없으면 0)
        private bool _completed;        // 반장 승인 완료(생산 시작 허가 ON)
        private bool _unsent;           // MES 저장 실패 → 미전송
        private string _foreman = "";
        private bool _restoring;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("SMT 피더 셋업 검증")
        {
            _source = source;
            for (int i = 1; i < _slots.Length; i++) _slots[i] = new SlotState();

            _scan.Width = S(380);
            _judge.Margin = new Padding(0, 0, S(12), 0);
            _okCard.Unit = "개";
            _info.SetItems("작업 지시", "모델", "라인", "작업자", "생산 시작 허가");

            _grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            _grid.Columns.Add("slot", "슬롯");
            _grid.Columns.Add("part", "부품 코드");
            _grid.Columns.Add("name", "품명");
            _grid.Columns.Add("reel", "릴 바코드");
            _grid.Columns.Add("qty", "잔량(개)");
            _grid.Columns.Add("exp", "노출 시간(h)");
            foreach (DataGridViewColumn c in _grid.Columns)
            {
                if (c is ApcLampColumn) continue;
                c.SortMode = DataGridViewColumnSortMode.NotSortable;
                if (c.Name == "name") { c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft; }
                else c.Width = S(c.Name == "reel" ? 260 : c.Name == "part" ? 180 : 140);
            }

            var history = Button("셋업 이력", ApcButtonVariant.Normal, 130);
            history.Click += (s, e) => OpenHistory();
            _complete.Click += (s, e) => CompleteSetup();
            _noticeRow = Columns(S(44), new Control[] { _notice });
            _noticeRow.Visible = false;

            Body.Controls.Add(Titled("피더 뱅크 슬롯 현황", _grid, history));
            Body.Controls.Add(Row(_info));
            Body.Controls.Add(Row(Caption("스캔"), _scan, _complete, _completeReason));
            Body.Controls.Add(_noticeRow);
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _okCard, _warnCard }, new[] { 60f, 20f, 20f }));

            // 이어하던 셋업 복원(소리·경고창 없이). 이벤트 연결은 마지막.
            _restoring = true;
            foreach (var code in _source.GetRestoredScans()) Process(code);
            _restoring = false;
            Refresh_();
            _scan.Scanned += (s, e) => e.Accepted = Process(e.Code);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        // ---- 스캔 처리 ----

        /// <summary>스캔 한 건. 반환: 받아들였는가(false면 빨간 깜빡임·경고음).</summary>
        private bool Process(string code)
        {
            if (_source.IsMounterRunning())
            {
                ShowNotice();
                SetJudge("스캔 잠금", StatusKind.Stop, "마운터 운전 중 · 셋업 스캔 금지");
                return false;
            }
            if (code.StartsWith("WO-")) return ScanWo(code);
            if (_list == null) return Reject("작업 지시를 먼저 스캔하세요.", "작업 지시 필요", "작업 지시를 먼저 스캔하세요", true);
            if (code.StartsWith("FS-")) return ScanSlot(code);
            if (code.StartsWith("RL-")) return ScanReel(code);
            return Reject("알 수 없는 바코드입니다. (" + code + ")", "알 수 없는 바코드", code, true);
        }

        private bool ScanWo(string code)
        {
            if (!WoPattern.IsMatch(code)) return Reject("작업 지시 형식이 아닙니다. (" + code + ")", "작업 지시 오류", code, true);
            if (_list != null && !_restoring && AnyOk() &&
                !ApcDialog.Confirm(FindForm(), "새 작업 지시를 스캔하면 지금까지의 셋업 진행이 지워집니다. 계속할까요?", "계속", ApcButtonVariant.Normal))
                return false;
            var list = _source.GetFeederList(code);
            if (list == null) return Reject("MES에 없는 작업 지시입니다. (" + code + ")", "작업 지시 오류", "MES에 없는 작업 지시 · " + code, true);
            _list = list;
            _pendingSlot = 0;
            _completed = false;
            _unsent = false;
            _foreman = "";
            for (int i = 1; i < _slots.Length; i++) _slots[i] = new SlotState();
            _source.SetProductionPermit(false);   // 새 작업 지시 → M200 OFF
            SetJudge("READY", StatusKind.Stop, "슬롯 바코드를 스캔하세요");
            Refresh_();
            return true;
        }

        private bool ScanSlot(string code)
        {
            var m = SlotPattern.Match(code);
            int slot = m.Success ? int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture) : 0;
            if (slot < 1 || slot > FeederList.SlotCount) return Reject("슬롯 번호가 1~20이 아닙니다. (" + code + ")", "슬롯 오류", code, true);
            _pendingSlot = slot;
            if (!_list.Get(slot).Used) SetJudge("SLOT " + slot.ToString("00"), StatusKind.Warn, "미사용 슬롯 · 릴을 꽂지 마세요");
            else SetJudge("SLOT " + slot.ToString("00"), StatusKind.Warn, "릴 바코드를 스캔하세요");
            Refresh_();
            return true;
        }

        private bool ScanReel(string code)
        {
            if (_pendingSlot == 0)
                return Reject("슬롯 바코드를 먼저 스캔하세요. (릴 먼저 스캔은 거부됩니다)", "릴 거부", "슬롯 바코드를 먼저 스캔하세요", true);
            var reel = _source.GetReel(code);
            if (reel == null) return Reject("MES 릴 조회에 실패했습니다. (" + code + ")", "릴 조회 실패", code, true);

            int slot = _pendingSlot;
            string label = "슬롯 " + slot.ToString("00");
            var r = FeederJudge.Evaluate(_list, slot, reel);
            if (!r.Accepted)
            {
                // 거부된 스캔은 슬롯 상태를 바꾸지 않는다(이전 OK 유지). 이력에는 남긴다(RecordScan 자리).
                SetJudge("NG", StatusKind.Alarm, label + " " + r.Verdict + " · " + r.Reason);
                Refresh_();
                return false;
            }
            bool replaced = _slots[slot].Ok;
            _slots[slot] = new SlotState { Ok = true, Warn = r.Warn, ReelBarcode = code, Reel = reel, ScannedAt = DateTime.Now };
            _pendingSlot = 0;
            if (_completed) { _completed = false; _foreman = ""; _source.SetProductionPermit(false); }   // 승인 뒤 교체 → 재승인
            string tail = r.Warn ? r.Reason : _list.Get(slot).PartNo;
            if (replaced && !r.Warn) tail = "릴 교체 · " + _list.Get(slot).PartNo;
            SetJudge(r.Warn ? "OK · 잔량 경고" : "OK", r.Warn ? StatusKind.Warn : StatusKind.Run, label + " · " + tail);
            Refresh_();
            return true;
        }

        private bool Reject(string warning, string big, string sub, bool warnBox)
        {
            SetJudge(big, StatusKind.Alarm, sub);
            if (warnBox && !_restoring) BeginInvoke((Action)(() => ApcDialog.Warn(FindForm(), warning)));
            return false;
        }

        private void SetJudge(string text, StatusKind status, string sub)
        {
            _judge.Text = text;
            _judge.Status = status;
            _judge.SubText = sub;
        }

        // ---- 셋업 완료 ----

        private void CompleteSetup()
        {
            if (!_complete.Enabled) return;
            using (var dlg = new SetupCompleteDialog(_list.Wo, _list.Model, _list.UsedCount, OkCount(), WarnCount(), _source.HasForemanRole))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                var results = new System.Collections.Generic.List<SlotResult>();
                foreach (var spec in _list.Slots)
                {
                    var st = _slots[spec.Slot];
                    if (spec.Used) results.Add(new SlotResult(spec.Slot, st.ReelBarcode, spec.PartNo, FeederJudge.VerdictOk, st.ScannedAt));
                }
                _foreman = dlg.ForemanId;
                _completed = true;
                _source.SetProductionPermit(true);   // M200 ON
                _unsent = !_source.SaveSetupResult(new SetupResult(_list.Wo, _list.Model, _source.LineName, results, _source.WorkerId, _foreman, DateTime.Now));
                SetJudge("셋업 완료", StatusKind.Run, "생산 시작 허가 · 반장 " + _foreman);
                Refresh_();
            }
        }

        private void OpenHistory()
        {
            using (var form = new HistoryForm(_source)) form.ShowDialog(FindForm());
        }

        // ---- 화면 갱신 ----

        private int OkCount() { int n = 0; for (int i = 1; i < _slots.Length; i++) if (_slots[i].Ok) n++; return n; }
        private int WarnCount() { int n = 0; for (int i = 1; i < _slots.Length; i++) if (_slots[i].Ok && _slots[i].Warn) n++; return n; }
        private bool AnyOk() { return OkCount() > 0; }

        private void ShowNotice()
        {
            _notice.Status = StatusKind.Stop;
            _notice.Text = "마운터 운전 중";
            _notice.Detail = "정지 후 셋업 스캔 가능";
            _noticeRow.Visible = true;
        }

        private void Refresh_()
        {
            bool running = _source.IsMounterRunning();
            if (running) ShowNotice();
            else if (_unsent)
            {
                _notice.Status = StatusKind.Warn;
                _notice.Text = "셋업 결과 미전송";
                _notice.Detail = "PC에 저장됨 · MES 연결 후 재전송";
                _noticeRow.Visible = true;
            }
            else _noticeRow.Visible = false;

            int used = _list == null ? 0 : _list.UsedCount, ok = OkCount(), warn = WarnCount();
            _okCard.Value = _list == null ? "" : ok + " / " + used;
            _okCard.Status = _list == null ? StatusKind.Stop : StatusKind.Run;
            _warnCard.Value = _list == null ? "" : warn.ToString();
            _warnCard.Status = _list == null ? StatusKind.Stop : StatusKind.Run;
            _warnCard.ValueStatus = warn > 0 ? StatusKind.Warn : (StatusKind?)null;

            _info.SetValue("작업 지시", _list == null ? "" : _list.Wo);
            _info.SetValue("모델", _list == null ? "" : _list.Model);
            _info.SetValue("라인", _source.LineName);
            _info.SetValue("작업자", _source.WorkerId);
            _info.SetValue("생산 시작 허가", _list == null ? "" : _completed ? "ON" : "OFF");
            _info.Width = _info.PreferredWidth + S(40);

            UpdateCompleteButton(running, used, ok);
            FillGrid();
        }

        private void UpdateCompleteButton(bool running, int used, int ok)
        {
            string reason = _list == null ? "작업 지시 스캔 전"
                : running ? "마운터 운전 중"
                : ok < used ? "대기 슬롯 " + (used - ok) + "곳 · 완료 불가"
                : _completed ? "승인 완료" : "";
            _complete.Enabled = _list != null && !running && ok == used && !_completed;
            _completeReason.Text = reason;
        }

        private void FillGrid()
        {
            _grid.Rows.Clear();
            if (_list == null) return;
            int next = _pendingSlot;
            if (next == 0) for (int i = 1; i <= FeederList.SlotCount && next == 0; i++) if (_list.Get(i).Used && !_slots[i].Ok) next = i;
            foreach (var spec in _list.Slots)
            {
                var st = _slots[spec.Slot];
                ApcLampValue state = !spec.Used ? new ApcLampValue(StatusKind.Stop, "미사용")
                    : st.Ok && st.Warn ? new ApcLampValue(StatusKind.Warn, "잔량 경고")
                    : st.Ok ? new ApcLampValue(StatusKind.Run, "OK")
                    : spec.Slot == _pendingSlot ? new ApcLampValue(StatusKind.Warn, "릴 대기")
                    : spec.Slot == next ? new ApcLampValue(StatusKind.Warn, "다음")
                    : new ApcLampValue(StatusKind.Stop, "대기");
                string exp = st.Reel != null && st.Reel.Msl >= FeederJudge.MslMinLevel ? FeederJudge.Hours(st.Reel.ExposedHours) : "";
                _grid.Rows.Add(state, spec.Slot.ToString("00"), spec.PartNo, spec.PartName, st.ReelBarcode,
                    st.Reel == null ? "" : st.Reel.RemainQty.ToString("#,0"), exp);
            }
        }
    }
}
