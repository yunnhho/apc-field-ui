using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using LineBalanceBoard.Data;

namespace LineBalanceBoard.Views
{
    /// <summary>
    /// 작업자 배치 변경: 선택 공정(읽기 전용) → 사원증 스캔 → 그 작업자의 공정 자격 표 → [배치].
    /// 자격 없음·만료·현재 작업자와 같음이면 [배치]가 막히고 이유가 버튼 옆에 보인다. 막힘을 풀 수 있는 입력칸은 없다(다른 사원증을 스캔해야 한다).
    /// </summary>
    internal sealed class AssignWorkerDialog : ApcForm
    {
        private static readonly Regex BadgeFormat = new Regex(@"^EMP-\d{5}$");

        private readonly IMainViewSource _source;
        private readonly ProcessInfo _process;
        private readonly IList<ProcessInfo> _all;
        private readonly ApcScanBox _scan = new ApcScanBox { ScanOnly = true };
        private readonly ApcTextBox _name = new ApcTextBox { ReadOnly = true };
        private readonly ApcGrid _grid = new ApcGrid { ReadOnly = true, ClearInitialSelection = false };
        private readonly ApcButton _confirm = new ApcButton { Text = "배치", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;
        private Worker _worker;

        // 샘플: OP50에 만료된 작업자(강태오)를 스캔한 막힌 상태
        public AssignWorkerDialog() : this(new SampleMainViewSource(), "OP50", "EMP-10388") { }

        public AssignWorkerDialog(IMainViewSource source, string processId, string scannedBadge = null)
        {
            _source = source;
            _all = source.GetProcesses();
            _process = Find(processId);
            SetupDialog("작업자 배치 변경", 620);

            var current = source.FindWorker(_process.WorkerBadge);
            var strip = new ApcInfoStrip { Height = ApcTheme.Px(ApcLayout.FieldHeight) };
            strip.SetItems("공정", "작업 내용", "현재 작업자");
            strip.SetValue("공정", _process.Id);
            strip.SetValue("작업 내용", _process.Work);
            strip.SetValue("현재 작업자", current == null ? "" : current.Name);
            AddContent(SectionTitle("선택 공정"));
            AddContent(strip);

            AddContent(SectionTitle("새 작업자"));
            AddFieldRow("사원증 (스캔)", _scan);
            AddFieldRow("작업자", _name);

            AddContent(SectionTitle("공정 자격"));
            _grid.Columns.Add(new ApcLampColumn { HeaderText = "자격" });
            _grid.Columns.Add("id", "공정");
            _grid.Columns.Add("expiry", "만료일");
            foreach (DataGridViewColumn c in _grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            foreach (var p in _all) _grid.Rows.Add(null, p.Id + "  " + p.Work, "");
            _grid.CurrentCell = _grid.Rows[_all.IndexOf(_process)].Cells[1];   // 대상 공정 행 표시
            _grid.Height = ApcGrid.HeightForRows(_all.Count);
            AddContent(_grid);

            _note = SetFooterNote("");
            _confirm.Click += (s, e) => Confirm();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음

            _scan.Attach(this);
            _scan.Scanned += (s, e) => e.Accepted = OnScan(e.Code);
            if (scannedBadge != null) { _scan.Text = scannedBadge; OnScan(scannedBadge); }
            else ShowWorker();
        }

        /// <summary>OK로 닫혔을 때 새 작업자 사원증.</summary>
        public string NewBadge { get; private set; }

        private ProcessInfo Find(string id)
        {
            foreach (var p in _all) if (p.Id == id) return p;
            throw new ArgumentException("알 수 없는 공정: " + id);
        }

        private bool OnScan(string code)
        {
            code = (code ?? "").Trim();
            Worker found = BadgeFormat.IsMatch(code) ? _source.FindWorker(code) : null;
            if (found == null)
            {
                _worker = null;
                ShowWorker();
                string msg = BadgeFormat.IsMatch(code) ? "등록되지 않은 사원증입니다 · " + code : "사원증 형식이 아닙니다 · EMP-nnnnn 사원증을 스캔하세요";
                BeginInvoke(new Action(() => ApcDialog.Warn(this, msg)));   // 스캔 처리가 끝난 뒤 경고
                return false;
            }
            _worker = found;
            ShowWorker();
            return true;
        }

        // 작업자 → 이름·자격 표·[배치] 가능 여부와 이유 (판정은 LineJudge 한 곳)
        private void ShowWorker()
        {
            _name.Text = _worker == null ? "" : _worker.Name;
            for (int i = 0; i < _all.Count; i++)
            {
                var cells = _grid.Rows[i].Cells;
                if (_worker == null) { cells[0].Value = null; cells[2].Value = ""; continue; }
                var q = LineJudge.Qualify(_worker, _all[i].Id, _source.Today);
                DateTime? expiry = _worker.ExpiryOf(_all[i].Id);
                cells[0].Value = new ApcLampValue(LineJudge.QualKind(q), LineJudge.QualWord(q));
                cells[2].Value = expiry.HasValue ? expiry.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : "";
            }

            string reason = BlockReason(out bool alarm);
            _confirm.Enabled = reason.Length == 0;
            _note.Text = reason;
            _note.ForeColor = alarm ? ApcTheme.StatusText(StatusKind.Alarm) : ApcTheme.C(ApcTheme.Current.Colors.Text);
        }

        // 막힌 이유(없으면 ""). 모든 미충족 조건을 한 줄에
        private string BlockReason(out bool alarm)
        {
            alarm = false;
            if (_worker == null) return "사원증을 스캔하세요";
            var q = LineJudge.Qualify(_worker, _process.Id, _source.Today);
            if (q != QualState.Valid)
            {
                alarm = true;
                DateTime? expiry = _worker.ExpiryOf(_process.Id);
                return _process.Id + (q == QualState.Expired ? " 자격 만료 " + expiry.Value.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : " 자격 없음")
                    + " · 다른 사원증 스캔";
            }
            if (_worker.Badge == _process.WorkerBadge) return "현재 작업자와 같음 · 다른 사원증 스캔";
            return "";
        }

        private void Confirm()
        {
            bool alarm;
            string reason = BlockReason(out alarm);
            if (reason.Length > 0) { ApcDialog.Warn(this, reason); return; }   // 막힘은 버튼 상태와 별개로 한 번 더 확인
            if (!ApcDialog.Confirm(this, _process.Id + " 작업자를 " + _worker.Name + "(으)로 변경할까요?", "배치", ApcButtonVariant.Primary)) return;
            NewBadge = _worker.Badge;
            DialogResult = DialogResult.OK;
        }
    }
}
