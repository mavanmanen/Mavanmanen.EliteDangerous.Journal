using EliteJournalReader;
using JetBrains.Annotations;

namespace Mavanmanen.EliteDangerous.Journal.Core;

[UsedImplicitly(ImplicitUseTargetFlags.WithInheritors)]
public interface IEliteJournalWatcher : IAsyncDisposable
{
    [UsedImplicitly]
    public Task StartAsync();
    
    [UsedImplicitly]
    public Task StopAsync();
    
    [UsedImplicitly]
    public void AddEventHandler<TEvent, TEventArgs>(EventHandler<TEventArgs> eventHandler) 
        where TEvent : JournalEvent<TEventArgs> 
        where TEventArgs : JournalEventArgs, new();
    
    [UsedImplicitly]
    public void RemoveEventHandler<TEvent, TEventArgs>(EventHandler<TEventArgs> eventHandler) 
        where TEvent : JournalEvent<TEventArgs> 
        where TEventArgs : JournalEventArgs, new();
}