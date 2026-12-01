using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using PlatingLotTracker.Data;
using PlatingLotTracker.Dialogs;

namespace PlatingLotTracker.Views
{
    internal sealed partial class MainView
    {
        private const int PlanLotRows = PlatingRules.MaxLotsPerRack;   // 표 4행 = Lot 3칸 + 합계

        // ---- 표 구성 ----

        private static void FillEvenly(ApcGrid grid)
        {
            foreach (DataGridViewColumn c in grid.Columns) if (!(c is ApcLampColumn)) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
        }

        private void BuildTankGrid()
        {
            _tankGrid.Columns.Add("tank", "도금조");
            _tankGrid.Columns.Add(new ApcLampColumn { Name = "state", HeaderText = "상태" });
            _tankGrid.Columns.Add("lot", "Lot");
            _tankGrid.Columns.Add("sv", "전류 SV(A)");
            _tankGrid.Columns.Add("pv", "전류 PV(A)");
            _tankGrid.Columns.Add("temp", "온도(℃)");
            _tankGrid.Columns.Add("remain", "남은 시간");
            FillEvenly(_tankGrid);
            _tankGrid.Columns["lot"].FillWeight = 160;
        }

        private void BuildPlanGrid()
        {
            _planGrid.Columns.Add("lot", "Lot No.");
            _planGrid.Columns.Add("panels", "판넬 수");
            _planGrid.Columns.Add("spec", "동두께");
            _planGrid.Columns.Add("area", "면적(dm²)");
            _planGrid.Columns.Add("sv", "전류 SV(A)");
            _planGrid.Columns.Add("minutes", "시간(분)");
            FillEvenly(_planGrid);
            for (int i = 0; i <= PlanLotRows; i++) _planGrid.Rows.Add();
            foreach (DataGridViewCell c in _planGrid.Rows[PlanLotRows].Cells) c.Style.Font = ApcTheme.GetFont(FontStyle.Bold);   // 합계 줄 강조
        }

