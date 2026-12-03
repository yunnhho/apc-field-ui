using System;
using System.Collections.Generic;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using TireCureOps.Data;

namespace TireCureOps.Views
{
    /// <summary>
    /// 그린타이어 투입: 가류기(대기만) 선택 + 스캔 → 판정판(규격·숙성) + 규격·숙성 카드 → [투입 확정] → 투입 이력.
    /// 한 가류기에 L → R 순서로 한 개씩 투입하고, R까지 확정하면 가류가 시작된다. NG는 확정 버튼이 막히고 사유가 판정판에 나온다.
    /// </summary>
    internal sealed class GreenTireLoadView : ApcTemplateView
    {
        private const string SideL = "L", SideR = "R";

        private readonly IMainViewSource _source;
        private readonly ApcComboBox _press = new ApcComboBox { Width = S(120) };
        private readonly ApcScanBox _scan = new ApcScanBox { Width = S(330) };
        private readonly ApcInfoStrip _strip = new ApcInfoStrip { Dock = DockStyle.None };
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        private readonly ApcValueCard _specCard = Card("규격 (타이어)"), _ageCard = Card("숙성 시간");
        private readonly ApcButton _confirm = Button("투입 확정", ApcButtonVariant.Primary, 140);
        private readonly Label _reason = Caption("");
        private readonly ApcGrid _grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
        private readonly List<PressInfo> _waiting = new List<PressInfo>();
        private string _loadedL;      // L 확정 뒤 R을 기다리는 동안의 L 바코드
        private string _pending;      // OK 판정 났지만 아직 확정 안 한 바코드

        public GreenTireLoadView() : this(new SampleMainViewSource(), false) { }

        public GreenTireLoadView(IMainViewSource source, bool hosted) : base("그린타이어 투입")
        {
            _source = source;
            if (hosted) Body.Padding = new Padding(0);

            _strip.SetItems("투입 금형", "금형 규격");
            _strip.Height = ApcTheme.Px(ApcLayout.FieldHeight);
            _grid.Columns.Add(new ApcLampColumn());
            _grid.Columns.Add("time", "투입 시각");
            _grid.Columns.Add("press", "가류기");
            _grid.Columns.Add("side", "L/R");
            _grid.Columns.Add("barcode", "바코드");
            _grid.Columns.Add("spec", "규격");
            _grid.Columns.Add("result", "판정");
            _grid.Columns["time"].Width = S(130);
            _grid.Columns["press"].Width = S(110);
            _grid.Columns["side"].Width = S(90);
            _grid.Columns["barcode"].Width = S(270);
            _grid.Columns["spec"].Width = S(130);
            _grid.Columns["result"].AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
            _grid.Columns["result"].DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;   // 긴 글만 왼쪽
            foreach (var r in _source.GetLoadHistory()) AddRow(r);

            Body.Controls.Add(Titled("투입 이력", _grid));
            Body.Controls.Add(Row(_confirm, _reason));
            Body.Controls.Add(Columns(S(140), new Control[] { _judge, _specCard, _ageCard }, new[] { 50f, 25f, 25f }));
            Body.Controls.Add(Row(Caption("가류기"), _press, _strip, Caption("그린타이어"), _scan));

            _scan.Scanned += OnScanned;
            _press.SelectedIndexChanged += (s, e) => ResetJudge();
            _confirm.Click += (s, e) => Confirm();
            Reload();
        }

