using Prism.Commands;
using Prism.Events;
using WowBot.Events;

namespace WowBot.ViewModels;

public sealed class ToolboxViewModel(IEventAggregator events)
{
    public DelegateCommand OpenFishingCommand { get; } = new(() => events.GetEvent<NavigateEvent>().Publish(0));
    public DelegateCommand CalibrateCommand { get; } = new(() => events.GetEvent<NavigateEvent>().Publish(1));
    public DelegateCommand OpenTimedKeyCommand { get; } = new(() => events.GetEvent<NavigateEvent>().Publish(3));
    public DelegateCommand OpenBattlegroundCommand { get; } = new(() => events.GetEvent<NavigateEvent>().Publish(4));
}
