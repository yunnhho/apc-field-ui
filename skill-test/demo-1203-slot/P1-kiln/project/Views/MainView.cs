using System;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using KilnCarLoader.Data;

namespace KilnCarLoader.Views
{
    /// <summary>
    /// 대차 적재 화면. 순서: 판정판(대차·진행·다음 자리) 보기 → 세터 라벨 스캔 → 도식에서 올라간 자리 확인 → 6/6이면 [대차 투입].
    /// 데이터는 IMainViewSource에서만 받는다(기본: 샘플 데이터).
    /// </summary>
    internal sealed class MainView : ApcTemplateView
    {
        private readonly IMainViewSource _source;
        private readonly ApcJudgePanel _judge = new ApcJudgePanel { Dock = DockStyle.Fill };
        private readonly ApcScanBox _scan = new ApcScanBox { ScanOnly = true };
        private readonly ApcButton _dispatch;
        private readonly Label _dispatchReason = Caption("");
        private readonly ApcInfoStrip _order = new ApcInfoStrip();
        private readonly CarBoard _board = new CarBoard { Dock = DockStyle.Fill };
        private string _blockReason;   // 직전 스캔 거부 사유(다음 정상 스캔까지 판정판에 남는다)

        public MainView() : this(new SampleMainViewSource()) { }

        public MainView(IMainViewSource source) : base("대차 적재")
        {
            _source = source;
            _scan.Width = S(320);
            _dispatch = Button("대차 투입", ApcButtonVariant.Primary, 150);
            _dispatch.Click += (s, e) => OpenDispatch();

            _order.SetItems("제품", "소성 프로그램", "목표 온도");
            _order.SetValue("제품", source.ProductName + " (" + source.ProductCode + ")");
            _order.SetValue("소성 프로그램", source.FiringProgram);
            _order.SetValue("목표 온도", source.TargetTempC.ToString("#,##0", CultureInfo.InvariantCulture) + " ℃");
            _order.Dock = DockStyle.None;
            _order.Width = Math.Max(_order.PreferredWidth, S(760));

            var legend = new ApcStatusLegend();
            legend.SetItems(new ApcLampValue(StatusKind.Stop, "빈 자리"), new ApcLampValue(StatusKind.Run, "적재"),
                new ApcLampValue(StatusKind.Warn, "다음 놓을 자리"));

            // Fill 먼저, Top 줄은 아래쪽 것부터
            Body.Controls.Add(Titled("대차 " + source.CarNo + " 적재 도식 (옆면)", _board, legend));
            Body.Controls.Add(Row(Caption("소성 지시"), _order));
            Body.Controls.Add(Row(Caption("세터 라벨"), _scan, _dispatch, _dispatchReason));
            Body.Controls.Add(Columns(S(88), new Control[] { _judge }));

            Refresh2();
            _scan.Scanned += OnScanned;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            var form = FindForm();
            if (form != null) _scan.Attach(form);
        }

        private int LoadedCount { get { return _source.LoadedLabels.Count(l => l != null); } }

        private void OnScanned(object sender, ScanEventArgs e)
        {
            string reason = _source.TryLoad(e.Code);
            e.Accepted = reason == null;
            _blockReason = reason;
            Refresh2();
            if (reason != null) BeginInvoke((Action)(() => ApcDialog.Warn(FindForm(), reason)));
        }

        /// <summary>도식·판정판·버튼을 source 상태에 맞춘다(Control.Refresh와 이름이 겹치지 않게).</summary>
        private void Refresh2()
        {
            string[] labels = _source.LoadedLabels;
            int count = labels.Count(l => l != null);
            for (int order = 1; order <= CarBoard.SlotCount; order++)
            {
                string label = labels[order - 1];
                StatusKind kind = label != null ? StatusKind.Run : order == count + 1 ? StatusKind.Warn : StatusKind.Stop;
                string sub = label != null ? label.Substring(3) : order == count + 1 ? "다음 자리" : "빈 자리";
                _board.SetSlot(order, kind, sub);
            }

            bool full = count == CarBoard.SlotCount;
            string head = "대차 " + _source.CarNo + " · " + count + "/" + CarBoard.SlotCount;
            if (_blockReason != null)
            {
                _judge.Status = StatusKind.Alarm;
                _judge.Text = "거부 · " + head;
                _judge.SubText = _blockReason + " · 다시 스캔하세요";
            }
            else
            {
                _judge.Status = StatusKind.Run;
                _judge.Text = head;
                _judge.SubText = full ? "적재 완료 · [대차 투입]을 누르세요" : "다음 " + (count + 1) + "번 자리 · 세터 라벨을 스캔하세요";
            }
            _scan.Enabled = !full;
            _dispatch.Enabled = full;
            _dispatchReason.Text = full ? "" : "6자리가 다 차야 투입 · " + (CarBoard.SlotCount - count) + "자리 남음";
        }

        private void OpenDispatch()
        {
            using (var dlg = new DispatchDialog(_source.CarNo, LoadedCount, CarBoard.SlotCount))
            {
                if (dlg.ShowDialog(FindForm()) != DialogResult.OK) return;
                _source.Dispatch(dlg.CarLabel, dlg.Badge);
                ApcDialog.Alert(FindForm(), "대차 " + _source.CarNo + " 투입 기록 · " + dlg.Badge + " · " + DateTime.Now.ToString("HH:mm:ss"));
            }
        }
    }
}