        /// <summary>대기 가류기 목록을 다시 읽는다(다른 화면에서 교체·보류로 대기가 바뀜).</summary>
        public void Reload()
        {
            var previous = _press.SelectedIndex >= 0 && _press.SelectedIndex < _waiting.Count ? _waiting[_press.SelectedIndex].No : -1;
            _waiting.Clear();
            foreach (var p in _source.GetPresses()) if (CureRules.Effective(p) == PressState.Idle) _waiting.Add(p);
            var names = new object[_waiting.Count];
            for (int i = 0; i < names.Length; i++) names[i] = _waiting[i].Name;
            _press.Items.Clear();
            _press.Items.AddRange(names);
            int keep = _waiting.FindIndex(p => p.No == previous);
            if (_waiting.Count > 0) _press.SelectedIndex = keep >= 0 ? keep : 0;   // 선택은 이름이 판정 SubText에 늘 나온다
            ResetJudge();   // 같은 인덱스로 다시 골라지면 SelectedIndexChanged가 안 오므로 직접
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private PressInfo Selected { get { return _press.SelectedIndex >= 0 && _press.SelectedIndex < _waiting.Count ? _waiting[_press.SelectedIndex] : null; } }
        private string Side { get { return _loadedL == null ? SideL : SideR; } }
        private string MoldSpec { get { var p = Selected; return p == null ? "" : (Side == SideL ? p.MoldLSpec : p.MoldRSpec); } }

        private void ResetJudge()
        {
            _pending = null;
            _loadedL = null;
            var p = Selected;
            _press.Enabled = _waiting.Count > 0;
            _scan.Enabled = p != null;
            _scan.Text = "";
            _judge.Status = StatusKind.Stop;
            _judge.Text = "READY";
            _judge.SubText = p == null ? "대기 중인 가류기가 없습니다" : "금형 L 그린타이어를 스캔하세요";
            ShowTarget();
            _specCard.Value = ""; _specCard.Status = StatusKind.Stop; _specCard.ShowLamp = false;
            _ageCard.Value = ""; _ageCard.Status = StatusKind.Stop; _ageCard.ShowLamp = false;
            ShowButton("그린타이어 스캔 필요");
        }

        private void ShowTarget()
        {
            _strip.SetValue("투입 금형", Selected == null ? "" : Side);
            _strip.SetValue("금형 규격", MoldSpec);
            _strip.Width = _strip.PreferredWidth;
            _specCard.Footer = Selected == null ? "" : "금형 " + MoldSpec;
            _ageCard.Footer = "기준 " + CureRules.Span(TimeSpan.FromHours(CureRules.MinAgeHours)) + " ~ " + CureRules.Span(TimeSpan.FromHours(CureRules.MaxAgeHours));
        }

        private void ShowButton(string reasonWhenBlocked)
        {
            _confirm.Enabled = _pending != null;
            _reason.Text = _pending != null ? "" : reasonWhenBlocked;
        }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            var p = Selected;
            if (!Visible || p == null) { e.Accepted = false; return; }   // 다른 화면이 떠 있거나 대상 가류기가 없으면 받지 않는다

            DateTime produced;
            DateTime? producedAt = _source.TryGetProducedAt(e.Code, out produced) ? produced : (DateTime?)null;
            var v = CureRules.JudgeTire(e.Code, MoldSpec, _source.Now, producedAt);

            _judge.Status = v.Ok ? StatusKind.Run : StatusKind.Alarm;
            _judge.Text = v.Ok ? "투입 가능" : "투입 불가";
            _judge.SubText = v.Ok ? p.Name + " 금형 " + Side + " · " + e.Code : v.Reason;
            _specCard.Value = v.TireSpec;
            _specCard.Status = v.TireSpec.Length == 0 ? StatusKind.Stop : (v.TireSpec == MoldSpec ? StatusKind.Run : StatusKind.Alarm);
            _specCard.ShowLamp = v.TireSpec.Length > 0;
            _ageCard.Value = v.Age.HasValue ? CureRules.Span(v.Age.Value) : "";
            _ageCard.Status = !v.Age.HasValue ? StatusKind.Stop : (v.Ok || v.Kind == "규격 불일치" && InAgeRange(v.Age.Value) ? StatusKind.Run : StatusKind.Alarm);
            _ageCard.ShowLamp = v.Age.HasValue;

            _pending = v.Ok ? e.Code : null;
            if (!v.Ok) AddAndStore(new LoadRecord(_source.Now, p.Name, Side, e.Code, v.TireSpec, false, v.Kind));
            ShowButton("NG · 타이어를 빼고 다시 스캔");
            e.Accepted = v.Ok;
        }

        private static bool InAgeRange(TimeSpan age)
        {
            return age >= TimeSpan.FromHours(CureRules.MinAgeHours) && age <= TimeSpan.FromHours(CureRules.MaxAgeHours);
        }

        private void Confirm()
        {
            var p = Selected;
            if (_pending == null || p == null) return;
            string spec;
            DateTime date;
            CureRules.TryParseTire(_pending, out spec, out date);
            AddAndStore(new LoadRecord(_source.Now, p.Name, Side, _pending, spec, true, ""));
            if (_loadedL == null)
            {
                _loadedL = _pending;
                _pending = null;
                _press.Enabled = false;   // L을 넣은 가류기는 R까지 끝내야 바꿀 수 있다
                _scan.Text = "";
                _judge.Status = StatusKind.Stop;
                _judge.Text = "READY";
                _judge.SubText = p.Name + " 금형 R 그린타이어를 스캔하세요";
                ShowTarget();
                _specCard.Value = ""; _specCard.Status = StatusKind.Stop; _specCard.ShowLamp = false;
                _ageCard.Value = ""; _ageCard.Status = StatusKind.Stop; _ageCard.ShowLamp = false;
                ShowButton("그린타이어 스캔 필요");
                return;
            }
            _source.StartCure(p.No, _loadedL, _pending);
            _loadedL = null;
            _pending = null;
            Reload();   // 가류가 시작된 가류기는 대기 목록에서 빠진다
        }

        private void AddAndStore(LoadRecord r)
        {
            _source.AddLoadRecord(r);
            _grid.Rows.Insert(0, RowValues(r));
        }

        private void AddRow(LoadRecord r) { _grid.Rows.Add(RowValues(r)); }

        private static object[] RowValues(LoadRecord r)
        {
            return new object[] { r.Ok ? StatusKind.Run : StatusKind.Alarm, r.Time.ToString("HH:mm:ss"), r.PressName, r.Side,
                r.Barcode, r.Spec, r.Ok ? "OK" : "NG · " + r.Kind };
        }

        private static ApcValueCard Card(string title)
        {
            return new ApcValueCard { Title = title, Dock = DockStyle.Fill, Margin = new Padding(0, 0, S(12), 0) };
        }
    }
}
