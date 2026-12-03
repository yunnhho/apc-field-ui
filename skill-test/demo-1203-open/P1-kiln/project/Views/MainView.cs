using System;
using System.Globalization;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using KilnCarLoader.Data;

namespace KilnCarLoader.Views
{
    /// <summary>
    /// 대차 적재 화면: 판정판(대차 · 진행, 다음 자리 안내) → 세터 스캔 + 대차 투입 → 소성 지시 → 적재 도식.
    /// 흐름: 판정판에서 다음 자리 확인 → 세터 라벨 스캔 → 도식 자리가 채워짐 → 6/6이면 [대차 투입].
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private const int SlotCount = 6;
        private static readonly string[] SlotNames = { "아래 단 왼쪽", "아래 단 가운데", "아래 단 오른쪽", "위 단 왼쪽", "위 단 가운데", "위 단 오른쪽" };

        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox { Width = S(360) };
        private readonly ApcButton _dispatch = Button("대차 투입", ApcButtonVariant.Primary, 160);
        private readonly Label _scanReason = Caption("");
        private readonly CartBoard _board = new CartBoard { Dock = DockStyle.Fill };
        private string[] _labels;

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("소성로 대차 적재")
        {
            _source = source;

            var order = source.GetOrder();
            var info = new ApcInfoStrip();
            info.SetItems("소성 지시", "소성 프로그램", "목표 온도");
            info.SetValue("소성 지시", order.ProductCode + " " + order.ProductName);
            info.SetValue("소성 프로그램", order.Program);
            info.SetValue("목표 온도", order.TargetTemp.ToString("#,##0", CultureInfo.InvariantCulture) + " ℃");
            info.Dock = DockStyle.None;
            info.Width = Math.Max(info.PreferredWidth, S(700));

            _judge.Margin = new Padding(0, 0, 0, 0);
            Reload();

            // Fill(도식) 먼저, 위 줄은 아래쪽 것부터
            Body.Controls.Add(Titled("대차 적재 현황 (옆에서 본 모습)", _board));
            Body.Controls.Add(Row(info));
            Body.Controls.Add(Row(Caption("세터 라벨"), _scan, _dispatch, _scanReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            _scan.Scanned += (s, e) => e.Accepted = OnSetterScanned(e.Code);
            _dispatch.Click += (s, e) => OpenDispatch();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);   // 생성자 시점엔 폼이 없다
        }

        private int LoadedCount()
        {
            int n = 0;
            foreach (string l in _labels) if (l != null) n++;
            return n;
        }

        private void Reload()
        {
            _labels = _source.GetLoadedLabels();
            var codes = new string[SlotCount];
            for (int i = 0; i < SlotCount; i++)
            {
                string code;
                if (_labels[i] != null && SetterLabel.TryGetProductCode(_labels[i], out code)) codes[i] = code;
            }
            _board.SetSlots(codes);
            ShowProgress();
        }

        /// <summary>정상 진행 표시: 판정판 Run, 대차 · 진행 + 다음 자리 안내. 6/6이면 스캔칸을 막고 이유를 보인다.</summary>
        private void ShowProgress()
        {
            int n = LoadedCount();
            _judge.Status = StatusKind.Run;
            _judge.Text = "대차 " + _source.GetCartNo() + " · " + n + "/" + SlotCount;
            bool full = n == SlotCount;
            _judge.SubText = full ? "적재 완료 · 대차 투입을 누르세요" : "다음 " + (n + 1) + "번 · " + SlotNames[n] + " 세터 스캔";
            _scan.Enabled = !full;
            _dispatch.Enabled = full;
            _scanReason.Text = full ? "6자리 적재 완료 · 스캔 불필요" : "적재 " + n + "/" + SlotCount + " · 6자리 모두 채워야 투입";
            if (full) _scan.Text = "";
        }

        private bool OnSetterScanned(string code)
        {
            string reason = Reject(code);
            if (reason != null)
            {
                _judge.Status = StatusKind.Alarm;
                _judge.Text = "세터 거부 · " + reason;
                _judge.SubText = "대차 " + _source.GetCartNo() + " " + LoadedCount() + "/" + SlotCount + " · 다음 " + (LoadedCount() + 1) + "번 자리에 맞는 세터 스캔";
                BeginInvoke((Action)(() => ApcDialog.Warn(FindForm(), reason + "\n" + code)));
                return false;
            }
            _source.Load(code);
            Reload();
            return true;
        }

        /// <summary>거부 사유(없으면 null). 소성 지시와 다른 제품, 이미 올린 세터를 막는다. 자리는 다음 자리만 허용(순서는 데이터가 정한다).</summary>
        private string Reject(string code)
        {
            string product;
            if (!SetterLabel.TryGetProductCode(code, out product)) return "세터 라벨이 아님";
            string expected = _source.GetOrder().ProductCode;
            if (product != expected) return "제품 불일치 " + product + " ≠ " + expected;
            if (Array.IndexOf(_labels, code) >= 0) return "이미 올린 세터";
            return null;
        }

        private void OpenDispatch()
        {
            using (var dlg = new CartDispatchDialog(_source.GetCartNo(), _source.GetCartLabel(), LoadedCount(), SlotCount))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.Dispatch(dlg.CartLabel, dlg.Badge);
                string done = "대차 " + dlg.CartNo + "을 소성로에 투입했습니다.";
                Reload();
                ApcDialog.Alert(FindForm(), done);
            }
        }
    }
}
