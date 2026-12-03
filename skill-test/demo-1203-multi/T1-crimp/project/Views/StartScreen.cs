using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using CrimpCellOps.Data;

namespace CrimpCellOps.Views
{
    /// <summary>
    /// 작업 시작: 지시 스캔 → 투입 자재 3종 스캔(OK/NG) → 사원증 스캔 → [작업 시작].
    /// 스캔 칸 5개는 Accepts로 코드 종류를 나눠 받으므로 포커스와 무관하게 스캔한다.
    /// </summary>
    internal sealed class StartScreen : ScreenBase
    {
        private const int WireRow = 1, TerminalRow = 2, ApplicatorRow = 3, BadgeRow = 4, CheckCount = 4;
        private static readonly string[] RowNames = { "작업 지시", "전선 릴", "단자 릴", "어플리케이터", "작업자 사원증" };
        private const int ScanWidth = 300, ButtonWidth = 170, CaptionWidth = 150, ScanRowPitch = 46;

        private sealed class Check
        {
            public Check(StatusKind status, string word, string content) { Status = status; Word = word; Content = content; }
            public StatusKind Status { get; }
            public string Word { get; }
            public string Content { get; }
        }

        private static readonly Check Waiting = new Check(StatusKind.Stop, "대기", "");

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcButton _start = Button("▶ 작업 시작", ApcButtonVariant.Primary, ButtonWidth);
        private readonly Label _startReason = Caption("");
        private readonly ApcScanBox _orderScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _wireScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _terminalScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _applicatorScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcScanBox _badgeScan = new ApcScanBox { ScanOnly = true };
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcValueCard _target = new ApcValueCard { Title = "목표 수량", Unit = "EA", Dock = DockStyle.Fill };
        private readonly ApcValueCard _life = new ApcValueCard { Title = "어플리케이터 수명 사용", Unit = "%", Dock = DockStyle.Fill };
        private readonly ApcBar _lifeBar = new ApcBar { Dock = DockStyle.Bottom, Minimum = 0, Maximum = CrimpRules.ApplicatorLife, Value = double.NaN };
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true, FillRows = true };
        private readonly Check[] _checks = new Check[RowNames.Length];
        private WorkOrder _order;

        public event EventHandler WorkStarted;

        public StartScreen() : this(new SampleMainViewSource()) { }

