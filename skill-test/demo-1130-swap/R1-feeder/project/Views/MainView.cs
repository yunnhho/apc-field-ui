using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>
    /// SMT 피더 셋업 검증 메인 화면: 스캔 줄 → 판정판(마지막 스캔 결과) + 진행·마운터·허가 카드 → 셋업 완료 버튼 → 피더 뱅크 20슬롯.
    /// 스캔 순서는 작업 지시 → (슬롯 → 릴)×n. 데이터는 IMainViewSource에서만 받는다.
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int SlotCount = 20;
            private const string BadgePrefix = "EMP-";
        private static readonly Regex WorkOrderCode = new Regex(@"^WO-\d{6}-\d{3}$");
        private static readonly Regex SlotCode = new Regex(@"^FS-(0[1-9]|1[0-9]|20)$");
        private static readonly Regex ReelCode = new Regex(@"^RL-[A-Z0-9-]+-\d{6}$");

        private sealed class SlotRow
        {
            public FeederSlot Def;
            public string Reel = "";
            public int Remain;
            public bool Done;
            public bool Low;
            public DateTime At;
        }

        private readonly IMainViewSource _source;
        private readonly SlotRow[] _rows = new SlotRow[SlotCount];
        private FeederList _list;
        private string _workOrder = "";
        private string _operator;
        private string _supervisor = "";
        private int _current;
        private bool _permitted;
        private bool _unsent;

        private readonly ApcScanBox _scan = new ApcScanBox();
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.None };
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _progress = Card("셋업 진행", "슬롯");
        private readonly ApcValueCard _mounter = Card("마운터", "");
        private readonly ApcValueCard _permit = Card("생산 시작 허가", "");
        private readonly ApcGrid _bank = NewBank();
        private readonly ApcButton _complete;
        private readonly Label _reason = Caption("");

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("SMT 2라인 피더 셋업 검증")
        {
            _source = source;
            _operator = source.OperatorId;
            for (int i = 0; i < SlotCount; i++) _rows[i] = new SlotRow();

            _scan.Width = S(340);
            _strip.SetItems("작업 지시", "모델", "현재 슬롯", "작업자");
            var history = Button("이력 조회", ApcButtonVariant.Normal, 120);
            history.Click += (s, e) => OpenHistory();
            _complete = Button("셋업 완료", ApcButtonVariant.Primary, 150);
            _complete.Click += (s, e) => OpenCompleteDialog();

            // Fill(피더 뱅크)을 먼저, 그다음 아래 줄부터 위로
            Body.Controls.Add(Titled("피더 뱅크 슬롯 01 ~ 20", _bank));
            Body.Controls.Add(Row(_complete, _reason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _progress, _mounter, _permit }, new[] { 46f, 18f, 18f, 18f }));
            Body.Controls.Add(Row(Caption("스캔"), _scan, _strip, history));

            RestoreSession();
            _scan.Scanned += (s, e) => e.Accepted = HandleScan(e.Code);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        // ---- 시작 상태 ----

        private void RestoreSession()
        {
            var session = _source.GetCurrentSession();
            if (session == null)
            {
                ShowJudge(StatusKind.Stop, "READY", "작업 지시를 스캔하세요");
                Reload();
                return;
            }
            _list = _source.GetFeederList(session.WorkOrder);
            _workOrder = session.WorkOrder;
            ResetRows();
            foreach (var p in session.Scans) ApplyReel(p.Slot, p.ReelBarcode, p.Time, false);
            Reload();
        }

        // ---- 스캔 처리 ----

        private bool HandleScan(string code)
        {
            if (_source.IsMounterRunning()) return Reject("마운터 운전 중에는 셋업 스캔을 할 수 없습니다.");
            if (WorkOrderCode.IsMatch(code)) return StartWorkOrder(code);
            if (code.StartsWith(BadgePrefix)) { _operator = code; Reload(); return true; }
            if (_list == null) return Reject("작업 지시를 먼저 스캔하세요.");
            if (_permitted) return Reject("셋업이 완료되었습니다. 다시 하려면 작업 지시를 스캔하세요.");
            if (SlotCode.IsMatch(code)) return ScanSlot(int.Parse(code.Substring(3)));
            if (ReelCode.IsMatch(code)) return ScanReel(code);
            return Reject("알 수 없는 바코드입니다 · " + code);
        }

        private bool StartWorkOrder(string code)
        {
            var list = _source.GetFeederList(code);
            if (list == null) return Reject("MES에서 작업 지시를 찾을 수 없습니다 · " + code);
            _list = list;
            _workOrder = code;
            _permitted = false;
            _unsent = false;
            _supervisor = "";
            _current = 0;
            _source.ResetPermit();
            ResetRows();
            ShowJudge(StatusKind.Stop, "READY", "슬롯 바코드를 스캔하세요");
            Reload();
            return true;
        }

        private bool ScanSlot(int slot)
        {
            _current = slot;
            var def = _rows[slot - 1].Def;
            if (def != null && def.Used) ShowJudge(StatusKind.Run, "슬롯 " + slot.ToString("00"), "릴을 스캔하세요");
            else ShowJudge(StatusKind.Warn, "슬롯 " + slot.ToString("00") + " 미사용", "릴을 꽂을 수 없는 슬롯입니다");
            Reload();
            return true;
        }

        private bool ScanReel(string code)
        {
            if (_current == 0) return Reject("슬롯 바코드를 먼저 스캔하세요. 릴만 스캔하면 거부됩니다.");
            if (_source.GetReel(code) == null) return Reject("MES 릴 조회에 실패했습니다 · " + code);
            ApplyReel(_current, code, DateTime.Now, true);
            Reload();
            return true;   // 판정이 NG여도 스캔 자체는 정상 수신
        }

        // 판정 한 건: 슬롯 상태·판정판 갱신(+이력). 판정은 FeederRules 한 곳.
        private void ApplyReel(int slot, string reelBarcode, DateTime at, bool live)
        {
            _current = slot;
            var info = _source.GetReel(reelBarcode);
            var v = FeederRules.Judge(_list, slot, info);
            var row = _rows[slot - 1];
            string name = "슬롯 " + slot.ToString("00");
            if (live)
                _source.AddRecord(new SetupRecord(at, _workOrder, _list.Model, slot, reelBarcode, info.PartNo,
                    v.Result, v.LowRemain, v.Reason, _operator, ""));

            if (!v.Accepted)
            {
                ShowJudge(StatusKind.Alarm, name + " NG", v.Reason);   // 거부는 슬롯 상태를 바꾸지 않는다
                return;
            }
            row.Reel = reelBarcode;
            row.Remain = info.RemainQty;
            row.Done = true;
            row.Low = v.LowRemain;
            row.At = at;
            _current = 0;
            if (v.LowRemain) ShowJudge(StatusKind.Warn, name + " OK", v.Reason);
            else ShowJudge(StatusKind.Run, name + " OK", reelBarcode);
        }

        private bool Reject(string message)
        {
            var form = FindForm();
            BeginInvoke(new Action(() => ApcDialog.Warn(form, message)));   // 스캔 이벤트 중에는 처리 뒤에 띄운다
            return false;
        }

        // ---- 셋업 완료 ----

        private void OpenCompleteDialog()
        {
            int used = UsedCount(), ok = DoneCount(), low = LowCount();
            using (var dlg = new SetupCompleteDialog(_workOrder, _list.Model, used, ok, low, _source.IsSupervisor))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _supervisor = dlg.Supervisor;
            }
            var results = _rows.Where(r => r.Done).Select(r => new SetupRecord(r.At, _workOrder, _list.Model, r.Def.Slot, r.Reel,
                r.Def.PartNo, ScanResult.Ok, r.Low, "", _operator, _supervisor)).ToArray();
            bool sent = _source.CompleteSetup(_workOrder, _list.Model, results, _supervisor);
            _permitted = true;
            _unsent = !sent;
            _current = 0;
            ShowJudge(StatusKind.Run, "생산 시작 허가", _workOrder + " · 반장 " + _supervisor);
            Reload();
            if (_unsent) ApcDialog.Warn(FindForm(), "MES 전송에 실패해 PC에 저장했습니다. 연결되면 다시 전송합니다.");
        }

        private void OpenHistory()
        {
            using (var form = new HistoryForm(_source)) form.ShowDialog(FindForm());
        }

        // ---- 표시 ----

        private void ResetRows()
        {
            for (int i = 0; i < SlotCount; i++)
                _rows[i] = new SlotRow { Def = _list == null ? null : _list.Find(i + 1) };
        }

        private int UsedCount() { return _rows.Count(r => r.Def != null && r.Def.Used); }
        private int DoneCount() { return _rows.Count(r => r.Done); }
        private int LowCount() { return _rows.Count(r => r.Done && r.Low); }

        private void ShowJudge(StatusKind status, string text, string sub)
        {
            _judge.Status = status;
            _judge.Text = text;
            _judge.SubText = sub;
        }

        private void Reload()
        {
            bool running = _source.IsMounterRunning();
            int used = UsedCount(), done = DoneCount(), low = LowCount();
            int pending = used - done;

            _strip.SetValue("작업 지시", _workOrder);
            _strip.SetValue("모델", _list == null ? "" : _list.Model);
            _strip.SetValue("현재 슬롯", _current == 0 ? "" : _current.ToString("00"));
            _strip.SetValue("작업자", _operator);
            _strip.Width = _strip.PreferredWidth;

            _progress.Value = _list == null ? "" : done + " / " + used;
            _progress.Status = _list == null ? StatusKind.Stop : StatusKind.Run;
            _progress.Footer = _list == null ? "" : "미사용 " + (SlotCount - used) + " · 잔량 경고 " + low;

            _mounter.Value = running ? "운전 중" : "정지";
            _mounter.Status = running ? StatusKind.Run : StatusKind.Stop;
            _mounter.Footer = running ? "셋업 스캔 금지" : "셋업 스캔 가능";

            _permit.Value = _permitted ? "허가" : "불가";
            _permit.Status = _permitted ? StatusKind.Run : StatusKind.Stop;
            _permit.Footer = _permitted ? (_unsent ? "MES 미전송" : "반장 " + _supervisor) : "셋업 완료 전";
            _permit.FooterStatus = _unsent ? StatusKind.Warn : (StatusKind?)null;

            if (_list != null && pending == 0 && !_permitted && !running && _current == 0 && _judge.Status != StatusKind.Alarm)
                ShowJudge(StatusKind.Run, "전 슬롯 OK", "셋업 완료를 눌러 반장 승인을 받으세요");

            string why = running ? "마운터 운전 중 · 셋업 완료 불가"
                : _list == null ? "작업 지시 스캔 전"
                : _permitted ? "생산 시작 허가됨"
                : pending > 0 ? "OK가 아닌 슬롯 " + pending + "개 · 셋업 완료 불가"
                : "";
            _complete.Enabled = why.Length == 0;
            _reason.Text = why;

            FillBank();
        }

        private void FillBank()
        {
            var grid = _bank;
            grid.Rows.Clear();
            for (int i = 0; i < SlotCount; i++)
            {
                var r = _rows[i];
                int idx = grid.Rows.Add(StateOf(i + 1, r), (i + 1).ToString("00"), r.Def == null || !r.Def.Used ? "" : r.Def.PartNo,
                    r.Def == null || !r.Def.Used ? "" : r.Def.PartName, r.Reel, r.Done ? r.Remain.ToString("#,0") : "");
                if (r.Done && r.Low)
                {
                    var cell = grid.Rows[idx].Cells["remain"];
                    cell.Style.ForeColor = ApcTheme.StatusText(StatusKind.Warn);
                    cell.Style.Font = ApcTheme.GetFont(System.Drawing.FontStyle.Bold);
                }
            }
        }

        // 완료 = Run, 지금 확인 중인 슬롯 = Warn, 아직 = Stop. 잔량 경고는 OK + Warn 단어.
        private object StateOf(int slot, SlotRow r)
        {
            if (r.Def == null) return null;
            if (!r.Def.Used) return new ApcLampValue(StatusKind.Stop, "미사용");
            if (r.Done) return r.Low ? new ApcLampValue(StatusKind.Warn, "잔량 경고") : new ApcLampValue(StatusKind.Run, "OK");
            return slot == _current ? new ApcLampValue(StatusKind.Warn, "확인 중") : new ApcLampValue(StatusKind.Stop, "대기");
        }

        private static ApcGrid NewBank()
        {
            var g = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
            g.Columns.Add(new ApcLampColumn { HeaderText = "상태" });
            g.Columns.Add("slot", "슬롯");
            g.Columns.Add("part", "부품 코드");
            g.Columns.Add("name", "품명");
            g.Columns.Add("reel", "릴 바코드");
            g.Columns.Add("remain", "잔량(개)");
            // 짧은 값 열뿐이라 남는 폭을 나눈다. 긴 바코드 열에 더 준다.
            foreach (DataGridViewColumn c in g.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            g.Columns["slot"].FillWeight = 45;
            g.Columns["part"].FillWeight = 100;
            g.Columns["name"].FillWeight = 130;
            g.Columns["reel"].FillWeight = 140;
            g.Columns["remain"].FillWeight = 60;
            return g;
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }
    }
}