        private void BuildAlarmGrid()
        {
            _alarmGrid.Columns.Add(new ApcLampColumn());
            _alarmGrid.Columns.Add("time", "시각");
            _alarmGrid.Columns.Add("tank", "도금조");
            _alarmGrid.Columns.Add("text", "내용");
            _alarmGrid.Columns["text"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _alarmGrid.Columns["text"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
        }

        // ---- 도금조 현황 ----

        /// <summary>데이터를 다시 읽어 표·판정판·띠를 갱신한다. select = 선택할 행(-1이면 선택 안 함).</summary>
        private void Reload(int select)
        {
            _loading = true;
            _tanks = _source.GetTanks();
            _tankGrid.Rows.Clear();
            foreach (var t in _tanks) AddTankRow(t);
            if (select >= 0) { _tankGrid.Rows[select].Selected = true; _tankGrid.CurrentCell = _tankGrid.Rows[select].Cells[0]; }
            _alarmGrid.Rows.Clear();
            foreach (var a in _source.GetAlarms()) _alarmGrid.Rows.Add(a.Kind, a.Time.ToString("HH:mm:ss"), a.Tank, a.Text);
            _loading = false;
            ShowLineVerdict();
            ShowUnsent();
            ShowSelectedTank();
        }

        private void AddTankRow(TankSnapshot t)
        {
            var v = PlatingRules.TankVerdict(t);
            int row = _tankGrid.Rows.Add(t.No + "조", new ApcLampValue(v.Status, v.RowText), t.LotText,
                t.SvA.HasValue ? PlatingRules.A(t.SvA.Value) : "", t.PvA.HasValue ? PlatingRules.A(t.PvA.Value) : "",
                t.TempC.HasValue ? PlatingRules.Temp(t.TempC.Value) : "", t.Phase == TankPhase.Empty ? "" : PlatingRules.Clock(t.RemainingSec));
            Emphasize(_tankGrid.Rows[row].Cells["pv"], PlatingRules.CurrentStatus(t));
            Emphasize(_tankGrid.Rows[row].Cells["temp"], PlatingRules.TempStatus(t));
        }

        // 기준 밖 값만 상태색 글자 + 굵게(행 배경은 칠하지 않는다)
        private static void Emphasize(DataGridViewCell cell, StatusKind kind)
        {
            if (kind != StatusKind.Alarm && kind != StatusKind.Warn) return;
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        private TankSnapshot SelectedTank()
        {
            var row = _tankGrid.CurrentRow;
            return row == null || row.Index >= _tanks.Count ? null : _tanks[row.Index];
        }

        // 라인 전체 판정: 가장 나쁜 도금조(알람 > 경고). 도금조 선택과 무관.
        private void ShowLineVerdict()
        {
            var bad = _tanks.Select(t => new { Tank = t, V = PlatingRules.TankVerdict(t) }).Where(x => x.V.Status == StatusKind.Alarm || x.V.Status == StatusKind.Warn).ToList();
            if (bad.Count == 0)
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = "정상";
                _judge.SubText = "도금 중 " + _tanks.Count(t => t.Phase == TankPhase.Plating) + "조 · 대기 " + _tanks.Count(t => t.Phase == TankPhase.Empty) + "조";
                return;
            }
            var worst = bad.Any(x => x.V.Status == StatusKind.Alarm) ? StatusKind.Alarm : StatusKind.Warn;
            var group = bad.Where(x => x.V.Status == worst).ToList();
            string word = worst == StatusKind.Alarm ? "알람" : "경고";
            _judge.Status = worst;
            if (group.Count == 1)
            {
                _judge.Text = group[0].Tank.No + "조 " + word;
                _judge.SubText = group[0].V.Detail;
            }
            else
            {
                _judge.Text = word + " " + group.Count + "건";
                _judge.SubText = string.Join(", ", group.Select(x => x.Tank.No + "조 " + x.V.Reason).ToArray());
            }
        }

        private void ShowUnsent()
        {
            var unsent = _source.GetUnsent();
            if (unsent.Count == 0)
            {
                _unsentBar.Status = StatusKind.Run;
                _unsentBar.Text = "SAP 미전송 없음";
                _unsentBar.Detail = "";
                return;
            }
            var first = unsent[0];
            _unsentBar.Status = StatusKind.Warn;
            _unsentBar.Text = "SAP 미전송 " + unsent.Count + "건";
            _unsentBar.Detail = (unsent.Count == 1 ? first.LotNo : first.LotNo + " 외 " + (unsent.Count - 1) + "건") + " · " + first.CompletedAt.ToString("HH:mm:ss") + " 완료분부터";
        }

        // 선택 도금조 상세: 카드 3 + 정보 줄 + 강제 종료 버튼
        private void ShowSelectedTank()
        {
            var t = SelectedTank();
            if (t == null)
            {
                _current.Value = _voltage.Value = _temp.Value = "";
                _current.Footer = _temp.Footer = "";
                _current.Status = _voltage.Status = _temp.Status = StatusKind.Stop;
                foreach (var name in new[] { "도금조", "랙", "투입 Lot", "도금 조건", "남은 시간" }) _strip.SetValue(name, "");
                _force.Enabled = false;
                _forceReason.Text = "도금조 선택 필요";
                return;
            }
            _current.Value = t.PvA.HasValue ? PlatingRules.A(t.PvA.Value) : "";
            _current.Status = PlatingRules.CurrentStatus(t);
            _current.Footer = t.SvA.HasValue ? "SV " + PlatingRules.A(t.SvA.Value) + " A" : "";
            _voltage.Value = t.VoltageV.HasValue ? PlatingRules.Volt(t.VoltageV.Value) : "";
            _voltage.Status = t.Phase == TankPhase.Plating ? StatusKind.Run : StatusKind.Stop;
            _temp.Value = t.TempC.HasValue ? PlatingRules.Temp(t.TempC.Value) : "";
            _temp.Status = PlatingRules.TempStatus(t);
            _temp.Footer = "허용 " + PlatingRules.Temp(PlatingRules.TempWarnLow) + " ~ " + PlatingRules.Temp(PlatingRules.TempWarnHigh);

            _strip.SetValue("도금조", t.No + "조");
            _strip.SetValue("랙", t.RackNo);
            _strip.SetValue("투입 Lot", t.AllLotsText);
            _strip.SetValue("도금 조건", t.Lots.Count == 0 ? "" : ConditionText(t.Spec));
            _strip.SetValue("남은 시간", t.Phase == TankPhase.Empty ? "" : PlatingRules.Clock(t.RemainingSec));

            _force.Enabled = t.Phase == TankPhase.Plating;
            _forceReason.Text = t.Phase == TankPhase.Plating ? "" : t.No + "조는 " + (t.Phase == TankPhase.Done ? "도금 완료" : "대기 중");
        }

        private static string ConditionText(string spec)
        {
            var c = PlatingRules.ConditionFor(spec);
            return c.Spec + " · " + c.Asd.ToString("0.0") + " ASD · " + c.Minutes + "분";
        }

        // ---- 투입 처리 ----

        private bool AcceptRack(string code)
        {
            if (!RackPattern.IsMatch(code)) { WarnAfterScan("랙 바코드가 아닙니다. (" + code + ")"); return false; }
            _rackNo = code;
            RefreshInsertState();
            _lotScan.Focus();
            return true;
        }

        private bool AcceptLot(string code)
        {
            if (!LotPattern.IsMatch(code)) { WarnAfterScan("Lot 바코드가 아닙니다. (" + code + ")"); return false; }
            var lot = _source.FindLot(code);
            if (lot == null) { WarnAfterScan("SAP에서 받은 Lot 정보가 없습니다. (" + code + ")"); return false; }
            var tankOf = _tanks.FirstOrDefault(t => t.Lots.Any(l => l.LotNo == code));
            string reject = PlatingRules.LotRejectReason(lot, _plan, tankOf == null ? 0 : tankOf.No);
            if (reject != null) { WarnAfterScan(reject); return false; }
            _plan.Add(lot);
            RefreshInsertState();
            return true;
        }

        private void ClearPlan()
        {
            _plan.Clear();
            _rackNo = null;
            _rackScan.Text = "";
            _lotScan.Text = "";
        }

        // 계산표와 [투입 확인] 상태·막힌 이유를 한 곳에서 정한다
        private void RefreshInsertState()
        {
            for (int i = 0; i < PlanLotRows; i++)
            {
                var cells = _planGrid.Rows[i].Cells;
                var lot = i < _plan.Count ? _plan[i] : null;
                cells["lot"].Value = lot == null ? "" : lot.LotNo;
                cells["panels"].Value = lot == null ? "" : lot.Panels.ToString();
                cells["spec"].Value = lot == null ? "" : lot.Spec;
                cells["area"].Value = lot == null ? "" : PlatingRules.Area(lot.AreaDm2);
                cells["sv"].Value = "";
                cells["minutes"].Value = "";
            }
            var sum = _planGrid.Rows[PlanLotRows].Cells;
            if (_plan.Count == 0)
            {
                foreach (DataGridViewCell c in sum) c.Value = "";
            }
            else
            {
                var cond = PlatingRules.ConditionFor(_plan[0].Spec);
                double area = PlatingRules.AreaDm2(_plan);
                sum["lot"].Value = "합계 · " + _plan.Count + "건";
                sum["panels"].Value = _plan.Sum(l => l.Panels).ToString();
                sum["spec"].Value = _plan[0].Spec;
                sum["area"].Value = PlatingRules.Area(area);
                sum["sv"].Value = PlatingRules.A(PlatingRules.CurrentSv(_plan[0].Spec, area));
                sum["minutes"].Value = cond.Minutes;
            }

            string reason = InsertBlockReason();
            _insert.Enabled = reason.Length == 0;
            _insertReason.Text = reason;
        }

        private string InsertBlockReason()
        {
            if (_tankPick.SelectedIndex < 0) return "도금조 선택 필요";
            string tankReason = PlatingRules.TankBlockReason(_tanks[_tankPick.SelectedIndex], _plan.Count == 0 ? null : _plan[0].Spec);
            if (tankReason != null) return tankReason;
            if (_rackNo == null) return "랙 스캔 필요";
            if (_plan.Count == 0) return "Lot 스캔 필요";
            return "";
        }

        private void Insert()
        {
            if (InsertBlockReason().Length > 0) { RefreshInsertState(); return; }
            int tankNo = _tankPick.SelectedIndex + 1;
            string spec = _plan[0].Spec;
            var cond = PlatingRules.ConditionFor(spec);
            int sv = PlatingRules.CurrentSv(spec, PlatingRules.AreaDm2(_plan));
            string message = tankNo + "조에 랙 " + _rackNo + " (Lot " + _plan.Count + "건, " + _plan.Sum(l => l.Panels) + "장)을 투입합니다.\n전류 "
                + PlatingRules.A(sv) + " A · " + cond.Minutes + "분으로 설정합니다.";
            if (!ApcDialog.Confirm(FindForm(), message, "투입", ApcButtonVariant.Primary)) return;
            _source.StartPlating(tankNo, _rackNo, _plan.ToList(), sv, cond.Minutes);
            ClearPlan();
            Reload(_tankGrid.CurrentRow == null ? -1 : _tankGrid.CurrentRow.Index);
            RefreshInsertState();
        }

        // ---- 강제 종료 ----

        private void ForceEnd()
        {
            var t = SelectedTank();
            if (t == null || t.Phase != TankPhase.Plating) return;
            using (var dlg = new ForceEndDialog(t, _source.FindForemanName))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.ForceEnd(t.No, dlg.ForemanEmpNo, dlg.Reason);
            }
            Reload(t.No - 1);
            RefreshInsertState();
        }
    }
}
