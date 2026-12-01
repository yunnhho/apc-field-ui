using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using SmtFeederVerify.Data;

namespace SmtFeederVerify.Views
{
    /// <summary>셋업 이력 조회 창(메인에서 열림). 화면 본체는 HistoryView.</summary>
    internal sealed class HistoryForm : ApcForm
    {
        public HistoryForm() : this(new SampleMainViewSource()) { }

        public HistoryForm(IMainViewSource source)
        {
            TitleText = "셋업 이력 조회";
            ShowLogo = false;
            StartPosition = FormStartPosition.CenterParent;
            float s = ApcTheme.Scale;
            Size = new Size((int)(1600 * s), (int)(900 * s));
            MinimumSize = new Size((int)(1024 * s), (int)(640 * s));
            WindowState = FormWindowState.Maximized;
            Controls.Add(new HistoryView(source));
        }
    }

    /// <summary>이력 조회: 기간·작업 지시·슬롯·판정 조건 + 이력 표(거부 행은 빨간 램프 + 판정 글자).</summary>
    internal sealed class HistoryView : ApcTemplateView
    {
        private const string All = "전체";
        private const int DefaultDays = 3;
        private readonly IMainViewSource _source;
        private readonly ApcDateBox _from = new ApcDateBox();
        private readonly ApcDateBox _to = new ApcDateBox();
        private readonly ApcComboBox _wo = new ApcComboBox();
        private readonly ApcComboBox _slot = new ApcComboBox();
        private readonly ApcComboBox _verdict = new ApcComboBox();
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };

        public HistoryView() : this(new SampleMainViewSource()) { }

        public HistoryView(IMainViewSource source) : base("셋업 이력 조회")
        {
            _source = source;
            _from.Value = DateTime.Today.AddDays(-DefaultDays);
            _to.Value = DateTime.Today;
            _from.Width = _to.Width = S(160);

            foreach (var w in WorkOrders()) _wo.Items.Add(w);
            _wo.Width = S(190);
            _slot.Items.Add(All);
            for (int i = 1; i <= FeederList.SlotCount; i++) _slot.Items.Add(i.ToString("00"));
            _slot.Width = S(100);
            _verdict.Items.AddRange(new object[] { All, FeederJudge.VerdictOk, FeederJudge.VerdictMismatch, FeederJudge.VerdictMsl, FeederJudge.VerdictHold, FeederJudge.VerdictUnused });
            _verdict.Width = S(160);
            _wo.SelectedIndex = _slot.SelectedIndex = _verdict.SelectedIndex = 0;

            var search = Button("조회", ApcButtonVariant.Primary, 90);
            search.Click += (s, e) => Search();

            _grid.Columns.Add(new ApcLampColumn { HeaderText = "판정" });
            _grid.Columns.Add("at", "일시");
            _grid.Columns.Add("wo", "작업 지시");
            _grid.Columns.Add("model", "모델");
            _grid.Columns.Add("slot", "슬롯");
            _grid.Columns.Add("reel", "릴 바코드");
            _grid.Columns.Add("part", "부품 코드");
            _grid.Columns.Add("reason", "거부 사유");
            _grid.Columns.Add("worker", "작업자");
            _grid.Columns.Add("foreman", "반장");
            foreach (DataGridViewColumn c in _grid.Columns)
            {
                if (c is ApcLampColumn) continue;
                if (c.Name == "reason") { c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill; c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft; }
                else c.Width = S(c.Name == "reel" ? 270 : c.Name == "at" ? 190 : c.Name == "part" ? 170 : c.Name == "wo" ? 160 : 110);
            }

            Body.Controls.Add(_grid);
            Body.Controls.Add(Row(Caption("기간"), _from, Caption("~"), _to, Caption("작업 지시"), _wo, Caption("슬롯"), _slot, Caption("판정"), _verdict, search));
            Body.Controls.SetChildIndex(_grid, 0);
            Search();
        }

        private IList<string> WorkOrders()
        {
            var list = new List<string> { All };
            foreach (var h in _source.GetHistory(DateTime.Today.AddDays(-DefaultDays), DateTime.Today))
                if (!list.Contains(h.Wo)) list.Add(h.Wo);
            return list;
        }

        private void Search()
        {
            if (_from.Value.Date > _to.Value.Date)
            {
                ApcDialog.Warn(FindForm(), "시작일이 종료일보다 늦습니다.");
                return;
            }
            string wo = (string)_wo.SelectedItem, slot = (string)_slot.SelectedItem, verdict = (string)_verdict.SelectedItem;
            _grid.Rows.Clear();
            foreach (var h in _source.GetHistory(_from.Value.Date, _to.Value.Date))
            {
                if (wo != All && h.Wo != wo) continue;
                if (slot != All && h.Slot.ToString("00") != slot) continue;
                if (verdict != All && h.Verdict != verdict) continue;
                var kind = h.Verdict != FeederJudge.VerdictOk ? StatusKind.Alarm : h.Warn ? StatusKind.Warn : StatusKind.Run;
                var cell = kind == StatusKind.Alarm ? h.Verdict : h.Warn ? "OK · 경고" : "OK";
                _grid.Rows.Add(new ApcLampValue(kind, cell), h.At.ToString("yyyy-MM-dd HH:mm:ss"), h.Wo, h.Model, h.Slot.ToString("00"),
                    h.ReelBarcode, h.PartNo, h.Reason, h.Worker, h.Foreman);
            }
        }
    }
}
