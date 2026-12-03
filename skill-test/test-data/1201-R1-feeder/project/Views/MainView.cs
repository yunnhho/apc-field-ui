using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>
    /// 메인 화면. 위: 스캔 줄(작업 지시·슬롯·릴·작업자). 왼쪽: 판정판 → 완료 버튼(Primary) → 카드 → 최근 스캔.
    /// 오른쪽: 피더 뱅크 20슬롯 표. 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// 스캔 순서는 작업 지시 → 작업자 → (슬롯 → 릴) 반복.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int SlotCount = 20;
        private const int MaxRecentRows = 15;   // 최근 스캔 표가 스크롤 없이 보여 주는 줄 수(render 안내값)
        private const int PollMs = 1000;
        private const int MaxListedSlots = 4;   // 완료 불가 사유에 나열하는 대기 슬롯 수

        private static readonly Regex WoPattern = new Regex(@"^WO-\d{6}-\d{3}$");
        private static readonly Regex SlotPattern = new Regex(@"^FS-(\d{2})$");
        private static readonly Regex ReelPattern = new Regex(@"^RL-.+-\d{6}$");
        private static readonly Regex BadgePattern = new Regex(@"^EMP-\d{5}$");

        private const int ColState = 0, ColSlot = 1, ColPart = 2, ColReel = 3, ColRemain = 4, ColExposed = 5, ColNote = 6;

        private readonly IMainViewSource _source;
        private readonly ApcScanBox _woBox = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("WO-") };
        private readonly ApcScanBox _slotBox = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("FS-") };
        private readonly ApcScanBox _reelBox = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("RL-") };
        private readonly ApcScanBox _operatorBox = new ApcScanBox { ScanOnly = true, Accepts = c => c.StartsWith("EMP-") };
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _complete;
        private readonly Label _completeReason = Caption("");
        private readonly ApcNoticeBar _unsent = new ApcNoticeBar { Status = StatusKind.Warn };
        private readonly TableLayoutPanel _unsentRow;
        private readonly ApcValueCard _okCard = Card("OK 슬롯", "개");
        private readonly ApcValueCard _waitCard = Card("대기 슬롯", "개");
        private readonly ApcValueCard _lowCard = Card("잔량 경고", "개");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcGrid _slots = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
        private readonly ApcGrid _recent = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly Timer _poll = new Timer { Interval = PollMs };

        // 셋업 상태
        private FeederList _list;   // null = 작업 지시 스캔 전
        private string _workOrder = "", _operatorId = "", _supervisorId = "";
        private bool _completed, _running;
        private int _pendingSlot;   // 슬롯만 스캔하고 릴을 기다리는 번호(0 = 없음)
        private readonly SlotFill[] _fills = new SlotFill[SlotCount + 1];   // 인덱스 = 슬롯 번호
        private List<ScanRecord> _scans = new List<ScanRecord>();   // 최신이 앞

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("SMT 피더 셋업 검증")
        {
            _source = source;
            _running = source.IsMounterRunning();

            _woBox.Width = S(220); _slotBox.Width = S(110); _reelBox.Width = S(330); _operatorBox.Width = S(150);

            _complete = Button("셋업 완료 확인", ApcButtonVariant.Primary, 170);

            BuildSlotGrid();
            BuildRecentGrid();

            // 값을 먼저 넣어 PreferredWidth를 잰 뒤(가장 긴 값 기준) Row 안에서 Dock 없이 그 폭으로 둔다
            _strip.SetItems("모델", "마운터", "생산 허가");
            _strip.SetValue("모델", "MB-A720");
            _strip.SetValue("마운터", "운전 중");
            _strip.SetValue("생산 허가", "OFF");
            _strip.Dock = DockStyle.None;
            _strip.Width = _strip.PreferredWidth;

            _unsentRow = Columns(_unsent.Height, new Control[] { _unsent });

            var history = Button("셋업 이력", ApcButtonVariant.Normal, 120);
            history.Click += (s, e) => OpenHistory();

            var left = new Panel { Dock = DockStyle.Fill, BackColor = Color.Transparent };
            left.Controls.Add(Titled("최근 스캔", _recent));
            left.Controls.Add(Row(_strip));
            left.Controls.Add(Columns(S(110), new Control[] { _okCard, _waitCard, _lowCard }));
            left.Controls.Add(_unsentRow);
            left.Controls.Add(Row(_complete, _completeReason));
            left.Controls.Add(Columns(S(160), new Control[] { _judge }));

            Body.Controls.Add(FillColumns(new Control[] { left, Titled("피더 뱅크 슬롯", _slots, history) }, new[] { 34f, 66f }));
            Body.Controls.Add(Row(Caption("작업 지시"), _woBox, Caption("슬롯"), _slotBox, Caption("릴"), _reelBox, Caption("작업자"), _operatorBox));

            LoadSession(source.LoadSession());
            RefreshAll();

            // 이벤트는 마지막에 연결한다(생성 중 값 설정이 이벤트를 일으키지 않게)
            _woBox.Scanned += (s, e) => e.Accepted = OnWorkOrder(e.Code);
            _slotBox.Scanned += (s, e) => e.Accepted = OnSlot(e.Code);
            _reelBox.Scanned += (s, e) => e.Accepted = OnReel(e.Code);
            _operatorBox.Scanned += (s, e) => e.Accepted = OnOperator(e.Code);
            _complete.Click += (s, e) => OpenCompleteDialog();
            _poll.Tick += (s, e) => PollMounter();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null)
            {
                _woBox.Attach(form); _slotBox.Attach(form); _reelBox.Attach(form); _operatorBox.Attach(form);   // 생성자 시점엔 폼이 없다
            }
            _poll.Start();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _poll.Dispose();
            base.Dispose(disposing);
        }

        // ── 구성 ──────────────────────────────────────────────────────────
        private void BuildSlotGrid()
        {
            _slots.Columns.Add(new ApcLampColumn());
            _slots.Columns.Add("slot", "슬롯");
            _slots.Columns.Add("part", "부품 코드");
            _slots.Columns.Add("reel", "릴 바코드");
            _slots.Columns.Add("remain", "잔량(개)");
            _slots.Columns.Add("exposed", "노출 시간(h)");
            _slots.Columns.Add("note", "내용");
            _slots.Columns[ColSlot].Width = S(70);
            _slots.Columns[ColPart].Width = S(180);
            _slots.Columns[ColReel].Width = S(250);
            _slots.Columns[ColRemain].Width = S(100);
            _slots.Columns[ColExposed].Width = S(130);
            _slots.Columns[ColNote].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;   // 긴 글 열만 Fill
            _slots.Columns[ColNote].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            for (int i = 1; i <= SlotCount; i++) _slots.Rows.Add(new ApcLampValue(StatusKind.Stop, "대기"), i.ToString("00"), "", "", "", "", "");
        }

        private void BuildRecentGrid()
        {
            _recent.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _recent.Columns.Add("time", "시각");
            _recent.Columns.Add("slot", "슬롯");
            _recent.Columns.Add("note", "내용");
            _recent.Columns["time"].Width = S(90);
            _recent.Columns["slot"].Width = S(70);
            _recent.Columns["note"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _recent.Columns["note"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }

        private void LoadSession(SetupSession s)
        {
            if (s == null) return;
            _workOrder = s.WorkOrder; _list = s.List; _operatorId = s.OperatorId;
            _completed = s.Completed; _supervisorId = s.SupervisorId;
            _scans = s.Scans.ToList();
            foreach (SlotFill f in s.Fills) _fills[f.Slot] = f;
            _woBox.Text = _workOrder;
            _operatorBox.Text = _operatorId;
            if (_scans.Count > 0) _reelBox.Text = _scans[0].ReelBarcode;
        }

        // ── 상태에서 파생되는 값 ──────────────────────────────────────────
        private bool IsUsed(int slot) { FeederSlot s = _list == null ? null : _list.Find(slot); return s != null && s.Used; }

        private int CountOk() { return _fills.Count(f => f != null); }

        private int CountLow() { return _fills.Count(f => f != null && f.LowQty); }

        private List<int> WaitingSlots()
        {
            return _list == null ? new List<int>() : Enumerable.Range(1, SlotCount).Where(i => IsUsed(i) && _fills[i] == null).ToList();
        }

        private string BlockReason()
        {
            if (_list == null) return "작업 지시를 먼저 스캔하세요";
            if (_running) return "마운터 운전 중에는 셋업 스캔을 할 수 없습니다";
            if (_completed) return "셋업이 완료되었습니다 · 새 작업 지시를 스캔하세요";
            if (_operatorId.Length == 0) return "작업자 사원증을 먼저 스캔하세요";
            return null;
        }

        // 가장 최근 스캔이 이 슬롯에서 거부됐으면 그 이유(그 뒤 OK가 들어가면 사라진다)
        private ScanRecord LastScanOf(int slot) { return _scans.FirstOrDefault(r => r.Slot == slot); }

        // ── 스캔 ──────────────────────────────────────────────────────────
        private bool OnWorkOrder(string code)
        {
            if (!WoPattern.IsMatch(code)) return Reject("작업 지시 바코드가 아닙니다 · " + code);
            if (_running) return Reject("마운터 운전 중에는 셋업 스캔을 할 수 없습니다");
            if (_list != null && !_completed && CountOk() > 0)
            {
                // 진행 중인 셋업을 버리는 일이라 스캔 처리가 끝난 뒤 확인한다
                BeginInvoke(new Action(() => ConfirmNewWorkOrder(code)));
                return true;
            }
            return StartWorkOrder(code);
        }

        private void ConfirmNewWorkOrder(string code)
        {
            string message = "진행 중인 셋업(OK " + CountOk() + "개)을 버리고 " + code + " 작업을 새로 시작합니다.";
            if (ApcDialog.Confirm(FindForm(), message)) StartWorkOrder(code);
            else _woBox.Text = _workOrder;
        }

        private bool StartWorkOrder(string code)
        {
            FeederList list = _source.GetFeederList(code);
            if (list == null) return Reject("작업 지시 조회 실패 · MES 응답 없음");
            _list = list; _workOrder = code; _completed = false; _supervisorId = ""; _pendingSlot = 0;
            Array.Clear(_fills, 0, _fills.Length);
            _scans = new List<ScanRecord>();
            _slotBox.Text = ""; _reelBox.Text = "";
            _source.SetProductionPermit(false);   // 새 작업 지시 → 생산 시작 허가 OFF
            Persist();
            RefreshAll();
            return true;
        }

        private bool OnOperator(string code)
        {
            if (!BadgePattern.IsMatch(code)) return Reject("사원증이 아닙니다 · " + code);
            _operatorId = code;
            Persist();
            RefreshAll();
            return true;
        }

        private bool OnSlot(string code)
        {
            string block = BlockReason();
            if (block != null) return Reject(block);
            Match m = SlotPattern.Match(code);
            int slot = m.Success ? int.Parse(m.Groups[1].Value) : 0;
            if (slot < 1 || slot > SlotCount) return Reject("슬롯 바코드가 아닙니다 · " + code);
            _pendingSlot = slot;
            RefreshAll();
            return true;
        }

        private bool OnReel(string code)
        {
            string block = BlockReason();
            if (block != null) return Reject(block);
            if (_pendingSlot == 0) return Reject("슬롯 바코드를 먼저 스캔하세요 · 스캔 순서는 슬롯 → 릴");
            if (!ReelPattern.IsMatch(code)) return Reject("릴 바코드가 아닙니다 · " + code);

            int slot = _pendingSlot;
            ReelInfo reel = _source.GetReel(code);
            JudgeResult result = ReelJudge.Judge(_list, slot, reel);
            var record = new ScanRecord(DateTime.Now, _workOrder, _list.Model, slot, code, reel == null ? "" : reel.PartNo,
                result.Verdict, result.Reason, _operatorId, "");
            _scans.Insert(0, record);
            _source.AddScanRecord(record);   // 거부 스캔도 이력에 남긴다
            if (result.Accepted) _fills[slot] = new SlotFill(slot, code, reel, record.Time);   // OK 슬롯 재스캔 = 릴 교체, 새 판정으로 덮어쓴다
            // 거부된 스캔은 슬롯 상태를 바꾸지 않는다
            _pendingSlot = 0;
            _slotBox.Text = "";
            Persist();
            RefreshAll();
            return result.Accepted;   // 거부면 입력칸이 빨갛게 번쩍이고 경고음
        }

        private bool Reject(string message)
        {
            if (IsHandleCreated) BeginInvoke(new Action(() => ApcDialog.Warn(FindForm(), message)));   // 스캔 처리 뒤에 경고창
            return false;
        }

        private void Persist()
        {
            _source.SaveSession(new SetupSession(_workOrder, _list, _operatorId, _fills.Where(f => f != null).ToList(), _scans, _completed, _supervisorId));
        }

        private void PollMounter()
        {
            bool running = _source.IsMounterRunning();
            if (running == _running) return;
            _running = running;
            RefreshAll();
        }

        // ── 완료 · 이력 ───────────────────────────────────────────────────
        private void OpenCompleteDialog()
        {
            using (var dlg = new SetupCompleteDialog(_workOrder, _list.Model, _list.UsedCount, CountOk(), CountLow(), _source))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _supervisorId = dlg.Supervisor;
            }
            _completed = true;
            _source.SetProductionPermit(true);
            var result = new SetupResult(_workOrder, _list.Model, _fills.Where(f => f != null).ToList(), _operatorId, _supervisorId, DateTime.Now);
            bool sent = _source.SaveSetupResult(result);
            Persist();
            RefreshAll();
            if (!sent) ApcDialog.Warn(FindForm(), "MES 전송에 실패했습니다 · PC에 저장했고 미전송으로 표시합니다.");
        }

        private void OpenHistory()
        {
            using (var form = new HistoryForm(_source)) form.ShowDialog(FindForm());
        }

        // ── 화면 갱신 ─────────────────────────────────────────────────────
        private void RefreshAll()
        {
            RefreshSlots();
            RefreshRecent();
            RefreshCards();
            RefreshStrip();
            RefreshComplete();
            RefreshUnsent();
            RefreshJudge();
        }

        private void RefreshSlots()
        {
            for (int i = 1; i <= SlotCount; i++)
            {
                DataGridViewRow row = _slots.Rows[i - 1];
                FeederSlot slot = _list == null ? null : _list.Find(i);
                SlotFill fill = _fills[i];
                bool used = slot != null && slot.Used;
                row.Cells[ColState].Value = _list != null && !used ? new ApcLampValue(StatusKind.Stop, "미사용")
                    : fill == null ? new ApcLampValue(StatusKind.Stop, "대기")
                    : fill.LowQty ? new ApcLampValue(StatusKind.Warn, "잔량 경고") : new ApcLampValue(StatusKind.Run, "OK");
                row.Cells[ColPart].Value = used ? slot.PartNo : "";
                row.Cells[ColReel].Value = fill == null ? "" : fill.ReelBarcode;
                row.Cells[ColRemain].Value = fill == null ? "" : fill.RemainQty.ToString("#,0");
                row.Cells[ColExposed].Value = fill == null || fill.Msl == 0 ? "" : fill.ExposedHours.ToString("0.0");
                ShowSlotNote(row.Cells[ColNote], i, fill);
            }
        }

        private void ShowSlotNote(DataGridViewCell cell, int slot, SlotFill fill)
        {
            ScanRecord last = LastScanOf(slot);
            StatusKind? kind = null;
            string text = "";
            if (last != null && !last.Accepted) { text = ScanVerdictText.Word(last.Verdict) + " · " + last.Reason; kind = StatusKind.Alarm; }
            else if (fill != null && fill.LowQty) { text = ReelJudge.LowQtyReason(fill.RemainQty); kind = StatusKind.Warn; }
            cell.Value = text;
            // 이상한 칸만 글자색 + 굵게(행 배경은 칠하지 않는다)
            cell.Style.ForeColor = kind.HasValue ? ApcTheme.StatusText(kind.Value) : Color.Empty;
            cell.Style.Font = kind.HasValue ? ApcTheme.GetFont(FontStyle.Bold) : null;
        }

        private void RefreshRecent()
        {
            _recent.Rows.Clear();
            foreach (ScanRecord r in _scans.Take(MaxRecentRows))
            {
                int row = _recent.Rows.Add(new ApcLampValue(ScanVerdictText.Kind(r.Verdict), ScanVerdictText.Word(r.Verdict)),
                    r.Time.ToString("HH:mm:ss"), r.Slot.ToString("00"), r.Accepted && r.Verdict == ScanVerdict.Ok ? r.PartNo : r.Reason);
                if (!r.Accepted)
                {
                    _recent.Rows[row].Cells[3].Style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                    _recent.Rows[row].Cells[3].Style.Font = ApcTheme.GetFont(FontStyle.Bold);
                }
            }
        }

        private void RefreshCards()
        {
            bool has = _list != null;
            int low = CountLow();
            _okCard.Value = has ? CountOk().ToString() : "";
            _okCard.Footer = has ? "사용 슬롯 " + _list.UsedCount + "개" : "";
            _waitCard.Value = has ? WaitingSlots().Count.ToString() : "";
            _lowCard.Value = has ? low.ToString() : "";
            _lowCard.Footer = "잔량 " + ReelJudge.LowQtyThreshold + "개 미만";
            _lowCard.ValueStatus = low > 0 ? StatusKind.Warn : (StatusKind?)null;   // 집계 카드: 테두리 없이 글자색만
            foreach (ApcValueCard c in new[] { _okCard, _waitCard, _lowCard }) c.Status = has ? StatusKind.Run : StatusKind.Stop;
        }

        private void RefreshStrip()
        {
            _strip.SetValue("모델", _list == null ? "" : _list.Model);
            _strip.SetValue("마운터", _running ? "운전 중" : "정지");
            _strip.SetValue("생산 허가", _completed ? "ON" : "OFF");
        }

        private void RefreshComplete()
        {
            List<int> waiting = WaitingSlots();
            string reason = _list == null ? "작업 지시 스캔 필요"
                : _completed ? "셋업 완료됨"
                : _running ? "마운터 운전 중"
                : _operatorId.Length == 0 ? "작업자 사원증 스캔 필요"
                : waiting.Count > 0 ? "슬롯 " + string.Join("·", waiting.Take(MaxListedSlots).Select(n => n.ToString("00")))
                    + (waiting.Count > MaxListedSlots ? " 외 " + (waiting.Count - MaxListedSlots) + "개" : "") + " 대기 중"
                : "";
            _complete.Enabled = reason.Length == 0;
            _completeReason.Text = reason;
        }

        private void RefreshUnsent()
        {
            IList<string> unsent = _source.GetUnsentWorkOrders();
            _unsentRow.Visible = unsent.Count > 0;
            if (unsent.Count == 0) return;
            _unsent.Text = "셋업 결과 미전송 " + unsent.Count + "건";
            _unsent.Detail = unsent[0] + " · PC에 저장됨";
        }

        // 판정판 우선순위: 작업 지시 전 → 운전 중(스캔 금지) → 완료 → 릴 대기 → 전 슬롯 OK → 직전 스캔 판정
        private void RefreshJudge()
        {
            ScanRecord last = _scans.Count > 0 ? _scans[0] : null;
            if (_list == null) Show("READY", "작업 지시를 스캔하세요", StatusKind.Stop);
            else if (_running) Show("운전 중", "마운터 운전 중 · 셋업 스캔 금지", StatusKind.Warn);
            else if (_completed) Show("셋업 완료", "생산 시작 허가 ON · 반장 " + _supervisorId, StatusKind.Run);
            else if (_pendingSlot > 0) Show("슬롯 " + _pendingSlot.ToString("00"), "릴 바코드를 스캔하세요", StatusKind.Stop);
            else if (last == null) Show("READY", "슬롯 → 릴 순서로 스캔하세요", StatusKind.Stop);
            else if (last.Accepted && WaitingSlots().Count == 0)
                Show("전 슬롯 OK", "사용 슬롯 " + _list.UsedCount + "개 모두 OK · 셋업 완료 확인 가능", StatusKind.Run);
            else if (last.Verdict == ScanVerdict.Ok) Show("OK", "슬롯 " + last.Slot.ToString("00") + " · " + last.PartNo, StatusKind.Run);
            else if (last.Verdict == ScanVerdict.OkLowQty) Show("잔량 경고", "슬롯 " + last.Slot.ToString("00") + " OK · " + last.Reason, StatusKind.Warn);
            else Show(ScanVerdictText.Word(last.Verdict), "슬롯 " + last.Slot.ToString("00") + " · " + last.Reason, StatusKind.Alarm);
        }

        private void Show(string text, string sub, StatusKind kind)
        {
            _judge.Text = text;
            _judge.SubText = sub;
            _judge.Status = kind;
        }
    }
}
