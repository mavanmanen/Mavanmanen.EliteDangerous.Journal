using EliteJournalReader;
using JetBrains.Annotations;

namespace Mavanmanen.EliteDangerous.Journal.Core;

[UsedImplicitly]
[AttributeUsage(AttributeTargets.Class)]
public sealed class EliteEventHandlerAttribute<TEvent> : Attribute where TEvent : JournalEvent;