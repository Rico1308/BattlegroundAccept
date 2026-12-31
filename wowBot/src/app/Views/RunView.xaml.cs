using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using WowBot.Presentation;
using WowBot.ViewModels;

namespace WowBot.Views;

public partial class RunView : UserControl
{
    private INotifyCollectionChanged? _logs;

    public RunView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (_logs is not null) return;
        _logs = LogList.ItemsSource as INotifyCollectionChanged;
        if (_logs is not null) _logs.CollectionChanged += OnLogsChanged;
        ScrollToLatest();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_logs is not null) _logs.CollectionChanged -= OnLogsChanged;
        _logs = null;
    }

    private void OnLogsChanged(object? sender, NotifyCollectionChangedEventArgs e) => ScrollToLatest();

    /// <summary>在输入框内直接按物理键盘按键录入 Better Fishing 快捷键。</summary>
    private void OnBetterFishingKeyCapture(object sender, KeyEventArgs e)
    {
        if (DataContext is not RunViewModel viewModel)
        {
            return;
        }

        var text = KeyCapture.ToKeyName(e);
        if (text is null)
        {
            return;
        }

        viewModel.Session.Settings.BetterFishingKey = text;
        e.Handled = true;
    }

    // Keep automatic log scrolling inside its own list instead of moving the whole workspace.
    private void OnLogBringIntoView(object sender, RequestBringIntoViewEventArgs e) => e.Handled = true;

    private void ScrollToLatest()
    {
        if (LogList.Items.Count > 0) LogList.ScrollIntoView(LogList.Items[^1]);
    }
}
