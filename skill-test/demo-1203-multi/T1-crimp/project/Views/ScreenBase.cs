using System.Windows.Forms;
using APC.UI.Controls;

namespace CrimpCellOps.Views
{
    /// <summary>MainView 안에서 탭으로 바뀌는 화면의 공통 바탕. MainView가 바깥 여백을 이미 두르므로 Body의 위·좌우 여백은 없앤다.</summary>
    internal abstract class ScreenBase : ApcTemplateView
    {
        protected ScreenBase(string title) : base(title)
        {
            Body.Padding = new Padding(0, S(12), 0, 0);
        }
    }
}
