using APC.UI.Controls;
using GrindingBarcode.Data;

namespace GrindingBarcode
{
    /// <summary>render용 매개변수 없는 형식: 고속 블럭(3번째 탭)을 시작 탭으로 연 메인 화면.</summary>
    internal sealed class MainForm_HighSpeed : ApcForm
    {
        public MainForm_HighSpeed()
        {
            TitleText = "연마 공정 바코드";
            Controls.Add(new Views.MainView(new SampleMainViewSource(), 2));
        }
    }
}
