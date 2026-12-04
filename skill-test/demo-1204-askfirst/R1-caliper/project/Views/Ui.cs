using System;
using System.Drawing;
using System.Windows.Forms;
using APC.UI.Controls;
using APC.UI.Theming;

namespace CaliperMES.Views
{
    /// <summary>화면 공통 작은 도우미: 표 만들기, 규격 밖 칸 표시, 스캔 거부 경고.</summary>
    internal static class Ui
    {
        /// <summary>읽기 전용 표. 열 이름 앞에 '*'가 붙으면 왼쪽 정렬 긴 글 열(그 열만 Fill), 없으면 모두 Fill. "@"는 램프 열.</summary>
        public static ApcGrid Grid(params string[] headers)
        {
            var grid = new ApcGrid { Dock = DockStyle.Fill, ReadOnly = true };
            bool hasLong = false;
            foreach (string h in headers) if (h.StartsWith("*")) hasLong = true;
            for (int i = 0; i < headers.Length; i++)
            {
                string h = headers[i];
                if (h == "@") { grid.Columns.Add(new ApcLampColumn { HeaderText = "상태" }); continue; }
                bool isLong = h.StartsWith("*");
                int idx = grid.Columns.Add("c" + i, isLong ? h.Substring(1) : h);
                DataGridViewColumn c = grid.Columns[idx];
                if (isLong) c.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleLeft;
                if (isLong || !hasLong) c.AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill;
                else c.AutoSizeMode = DataGridViewAutoSizeColumnMode.AllCells;
            }
            return grid;
        }

        public static void Mark(DataGridViewCell cell, StatusKind kind)
        {
            if (kind == StatusKind.Run || kind == StatusKind.Stop) return;
            cell.Style.ForeColor = ApcTheme.StatusText(kind);
            cell.Style.Font = ApcTheme.GetFont(FontStyle.Bold);
        }

        public static StatusKind Worse(StatusKind a, StatusKind b)
        {
            return Rank(a) >= Rank(b) ? a : b;
        }

        private static int Rank(StatusKind k)
        {
            switch (k)
            {
                case StatusKind.Alarm: return 3;
                case StatusKind.Warn: return 2;
                case StatusKind.Run: return 1;
                default: return 0;
            }
        }

        /// <summary>스캔 이벤트 안에서는 바로 대화상자를 열지 않고 이벤트 처리 뒤에 경고를 띄운다.</summary>
        public static void WarnAfter(Control owner, string message)
        {
            owner.BeginInvoke((Action)(() => ApcDialog.Warn(owner.FindForm(), message)));
        }

        public static string Time(DateTime t) { return t.ToString("HH:mm:ss"); }
    }
}
