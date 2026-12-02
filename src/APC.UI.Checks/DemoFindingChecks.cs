using System;
using System.Drawing;
using System.Linq;
using APC.UI.Controls;
using APC.UI.Drawing;
using APC.UI.Theming;

namespace APC.UI.Checks
{
    /// <summary>1202-judge 시연에서 나온 라이브러리 결함 재현 점검.</summary>
    internal static partial class Program
    {
        private static void RunDemoFindingChecks()
        {
            ApcTheme.Load(DefaultTheme);

            // 막힌(비활성) 스캔 칸: 스캐너 Enter를 삼켜 포커스된 버튼을 누르지 않게 하고, 코드는 받지 않는다
            using (var box = new ApcScanBox { Text = "BD-0187", Enabled = false })
            {
                string got = null;
                box.Scanned += (s, e) => got = e.Code;
                ScanChars(box, "BD-0188", 70000, 10, null);
                Check(box.Process(WM_KEYDOWN, VK_RETURN, 70090, null), "disabled scan box: scan Enter swallowed (no button press)");
                Check(got == null && box.Text == "BD-0187", "disabled scan box: code not taken, Scanned not raised (" + got + ")");
                Check(box.LastFlashSuccess == false, "disabled scan box: failure feedback");
            }

            // 비활성 입력칸은 폼 바탕·읽기 전용 회색과 눈에 띄게 달라야 한다
            var c = ApcTheme.Current.Colors;
            Color off = FieldFrame.Fill(false, false);
            Check(Diff(off, ApcTheme.C(c.Background[0])) >= 40 && Diff(off, FieldFrame.Fill(true, true)) >= 40 && Diff(off, Color.White) >= 80,
                "disabled field fill stands out from background, read-only gray and white (" + off + ")");

            // 끝 글자 길이가 달라도 TextWidth가 같으면 막대 끝이 맞는다
            var a = new ApcBar { Width = 400, Height = 30, Text = "+8.0", TextWidth = 60 };
            var b = new ApcBar { Width = 400, Height = 30, Text = "기준", TextWidth = 60 };
            Check(a.Track().Right == b.Track().Right, "bar: same TextWidth → same track end");

            // Slots: 나누어떨어지지 않아도 칸 크기·세로줄 X가 모두 같다
            var slots = ApcLayout.Slots(new Rectangle(0, 0, 301, 607), 1, 12, 0.8, true);
            Check(slots.Select(r => r.Width).Distinct().Count() == 1 && slots.Select(r => r.X).Distinct().Count() == 1, "slots: same size and X on every row");
            var grid = ApcLayout.Slots(new Rectangle(5, 5, 401, 203), 3, 4, 0.9, false);
            Check(grid.Select(r => r.Size).Distinct().Count() == 1 && grid.All(r => r.Right <= 406 && r.Bottom <= 208), "slots: equal sizes inside the area");

            // 상태색 칠한 칸의 글자색
            Check(ApcTheme.TextOn(StatusKind.Run) == ApcTheme.C(c.TextInverse) && ApcTheme.TextOn(StatusKind.Alarm) == ApcTheme.C(c.TextInverse), "TextOn: white on green/red");
            Check(ApcTheme.TextOn(StatusKind.Warn) == ApcTheme.C(c.Text), "TextOn: dark on yellow");
        }

        private static int Diff(Color x, Color y)
        {
            return Math.Abs(x.R - y.R) + Math.Abs(x.G - y.G) + Math.Abs(x.B - y.B);
        }
    }
}
