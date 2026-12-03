using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using AdhesiveMixWeigh.Data;

namespace AdhesiveMixWeigh.Views
{
    /// <summary>
    /// 배합 완료 dialog. 배치 정보·두 원료 계량값은 읽기 전용(메인 화면이 넘긴 값).
    /// 두 원료 중 하나라도 허용 범위 밖이면 확정을 막고, 막힌 이유를 모두 확정 버튼 옆에 적는다.
    /// 입력은 작업자 사원증 스캔과 가사 시간 시작 확인뿐이다.
    /// </summary>
    internal sealed class MixCompleteDialog : ApcForm
    {
        public const int PotLifeMinutes = 40;
        private const string BadgePrefix = "EMP-";

        private readonly MaterialSpec[] _specs;
        private readonly decimal?[] _kg;
        private readonly ApcScanBox _badge = new ApcScanBox { ScanOnly = true };
        private readonly ApcCheckBox _potLife = new ApcCheckBox { Text = "가사 시간 " + PotLifeMinutes + "분 시작을 확인했습니다" };
        private readonly ApcButton _confirm = new ApcButton { Text = "배합 완료", Variant = ApcButtonVariant.Primary };
        private readonly Label _note;

        /// <summary>render용: 막힌 상태(B액 계량 전, 사원증 미스캔)로 시작한다.</summary>
        public MixCompleteDialog() : this(new SampleMainViewSource()) { }

        private MixCompleteDialog(IMainViewSource sample)
            : this(sample.GetOrder(), ToKg(sample.GetReadings())) { }

        public MixCompleteDialog(MixOrder order, decimal?[] kg)
        {
            SetupDialog("배합 완료", 640);
            _specs = MaterialSpec.FromOrder(order);
            _kg = kg;

            var strip = new ApcInfoStrip { Height = ApcTheme.Px(ApcLayout.FieldHeight) };
            strip.SetItems("제품", "배치", "배합량");
            strip.SetValue("제품", order.Product);
            strip.SetValue("배치", order.BatchNo);
            strip.SetValue("배합량", MaterialSpec.Kg(order.TotalKg) + " kg");
            AddContent(strip);

            AddContent(SectionTitle("계량 결과"));
            for (int i = 0; i < _specs.Length; i++)
            {
                var value = new ApcTextBox { ReadOnly = true, Width = ApcTheme.Px(120), Text = kg[i].HasValue ? MaterialSpec.Kg(kg[i].Value) : "" };
                AddFieldRow(_specs[i].Name + " (kg)", value, VerdictCaption(_specs[i], kg[i]));
            }

            AddContent(SectionTitle("확인"));
            _badge.Attach(this);
            _badge.Accepts = c => c.StartsWith(BadgePrefix, StringComparison.Ordinal);
            _badge.Scanned += (s, e) => { e.Accepted = IsBadge(e.Code); if (!e.Accepted) WarnAfterScan("사원증(EMP-nnnnn)을 스캔하세요. 스캔한 코드: " + e.Code); UpdateConfirm(); };
            AddFieldRow("작업자 사원증", _badge);
            _potLife.CheckedChanged += (s, e) => UpdateConfirm();
            AddFieldRow("가사 시간", _potLife);

            _confirm.Click += (s, e) => Confirm();
            _note = SetFooterNote("");
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, _confirm);   // Enter는 스캔이 쓴다 → AcceptButton 없음
            UpdateConfirm();
        }

        public string OperatorId { get; private set; }
        public DateTime PotLifeStart { get; private set; }
        public DateTime PotLifeEnd { get { return PotLifeStart.AddMinutes(PotLifeMinutes); } }

        private static decimal?[] ToKg(MaterialReading[] readings)
        {
            return new[] { readings[0].Kg, readings[1].Kg };
        }

        private static bool IsBadge(string code)
        {
            if (code == null || !code.StartsWith(BadgePrefix, StringComparison.Ordinal) || code.Length != BadgePrefix.Length + 5) return false;
            for (int i = BadgePrefix.Length; i < code.Length; i++) if (code[i] < '0' || code[i] > '9') return false;
            return true;
        }

        private static Label VerdictCaption(MaterialSpec spec, decimal? kg)
        {
            var label = FieldCaption(VerdictText(spec, kg));
            if (spec.Judge(kg) != WeighState.InRange) label.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
            return label;
        }

        /// <summary>메인 화면과 같은 문구(허용 범위 밖은 원인을 글로).</summary>
        internal static string VerdictText(MaterialSpec spec, decimal? kg)
        {
            switch (spec.Judge(kg))
            {
                case WeighState.InRange: return "범위 안 (" + spec.RangeText + ")";
                case WeighState.Over: return "상한 초과 " + MaterialSpec.Kg(kg.Value) + " (상한 " + MaterialSpec.Kg(spec.HighKg) + ")";
                case WeighState.Filling: return "하한 미달 " + MaterialSpec.Kg(kg.Value) + " (하한 " + MaterialSpec.Kg(spec.LowKg) + ")";
                default: return "계량 전";
            }
        }

        private List<string> UnmetConditions()
        {
            var unmet = new List<string>();
            for (int i = 0; i < _specs.Length; i++)
                if (_specs[i].Judge(_kg[i]) != WeighState.InRange) unmet.Add(_specs[i].Name + " 범위 밖");
            if (!IsBadge(_badge.Text)) unmet.Add("사원증 스캔");
            if (!_potLife.Checked) unmet.Add("가사 시간 확인");
            return unmet;
        }

        private void UpdateConfirm()
        {
            var unmet = UnmetConditions();
            _confirm.Enabled = unmet.Count == 0;
            _note.Text = string.Join(" · ", unmet.ToArray());
            _note.ForeColor = ApcTheme.StatusText(StatusKind.Alarm);
        }

        private void WarnAfterScan(string message)
        {
            BeginInvoke((MethodInvoker)(() => ApcDialog.Warn(this, message)));
        }

        private void Confirm()
        {
            if (UnmetConditions().Count > 0) return;   // 버튼이 꺼져 있어도 한 번 더 막는다
            if (!ApcDialog.Confirm(this, "배합을 완료하고 가사 시간 " + PotLifeMinutes + "분을 시작할까요?", "배합 완료", ApcButtonVariant.Primary)) return;
            OperatorId = _badge.Text;
            PotLifeStart = DateTime.Now;
            DialogResult = DialogResult.OK;
        }
    }
}
