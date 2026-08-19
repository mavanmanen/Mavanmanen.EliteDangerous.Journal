using System.Reflection;
using EliteJournalReader;
using EliteJournalReader.Events;
using JetBrains.Annotations;
using Mavanmanen.EliteDangerous.Journal.Core;
using Mavanmanen.EliteDangerous.Journal.Extensions;
using Microsoft.Extensions.DependencyInjection;

namespace Mavanmanen.EliteDangerous.Journal;

internal sealed class EliteJournalWatcher : IEliteJournalWatcher
{
    private readonly JournalWatcher _journalWatcher;
    private readonly StatusWatcher _statusWatcher;
    private readonly IServiceProvider _services;

    public EliteJournalWatcher(
        JournalWatcher journalWatcher,
        StatusWatcher statusWatcher,
        IServiceProvider services,
        IEnumerable<EventHandlerDefinition> eventHandlers)
    {
        _journalWatcher = journalWatcher;
        _statusWatcher = statusWatcher;
        _services = services;
        RegisterEventHandlers(eventHandlers);
    }

    private void RegisterEventHandlers(IEnumerable<EventHandlerDefinition> eventHandlers)
    {
        foreach (var (eventType, eventArgumentType) in eventHandlers)
        {
            if (eventType == typeof(StatusEvent))
            {
                RegisterStatusUpdatedEventHandler();
                continue;
            }

            RegisterGenericEvent(eventType, eventArgumentType);
        }
    }

    private readonly List<Delegate> _statusEventHandlers = [];
    private void RegisterStatusUpdatedEventHandler()
    {
        var statusUpdatedEvent = typeof(StatusWatcher).GetEvent(nameof(StatusWatcher.StatusUpdated))!;
        var dispatchDelegate = CreateDispatchDelegate(statusUpdatedEvent, typeof(StatusFileEvent));
        statusUpdatedEvent.AddEventHandler(_statusWatcher, dispatchDelegate);
        _statusEventHandlers.Add(dispatchDelegate);
    }

    private readonly List<(EventInfo firedEvent, JournalEvent journalEvent, Delegate dispatchDelegate)> _eventHandlers = [];
    private void RegisterGenericEvent(Type eventType, Type eventArgumentType)
    {
        var firedEvent = eventType.GetEvent(nameof(JournalEvent<>.Fired))!;
        var dispatchDelegate = CreateDispatchDelegate(firedEvent, eventArgumentType);
        var journalEvent = _journalWatcher.GetEvent(eventType);
        firedEvent.AddEventHandler(journalEvent, dispatchDelegate);
        _eventHandlers.Add((firedEvent, journalEvent, dispatchDelegate));
    }

    private Delegate CreateDispatchDelegate(EventInfo eventInfo, Type argumentType)
    {
        var dispatchMethod = typeof(EliteJournalWatcher)
            .GetMethod(nameof(Dispatch), BindingFlags.Instance | BindingFlags.NonPublic)!
            .MakeGenericMethod(argumentType);
        return Delegate.CreateDelegate(eventInfo.EventHandlerType!, this, dispatchMethod);
    }

    private void UnregisterEventHandlers()
    {
        foreach (var (firedEvent, journalEvent, dispatchDelegate) in _eventHandlers)
        {
            firedEvent.RemoveEventHandler(journalEvent, dispatchDelegate);
        }

        foreach (var statusEventHandler in _statusEventHandlers)
        {
            var statusUpdatedEvent = typeof(StatusWatcher).GetEvent(nameof(StatusWatcher.StatusUpdated))!;
            statusUpdatedEvent.RemoveEventHandler(_statusWatcher, statusEventHandler);
        }
    }

    public async Task StartAsync()
    {
        await _journalWatcher.StartWatching();
        _statusWatcher.StartWatching();
    }

    public async Task StopAsync()
    {
        _statusWatcher.StartWatching();
        await _journalWatcher.StopWatchingAsync();
    }

    public void AddEventHandler<TEvent, TEventArgs>(EventHandler<TEventArgs> eventHandler)
        where TEvent : JournalEvent<TEventArgs>
        where TEventArgs : JournalEventArgs, new()
    {
        if (eventHandler is EventHandler<StatusFileEvent> statusEventHandler)
        {
            _statusWatcher.StatusUpdated += statusEventHandler;
        }
        else
        {
            _journalWatcher.GetEvent<TEvent>().AddHandler(eventHandler);
        }
    }

    public void RemoveEventHandler<TEvent, TEventArgs>(EventHandler<TEventArgs> eventHandler)
        where TEvent : JournalEvent<TEventArgs>
        where TEventArgs : JournalEventArgs, new()
    {
        if (eventHandler is EventHandler<StatusFileEvent> statusEventHandler)
        {
            _statusWatcher.StatusUpdated -= statusEventHandler;
        }
        else
        {
            _journalWatcher.GetEvent<TEvent>().RemoveHandler(eventHandler);
        }
    }

    [UsedImplicitly]
    private void Dispatch<TArgs>(object? __, TArgs args) where TArgs : JournalEventArgs, new() => _ = DispatchAsync(args);

    private async Task DispatchAsync<TArgs>(TArgs args) where TArgs : JournalEventArgs, new()
    {
        using var scope = _services.CreateScope();
        var handler = scope.ServiceProvider.GetService<IEliteEventHandler<TArgs>>();
        if (handler != null)
        {
            await handler.InvokeAsync(args);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await StopAsync();
        UnregisterEventHandlers();
        _eventHandlers.Clear();
        _journalWatcher.Dispose();
    }
}