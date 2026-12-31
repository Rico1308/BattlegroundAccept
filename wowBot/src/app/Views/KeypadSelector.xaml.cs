using System.Windows;
using System.Windows.Controls;
using WowBot.Presentation;

namespace WowBot.Views;

/// <summary>可点击录入按键的全键盘图，与定时按键页共用同一套外观与布局。</summary>
public partial class KeypadSelector : UserControl
{
    public static readonly DependencyProperty SelectedKeyProperty =
        DependencyProperty.Register(nameof(SelectedKey), typeof(string), typeof(KeypadSelector),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnSelectedKeyChanged));

    private readonly KeypadLayout _layout = new();

    public KeypadSelector()
    {
        InitializeComponent();
    }

    public string? SelectedKey
    {
        get => (string?)GetValue(SelectedKeyProperty);
        set => SetValue(SelectedKeyProperty, value);
    }

    /// <summary>主键盘区，按真实键盘分行排列。</summary>
    public IReadOnlyList<KeypadRow> MainRows => _layout.MainRows;

    /// <summary>右侧小键盘区。</summary>
    public IReadOnlyList<KeypadRow> NumpadRows => _layout.NumpadRows;

    private static void OnSelectedKeyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        ((KeypadSelector)d)._layout.Select(e.NewValue as string);
    }

    private void OnKeyClick(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: KeypadKey key })
        {
            SelectedKey = key.Value;
        }
    }
}
