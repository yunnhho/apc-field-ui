using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using BlisterPackOutput.Data;

namespace BlisterPackOutput.Views
{
    /// <summary>
    /// 블리스터 포장 실적·불량 입력. 스캔·수량 입력 줄 → 판정판(달성률)·양품·(옆) → 실적 마감(Primary) → 현재 작업 지시 → 불량 유형·불량률 → 시간대별 실적.
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const string ScreenTitle = "블리스터 포장 실적 입력";
        private static readonly QtyKind[] KindOrder = { QtyKind.SealingDefect, QtyKind.PocketEmpty, QtyKind.PrintDefect, QtyKind.FoilTear };
        private static readonly string[] KindNames = { "실링 불량", "포켓 빈칸", "인쇄 불량", "호일 찢김" };

        private readonly IMainViewSource _source;
        private readonly ApcScanBox _scan = new ApcScanBox { ScanOnly = true };
        private readonly ApcComboBox _kind = new ApcComboBox();
        private readonly ApcNumericBox _qty = new ApcNumericBox { Minimum = 0, Maximum = 99999, Increment = 10, DecimalPlaces = 0 };
        private readonly ApcButton _register = Button("등록", ApcButtonVariant.Normal);
        private readonly Label _registerReason = Caption("");
        private readonly ApcButton _close = Button("실적 마감", ApcButtonVariant.Primary, 160);
        private readonly Label _closeReason = Caption("");
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcValueCard _good = Card("양품 수량", "블리스터");
        private readonly ApcValueCard _seal = Card("실링 불량", "블리스터");
        private readonly ApcValueCard _pocket = Card("포켓 빈칸", "블리스터");
        private readonly ApcValueCard _print = Card("인쇄 불량", "블리스터");
        private readonly ApcValueCard _foil = Card("호일 찢김", "블리스터");
        private readonly ApcValueCard _rate = Card("불량률", "%");
        private readonly ApcInfoStrip _strip = new ApcInfoStrip();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base(ScreenTitle)
        {
            _source = source;
            _scan.Width = S(300);
            _kind.Items.AddRange(KindNames);
            _kind.SelectedIndex = 0;
            _kind.Width = S(160);
            _qty.Width = S(130);
            _qty.Clear();

            _strip.SetItems("작업 지시", "제품명", "배치 번호", "목표 수량", "포장 단위");
            _strip.Dock = DockStyle.Fill;

            _grid.Columns.Add(new ApcLampColumn());
            _grid.Columns.Add("hour", "시간대");
            _grid.Columns.Add("good", "양품(블리스터)");
            _grid.Columns.Add("defect", "불량(블리스터)");
            _grid.Columns.Add("sum", "누계(블리스터)");
            _grid.Columns.Add("note", "내용");
            // 짧은 값 열뿐이면 남는 폭을 고르게 나눈다
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;

            // 도킹은 나중에 추가한 컨트롤부터 → 표(Fill) 먼저, 아래 줄부터 위로
            Body.Controls.Add(Titled("시간대별 실적", _grid));
            Body.Controls.Add(Columns(S(120), new Control[] { _seal, _pocket, _print, _foil, _rate }));
            Body.Controls.Add(Columns(_strip.Height, new Control[] { _strip }));
            Body.Controls.Add(Row(_close, _closeReason));
            Body.Controls.Add(Columns(S(220), new Control[] { _judge, _good }, new[] { 75f, 25f }));
            Body.Controls.Add(Row(Caption("작업 지시"), _scan, Caption("구분"), _kind, Caption("수량 (블리스터)"), _qty, _register, _registerReason));

            Reload();

            // 이벤트는 마지막에 연결(생성 중 Clear·Rows.Add가 일으키지 않게)
            _scan.Scanned += OnScanned;
            _qty.ValueChanged += (s, e) => UpdateButtons();
            _register.Click += (s, e) => Register();
            _close.Click += (s, e) => CloseWork();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private static ApcValueCard Card(string title, string unit)
        {
            return new ApcValueCard { Title = title, Unit = unit, Dock = DockStyle.Fill };
        }

        // 스캔 처리(빨간 깜빡임)가 끝난 뒤 경고창 — 스캔 이벤트 안에서 모달을 열지 않는다
        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(FindForm(), message)));
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string code = e.Code.Trim();
            var running = _source.GetActiveWorkOrder();
            if (!PackRules.IsWorkOrderCode(code)) { e.Accepted = false; WarnAfterScan("작업 지시 바코드가 아닙니다 · " + code); return; }
            if (running != null) { e.Accepted = false; WarnAfterScan("진행 중인 작업 지시 " + running.Code + "를 먼저 마감하세요."); return; }
            if (_source.FindWorkOrder(code) == null) { e.Accepted = false; WarnAfterScan("등록되지 않은 작업 지시 · " + code); return; }
            _source.StartWorkOrder(code);
            _scan.Clear();
            Reload();
        }

        private void Register()
        {
            _qty.Commit();
            if (!CanRegister()) return;
            _source.AddQuantity(KindOrder[_kind.SelectedIndex], (int)_qty.Value);
            _qty.Clear();
            Reload();
        }

        private void CloseWork()
        {
            var wo = _source.GetActiveWorkOrder();
            if (wo == null) return;
            int defect = DefectTotal();
            using (var dlg = new CloseDialog(wo.Code, _source.GetQuantity(QtyKind.Good), defect))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.CloseWorkOrder(dlg.WorkerBadge, dlg.QaBadge);
            }
            Reload();
            ApcDialog.Alert(FindForm(), wo.Code + " 실적을 마감했습니다.");
        }

        private bool CanRegister() { return _source.GetActiveWorkOrder() != null && _qty.HasValue && _qty.Value >= 1; }

        private int DefectTotal()
        {
            return _source.GetQuantity(QtyKind.SealingDefect) + _source.GetQuantity(QtyKind.PocketEmpty)
                 + _source.GetQuantity(QtyKind.PrintDefect) + _source.GetQuantity(QtyKind.FoilTear);
        }

        private void UpdateButtons()
        {
            bool active = _source.GetActiveWorkOrder() != null;
            _register.Enabled = CanRegister();
            _registerReason.Text = !active ? "작업 지시 스캔 필요" : !_qty.HasValue ? "수량 입력 필요" : _qty.Value < 1 ? "수량은 1 이상" : "";
            _close.Enabled = active;
            _closeReason.Text = active ? "" : "작업 지시 스캔 필요";
        }

        /// <summary>데이터 소스 상태를 화면 전체에 반영한다(스캔·등록·마감 뒤 호출).</summary>
        private void Reload()
        {
            var wo = _source.GetActiveWorkOrder();
            UpdateButtons();
            if (wo == null) { ShowIdle(); return; }

            int good = _source.GetQuantity(QtyKind.Good), defect = DefectTotal();
            var records = _source.GetHourlyRecords();
            bool over = PackRules.IsOverLimit(good, defect);
            double achieved = 100.0 * good * wo.PiecesPerBlister / wo.TargetPieces;
            int remaining = Math.Max(0, wo.TargetBlisters - good);

            _judge.Status = over ? StatusKind.Warn : StatusKind.Run;
            _judge.Text = "달성률 " + PackRules.Percent(achieved) + " %";
            _judge.SubText = over
                ? "불량률 " + PackRules.Percent(PackRules.DefectRatePercent(good, defect)) + " % (한도 " + PackRules.Percent(PackRules.DefectRateLimitPercent) + ") · 마감 시 QA 승인"
                : remaining > 0 ? "남은 수량 " + PackRules.Count(remaining) + " 블리스터" : "목표 수량 달성";

            _strip.SetValue("작업 지시", wo.Code);
            _strip.SetValue("제품명", wo.ProductName);
            _strip.SetValue("배치 번호", wo.BatchNo);
            _strip.SetValue("목표 수량", PackRules.Count(wo.TargetPieces) + "정 (" + PackRules.Count(wo.TargetBlisters) + " 블리스터)");
            _strip.SetValue("포장 단위", wo.PackLabel);

            ShowCard(_good, good, StatusKind.Run, PackRules.Count(good * wo.PiecesPerBlister) + "정 · 목표 " + PackRules.Count(wo.TargetPieces) + "정");
            ShowCard(_seal, _source.GetQuantity(QtyKind.SealingDefect), StatusKind.Run, "");
            ShowCard(_print, _source.GetQuantity(QtyKind.PrintDefect), StatusKind.Run, "");
            ShowCard(_foil, _source.GetQuantity(QtyKind.FoilTear), StatusKind.Run, "");

            int pocket = _source.GetQuantity(QtyKind.PocketEmpty);
            var lastPocket = records.LastOrDefault(r => r.PocketEmpty > 0);
            ShowCard(_pocket, pocket, StatusKind.Run, lastPocket == null ? "" : HourLabel(lastPocket.Hour) + " 발생");
            _pocket.ValueStatus = pocket > 0 ? StatusKind.Alarm : (StatusKind?)null;   // 합계라 글자색만, 빨간 테두리 없음

            ShowCard(_rate, 0, over ? StatusKind.Warn : StatusKind.Run, "불량 합계 " + PackRules.Count(defect) + " 블리스터");
            _rate.Value = good + defect == 0 ? "" : PackRules.Percent(PackRules.DefectRatePercent(good, defect));

            ShowHourly(records);
        }

        private void ShowIdle()
        {
            _judge.Status = StatusKind.Stop;
            _judge.Text = "대기";
            _judge.SubText = "작업 지시를 스캔하세요";
            foreach (var c in new[] { _good, _seal, _pocket, _print, _foil, _rate })
            {
                c.Value = "";
                c.Footer = "";
                c.Status = StatusKind.Stop;
                c.ValueStatus = null;
            }
            foreach (var name in new[] { "작업 지시", "제품명", "배치 번호", "목표 수량", "포장 단위" }) _strip.SetValue(name, "");
            _grid.Rows.Clear();
        }

        private static void ShowCard(ApcValueCard card, int value, StatusKind status, string footer)
        {
            card.Value = PackRules.Count(value);
            card.Status = status;
            card.Footer = footer;
        }

        private void ShowHourly(System.Collections.Generic.IList<HourlyRecord> records)
        {
            _grid.Rows.Clear();
            int sum = 0;
            var rows = records.Select(r => { sum += r.Good; return new { Record = r, Sum = sum }; }).Reverse().ToList();   // 최신 시간대가 위
            foreach (var item in rows)
            {
                var r = item.Record;
                bool pocket = r.PocketEmpty > 0;
                string note = pocket ? "포켓 빈칸 " + r.PocketEmpty + "건" : item.Record == records.Last() ? "진행 중" : "정상";
                int index = _grid.Rows.Add(pocket ? StatusKind.Alarm : StatusKind.Run, HourLabel(r.Hour),
                    PackRules.Count(r.Good), PackRules.Count(r.Defect), PackRules.Count(item.Sum), note);
                if (!pocket) continue;
                foreach (int col in new[] { 3, 5 })
                {
                    var style = _grid.Rows[index].Cells[col].Style;
                    style.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
                    style.Font = ApcTheme.GetFont(FontStyle.Bold);
                }
            }
        }

        private static string HourLabel(int hour)
        {
            return hour.ToString("00") + ":00~" + ((hour + 1) % 24).ToString("00") + ":00";
        }
    }
}
