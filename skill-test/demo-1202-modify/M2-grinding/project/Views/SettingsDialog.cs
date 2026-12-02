using System;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;
using GrindingBarcode.Data;

namespace GrindingBarcode.Views
{
    /// <summary>
    /// 시스템 설정 dialog. 블럭마다 한 행(타이머 COM · 운전 신호 · 로직 · 속도계 경로) + 공통 통신값 + [비밀번호 변경].
    /// 저장은 Confirm 뒤 Result / NewPassword로 넘긴다(저장·재시작 적용은 데이터 인터페이스 몫).
    /// </summary>
    internal sealed class SettingsDialog : ApcForm
    {
        private static readonly string[] Ports = { "COM1", "COM2", "COM3", "COM4", "COM5", "COM6" };
        private static readonly string[] Signals = { "INA", "INB", "INHIBIT", "RESET", "BATCH RESET" };
        private static readonly string[] Logics = { "LOW", "HIGH" };
        private static readonly string[] Bauds = { "2400", "4800", "9600", "19200" };

        private readonly SystemSettings _settings;
        private readonly ApcComboBox[] _com, _signal, _logic;
        private readonly ApcTextBox[] _ip;
        private readonly ApcNumericBox[] _port;
        private readonly ApcNumericBox _timeout, _poll;
        private readonly ApcComboBox _baud;

        public SettingsDialog() : this(new SampleMainViewSource().GetSettings(), b => "연결 시도 결과(샘플)") { }

        public SettingsDialog(SystemSettings settings, Func<int, string> tryConnect)
        {
            _settings = settings;
            int n = settings.Blocks.Length;
            _com = new ApcComboBox[n]; _signal = new ApcComboBox[n]; _logic = new ApcComboBox[n];
            _ip = new ApcTextBox[n]; _port = new ApcNumericBox[n];
            SetupDialog("시스템 설정", 1160);

            var group = AddGroup("블럭별 통신");
            AddCaptionRow(group, "블럭", "타이머 COM", "신호", "로직", "속도계 IP", "포트");
            for (int i = 0; i < n; i++)
            {
                var b = settings.Blocks[i];
                _com[i] = Combo(Ports, b.Com, 110);
                _signal[i] = Combo(Signals, b.Signal, 170);
                _logic[i] = Combo(Logics, b.Logic, 100);
                _ip[i] = new ApcTextBox { Text = b.LpIp, Width = ApcTheme.Px(220) };
                _port[i] = new ApcNumericBox { Minimum = 1, Maximum = 65535, Value = b.LpPort, Width = ApcTheme.Px(90) };
                int block = i;
                var connect = new ApcButton { Text = "연결 시도", Width = ApcTheme.Px(100) };
                connect.Click += (s, e) => ApcDialog.Alert(this, tryConnect(block));
                AddFieldRow(group, b.Name, _com[i], _signal[i], _logic[i], _ip[i], _port[i], connect);
            }

            _timeout = new ApcNumericBox { Minimum = 10, Maximum = 5000, Increment = 10, Value = settings.ResponseTimeoutMs, Width = ApcTheme.Px(110) };
            _baud = Combo(Bauds, settings.Baud.ToString(), 120);
            _poll = new ApcNumericBox { Minimum = 0, Maximum = 10000, Increment = 100, Value = settings.PollIntervalMs, Width = ApcTheme.Px(110) };
            AddFieldRow(AddGroup("블럭 통신 공통"), "응답대기 (ms)", _timeout, FieldCaption("속도 (bps)"), _baud, FieldCaption("갱신주기 (ms)"), _poll);

            var password = new ApcButton { Text = "비밀번호 변경" };
            password.Click += (s, e) => ChangePassword();
            var save = new ApcButton { Text = "저장", Variant = ApcButtonVariant.Primary };
            save.Click += (s, e) => Save();
            SetFooter(new ApcButton { Text = "취소", DialogResult = DialogResult.Cancel }, save, password);
        }

        public SystemSettings Result { get; private set; }

        /// <summary>바꾼 비밀번호(숫자 4자리). 바꾸지 않았으면 null.</summary>
        public string NewPassword { get; private set; }

        private void ChangePassword()
        {
            using (var d = new AdminPasswordDialog("비밀번호 변경"))
                if (d.ShowDialog(this) == DialogResult.OK) NewPassword = d.Password;
        }

        private void Save()
        {
            if (!ApcDialog.Confirm(this, "설정을 저장할까요? 프로그램을 다시 시작하면 적용됩니다.", "저장", ApcButtonVariant.Primary)) return;
            var blocks = new BlockComm[_settings.Blocks.Length];
            for (int i = 0; i < blocks.Length; i++)
                blocks[i] = new BlockComm { Name = _settings.Blocks[i].Name, Com = (string)_com[i].SelectedItem, Signal = (string)_signal[i].SelectedItem,
                    Logic = (string)_logic[i].SelectedItem, LpIp = _ip[i].Text.Trim(), LpPort = (int)_port[i].Value };
            Result = new SystemSettings { Blocks = blocks, ResponseTimeoutMs = (int)_timeout.Value, PollIntervalMs = (int)_poll.Value, Baud = int.Parse((string)_baud.SelectedItem) };
            DialogResult = DialogResult.OK;
        }

        private static ApcComboBox Combo(string[] items, string selected, int width)
        {
            var c = new ApcComboBox { Width = ApcTheme.Px(width) };
            c.Items.AddRange(items);
            c.SelectedIndex = Math.Max(0, Array.IndexOf(items, selected));
            return c;
        }
    }
}
