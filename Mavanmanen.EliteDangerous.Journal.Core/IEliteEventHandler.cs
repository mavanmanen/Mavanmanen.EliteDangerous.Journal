using EliteJournalReader;
using JetBrains.Annotations;

namespace Mavanmanen.EliteDangerous.Journal.Core;

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers | ImplicitUseTargetFlags.WithInheritors)]
public interface IEliteEventHandler<in TEventArgs> where TEventArgs : JournalEventArgs, new()
{
    public Task InvokeAsync(TEventArgs args);
}