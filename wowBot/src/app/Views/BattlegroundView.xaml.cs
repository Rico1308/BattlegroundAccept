using System.Windows.Controls;
using System.Windows.Input;
using WowBot.Presentation;
using WowBot.ViewModels;

namespace WowBot.Views;

public partial class BattlegroundView : UserControl
{
    public BattlegroundView() => InitializeComponent();

    /// <summary>在输入框内直接按键盘按键完成录入（支持功能键、小键盘与空格）。</summary>
    private void OnKeyCapture(object sender, KeyEventArgs e)
    {
        if (DataContext is not BattlegroundViewModel viewModel)
        {
            return;
        }

        var text = KeyCapture.ToKeyName(e);
        if (text is null)
        {
            return;
        }

        viewModel.BattlegroundKey = text;
        e.Handled = true;
    }

    /// <summary>录入队长模式下选目标宏（/target 宏）绑定的按键（默认 9）。</summary>
    private void OnTargetKeyCapture(object sender, KeyEventArgs e)
    {
        if (DataContext is not BattlegroundViewModel viewModel)
        {
            return;
        }

        var text = KeyCapture.ToKeyName(e);
        if (text is null)
        {
            return;
        }

        viewModel.TargetKey = text;
        e.Handled = true;
    }

    /// <summary>录入队长模式下与 NPC 交互的按键（例如反引号键）。</summary>
    private void OnInteractKeyCapture(object sender, KeyEventArgs e)
    {
        if (DataContext is not BattlegroundViewModel viewModel)
        {
            return;
        }

        var text = KeyCapture.ToKeyName(e);
        if (text is null)
        {
            return;
        }

        viewModel.InteractKey = text;
        e.Handled = true;
    }
}
