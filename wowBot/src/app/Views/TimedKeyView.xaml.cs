using System.Windows.Controls;
using System.Windows.Input;
using WowBot.Presentation;
using WowBot.ViewModels;

namespace WowBot.Views;

public partial class TimedKeyView : UserControl
{
    public TimedKeyView() => InitializeComponent();

    /// <summary>在输入框内直接按键盘按键完成录入（支持功能键、小键盘与空格）。</summary>
    private void OnKeyCapture(object sender, KeyEventArgs e)
    {
        if (DataContext is not TimedKeyViewModel viewModel)
        {
            return;
        }

        var text = KeyCapture.ToKeyName(e);
        if (text is null)
        {
            return;
        }

        viewModel.TimedKey = text;
        e.Handled = true;
    }
}
