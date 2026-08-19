using EliteJournalReader;
using JetBrains.Annotations;

namespace Mavanmanen.EliteDangerous.Journal.Core;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers | ImplicitUseTargetFlags.WithInheritors)]
public interface IEliteJournalWatcher : IAsyncDisposable
{
    public Task StartAsync();
    public Task StopAsync();

    public void AddEventHandler<TEvent, TEventArgs>(EventHandler<TEventArgs> eventHandler) 
        where TEvent : JournalEvent<TEventArgs> 
        where TEventArgs : JournalEventArgs, new();
    
    public void RemoveEventHandler<TEvent, TEventArgs>(EventHandler<TEventArgs> eventHandler) 
        where TEvent : JournalEvent<TEventArgs> 
        where TEventArgs : JournalEventArgs, new();
}