        public StartScreen(IMainViewSource source) : base("작업 시작")
        {
            _source = source;
            _judge.Margin = new Padding(0);
            foreach (var box in AllScans()) box.Width = S(ScanWidth);
            _orderScan.Accepts = c => c.StartsWith(CrimpRules.OrderPrefix, StringComparison.Ordinal);
            _wireScan.Accepts = c => c.StartsWith(CrimpRules.WirePrefix, StringComparison.Ordinal);
            _terminalScan.Accepts = c => c.StartsWith(CrimpRules.TerminalPrefix, StringComparison.Ordinal);
            _applicatorScan.Accepts = c => c.StartsWith(CrimpRules.ApplicatorPrefix, StringComparison.Ordinal);
            _badgeScan.Accepts = c => c.StartsWith(CrimpRules.BadgePrefix, StringComparison.Ordinal);

            _strip.SetItems("지시", "제품", "전선 규격", "단자 품번", "어플리케이터");

            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _grid.Columns.Add("item", "항목");
            _grid.Columns.Add("content", "내용");
            _grid.Columns[1].AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            _grid.Columns[2].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns[2].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
            for (int i = 0; i < RowNames.Length; i++) _grid.Rows.Add(null, RowNames[i], "");

            _start.Click += (s, e) => StartWork();

            var lifePanel = new Panel { Dock = DockStyle.Fill };
            lifePanel.Controls.Add(_life);
            lifePanel.Controls.Add(_lifeBar);
            _lifeBar.Height = S(40);
            var infoRow = Columns(S(130) + S(40), new Control[] { _target, lifePanel }, new[] { 50f, 50f });
            var stripRow = Columns(_strip.Height, new Control[] { _strip });

            var scanPanel = new Panel { Dock = DockStyle.Fill };
            scanPanel.Controls.Add(ScanRow("작업자 사원증", _badgeScan));
            scanPanel.Controls.Add(ScanRow("어플리케이터", _applicatorScan));
            scanPanel.Controls.Add(ScanRow("단자 릴", _terminalScan));
            scanPanel.Controls.Add(ScanRow("전선 릴", _wireScan));
            scanPanel.Controls.Add(ScanRow("작업 지시", _orderScan));
            Body.Controls.Add(Columns(TitledHeight(S(ScanRowPitch) * RowNames.Length), new Control[] { Titled("스캔", scanPanel), Titled("투입 확인", _grid) }, new[] { 35f, 65f }));
            Body.Controls.Add(infoRow);
            Body.Controls.Add(stripRow);
            Body.Controls.Add(Row(_start, _startReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            _orderScan.Scanned += (s, e) => e.Accepted = OnOrderScanned(e.Code);
            _wireScan.Scanned += (s, e) => e.Accepted = OnWireScanned(e.Code);
            _terminalScan.Scanned += (s, e) => e.Accepted = OnTerminalScanned(e.Code);
            _applicatorScan.Scanned += (s, e) => e.Accepted = OnApplicatorScanned(e.Code);
            _badgeScan.Scanned += (s, e) => e.Accepted = OnBadgeScanned(e.Code);
            Reset();
        }

        private static FlowLayoutPanel ScanRow(string name, ApcScanBox box)
        {
            var caption = Caption(name);
            caption.AutoSize = false;
            caption.Width = S(CaptionWidth);
            return Row(caption, box);
        }

        private IEnumerable<ApcScanBox> AllScans()
        {
            return new[] { _orderScan, _wireScan, _terminalScan, _applicatorScan, _badgeScan };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form == null) return;
            foreach (var box in AllScans()) box.Attach(form);
        }

        /// <summary>처음 상태(또는 작업 종료 뒤)로 되돌린다.</summary>
        public void Reset()
        {
            _order = null;
            for (int i = 0; i < _checks.Length; i++) _checks[i] = Waiting;
            foreach (var box in AllScans()) box.Text = "";
            ShowOrder();
            Refresh2();
        }

        // ---- 스캔 처리: 반환값 = 스캔 자체를 받았는가(NG 판정이어도 받은 것) ----
        private bool OnOrderScanned(string code)
        {
            if (_source.GetCurrent() != null) return false;
            WorkOrder order = CrimpRules.IsOrderCode(code) ? _source.FindOrder(code) : null;
            if (order == null)
            {
                _order = null;
                for (int i = 1; i < CheckCount; i++) _checks[i] = Waiting;
                _checks[0] = new Check(StatusKind.Alarm, "NG", code + " · 등록되지 않은 작업 지시");
                _wireScan.Text = _terminalScan.Text = _applicatorScan.Text = "";
                ShowOrder();
                Refresh2();
                return false;
            }
            _order = order;
            _checks[0] = new Check(StatusKind.Run, "OK", order.OrderNo);
            for (int i = 1; i < CheckCount; i++) _checks[i] = Waiting;   // 지시가 바뀌면 자재는 다시 스캔
            _wireScan.Text = _terminalScan.Text = _applicatorScan.Text = "";
            ShowOrder();
            Refresh2();
            return true;
        }

        private bool OnWireScanned(string code)
        {
            if (!NeedOrder(code)) return false;
            string spec = CrimpRules.ParseWireSpec(code);
            _checks[WireRow] = spec == null ? new Check(StatusKind.Alarm, "NG", code + " · 전선 릴 바코드 형식 아님")
                : spec == _order.WireSpec ? new Check(StatusKind.Run, "OK", code)
                : new Check(StatusKind.Alarm, "NG", code + " · 전선 규격 불일치 (지시 " + _order.WireSpec + ")");
            Refresh2();
            return true;
        }

        private bool OnTerminalScanned(string code)
        {
            if (!NeedOrder(code)) return false;
            string part = CrimpRules.ParseTerminalPartNo(code);
            _checks[TerminalRow] = part == null ? new Check(StatusKind.Alarm, "NG", code + " · 단자 릴 바코드 형식 아님")
                : part == _order.TerminalPartNo ? new Check(StatusKind.Run, "OK", code)
                : new Check(StatusKind.Alarm, "NG", code + " · 단자 품번 불일치 (지시 " + _order.TerminalPartNo + ")");
            Refresh2();
            return true;
        }

        private bool OnApplicatorScanned(string code)
        {
            if (!NeedOrder(code)) return false;
            int hits = CrimpRules.IsApplicatorCode(code) ? _source.GetApplicatorHits(code) : -1;
            ShowLife(code, hits);
            if (hits < 0) _checks[ApplicatorRow] = new Check(StatusKind.Alarm, "NG", code + " · 등록되지 않은 어플리케이터");
            else if (code != _order.ApplicatorId) _checks[ApplicatorRow] = new Check(StatusKind.Alarm, "NG", code + " · 어플리케이터 불일치 (지시 " + _order.ApplicatorId + ")");
            else
            {
                StatusKind life = CrimpRules.JudgeApplicator(hits);
                _checks[ApplicatorRow] = life == StatusKind.Alarm ? new Check(StatusKind.Alarm, "NG", code + " · 수명 초과, 교체 후 다시 스캔")
                    : life == StatusKind.Warn ? new Check(StatusKind.Warn, "주의", code + " · 수명 임박, 교체 준비")
                    : new Check(StatusKind.Run, "OK", code);
            }
            Refresh2();
            return true;
        }

        private bool OnBadgeScanned(string code)
        {
            if (!CrimpRules.IsBadge(code))
            {
                _checks[BadgeRow] = new Check(StatusKind.Alarm, "NG", code + " · 사원증 바코드 형식 아님");
                Refresh2();
                return false;
            }
            _checks[BadgeRow] = new Check(StatusKind.Run, "OK", code);
            Refresh2();
            return true;
        }

        /// <summary>지시를 먼저 스캔해야 자재를 비교할 수 있다. 아니면 경고창(스캔 처리가 끝난 뒤).</summary>
        private bool NeedOrder(string code)
        {
            if (_source.GetCurrent() != null) return false;
            if (_order != null) return true;
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), "먼저 작업 지시를 스캔하세요: " + code)));
            return false;
        }

        // ---- 표시 ----
        private void ShowOrder()
        {
            _strip.SetValue("지시", _order == null ? "" : _order.OrderNo);
            _strip.SetValue("제품", _order == null ? "" : _order.Product);
            _strip.SetValue("전선 규격", _order == null ? "" : _order.WireSpec);
            _strip.SetValue("단자 품번", _order == null ? "" : _order.TerminalPartNo);
            _strip.SetValue("어플리케이터", _order == null ? "" : _order.ApplicatorId);
            _target.Value = _order == null ? "" : CrimpRules.Qty(_order.TargetQty);
            _target.Status = _order == null ? StatusKind.Stop : StatusKind.Run;
            ShowLife(null, -1);
        }

        private void ShowLife(string id, int hits)
        {
            if (hits < 0)
            {
                _life.Value = "";
                _life.Footer = "";
                _life.Status = StatusKind.Stop;
                _lifeBar.Value = double.NaN;
                _lifeBar.Reference = double.NaN;
                return;
            }
            _life.Value = CrimpRules.Percent(CrimpRules.ApplicatorPercent(hits));
            _life.Footer = id + " · " + CrimpRules.Qty(hits) + " / " + CrimpRules.Qty(CrimpRules.ApplicatorLife) + " 타";
            _life.Status = CrimpRules.JudgeApplicator(hits);
            _lifeBar.Value = hits;
            _lifeBar.Status = _life.Status;
            _lifeBar.Reference = CrimpRules.ApplicatorLife * CrimpRules.ApplicatorWarnPercent / 100.0;
        }

        private void Refresh2()
        {
            for (int i = 0; i < _checks.Length; i++)
            {
                _grid.Rows[i].Cells[0].Value = new ApcLampValue(_checks[i].Status, _checks[i].Word);
                _grid.Rows[i].Cells[2].Value = _checks[i].Content;
            }
            bool running = _source.GetCurrent() != null;
            foreach (var box in AllScans()) box.Enabled = !running;
            ShowJudge(running);
            ShowStartButton(running);
        }

        private void ShowJudge(bool running)
        {
            if (running)
            {
                WorkSnapshot cur = _source.GetCurrent();
                Set(StatusKind.Warn, "진행 중 지시 있음", cur.OrderNo + " · 먼저 작업 종료 (생산 진행 화면)");
                return;
            }
            if (_order == null)
            {
                bool ng = _checks[0].Status == StatusKind.Alarm;
                Set(ng ? StatusKind.Alarm : StatusKind.Stop, ng ? "작업 지시 NG" : "지시 스캔 대기", ng ? _checks[0].Content : "작업 지시 바코드를 스캔하세요");
                return;
            }
            for (int i = 1; i < RowNames.Length; i++)
                if (_checks[i].Status == StatusKind.Alarm) { Set(StatusKind.Alarm, RowNames[i] + " NG", _checks[i].Content); return; }
            string pending = PendingNames();
            if (pending.Length > 0) { Set(StatusKind.Stop, "스캔 대기", "다음: " + pending); return; }
            bool warn = _checks[ApplicatorRow].Status == StatusKind.Warn;
            Set(warn ? StatusKind.Warn : StatusKind.Run, "시작 가능", warn ? _checks[ApplicatorRow].Content : _order.OrderNo + " · [작업 시작]을 누르세요");
        }

        private void Set(StatusKind status, string text, string sub)
        {
            _judge.Status = status;
            _judge.Text = text;
            _judge.SubText = sub;
        }

        private string PendingNames()
        {
            var names = new List<string>();
            for (int i = 1; i < RowNames.Length; i++) if (_checks[i].Status == StatusKind.Stop) names.Add(RowNames[i]);
            return string.Join(" · ", names.ToArray());
        }

        private void ShowStartButton(bool running)
        {
            string reason = UnmetReason(running);
            _start.Enabled = reason.Length == 0;
            _startReason.Text = reason;
        }

        /// <summary>시작할 수 없는 이유를 모두 나열한다(없으면 빈 글자).</summary>
        private string UnmetReason(bool running)
        {
            if (running) return "진행 중 지시를 먼저 종료";
            if (_order == null) return "작업 지시 스캔 필요";
            var unmet = new List<string>();
            for (int i = 1; i < RowNames.Length; i++)
            {
                if (_checks[i].Status == StatusKind.Stop) unmet.Add(RowNames[i] + " 스캔");
                else if (_checks[i].Status == StatusKind.Alarm) unmet.Add(RowNames[i] + " NG");
            }
            return string.Join(" · ", unmet.ToArray());
        }

        private void StartWork()
        {
            if (_order == null || UnmetReason(false).Length > 0) return;
            _source.StartWork(_order, _checks[BadgeRow].Content);
            Refresh2();
            var handler = WorkStarted;
            if (handler != null) handler(this, EventArgs.Empty);
        }
    }
}
