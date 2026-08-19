using System.Reflection;
using EliteJournalReader;
using EliteJournalReader.Events;
using JetBrains.Annotations;

namespace Mavanmanen.EliteDangerous.Journal;

[AttributeUsage(AttributeTargets.Class)]
internal sealed class JournalEventHandlerAttribute<TEvent> : Attribute where TEvent : JournalEvent;

[UsedImplicitly(ImplicitUseTargetFlags.WithInheritors)]
internal interface IJournalEventHandler<in TEventArgs> where TEventArgs : JournalEventArgs, new()
{
    public Task InvokeAsync(TEventArgs args);
}

public interface IEliteJournalWatcher : IDisposable
{
    internal event EventHandler? GameLoad;
    internal event EventHandler? Shutdown;
    public Task StartAsync();
    public Task StopAsync();
}

public sealed class EliteJournalWatcher : IEliteJournalWatcher
{
    private readonly JournalWatcher _journalWatcher;
    private readonly IServiceProvider _services;

    private sealed record EventHandlerDefinition(EventInfo FiredEvent, JournalEvent JournalEvent, Delegate HandlerDelegate);

    private readonly List<EventHandlerDefinition> _eventHandlers = [];
    private readonly IsLiveEvent _onLiveEvent;
    public event EventHandler? GameLoad;
    public event EventHandler? Shutdown;

    public EliteJournalWatcher(JournalWatcher journalWatcher, IServiceProvider services)
    {
        _journalWatcher = journalWatcher;
        _services = services;
        foreach (var eventHandlerType in FindValidJournalEventHandlers())
        {
            var journalEventHandlerAttribute = eventHandlerType.GetCustomAttributes().Single(a => a.GetType().IsAssignableTo(typeof(JournalEventHandlerAttribute<>)));
            var eventType = journalEventHandlerAttribute.GetType().GenericTypeArguments.Single();
            var journalEvent = journalWatcher.GetEvent(eventType);
            var firedEvent = eventType.GetEvent("Fired");
            if (firedEvent == null)
            {
                continue;
            }

            var eventArgsType = firedEvent.EventHandlerType!.GetMethod("Invoke")!.GetParameters()[1].ParameterType;
            var dispatcherType = typeof(EventDispatcher<>).MakeGenericType(eventArgsType);
            var dispatcher = Activator.CreateInstance(dispatcherType, this, eventHandlerType);
            var handlerMethod = dispatcherType.GetMethod(nameof(EventDispatcher<>.HandleEvent))!;
            var handlerDelegate = Delegate.CreateDelegate(firedEvent.EventHandlerType, dispatcher, handlerMethod);
            _eventHandlers.Add(new EventHandlerDefinition(firedEvent, journalEvent, handlerDelegate));
        }

        journalWatcher.GetEvent<LoadGameEvent>().Fired += (_, _) => GameLoad?.Invoke(this, EventArgs.Empty);
        journalWatcher.GetEvent<ShutdownEvent>().Fired += (_, _) => Shutdown?.Invoke(this, EventArgs.Empty);

        _onLiveEvent = journalWatcher.GetEvent<IsLiveEvent>();
        _onLiveEvent.Fired += OnLiveEvent;
    }
    
    private static List<Type>? _cachedJournalEvents;
    private static List<Type> FindValidJournalEventHandlers()
    {
        _cachedJournalEvents ??=
        [
            .. Assembly.GetAssembly(typeof(IJournalEventHandler<>))!
                .GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } &&
                            t.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IJournalEventHandler<>)) &&
                            t.GetCustomAttributes().Any(a => a.GetType().IsAssignableTo(typeof(JournalEventHandlerAttribute<>))))
        ];

        return _cachedJournalEvents;
    }


    private void OnLiveEvent(object? sender, IsLiveEvent.IsLiveEventArgs e)
    {
        RegisterEventHandlers();
        _onLiveEvent.Fired -= OnLiveEvent;
    }

    private void RegisterEventHandlers()
    {
        foreach (var (firedEvent, journalEvent, handlerDelegate) in _eventHandlers)
        {
            firedEvent.AddEventHandler(journalEvent, handlerDelegate);
        }
    }

    public async Task StartAsync()
    {
        await _journalWatcher.StartWatching();
#if DEBUG
        GameLoad?.Invoke(this, EventArgs.Empty);
#endif
    }
    public async Task StopAsync() => await _journalWatcher.StopWatchingAsync();


    public void Dispose()
    {
        Task.Run(async () => await StopAsync()).GetAwaiter().GetResult();
        foreach (var (firedEvent, journalEvent, handlerDelegate) in _eventHandlers)
        {
            firedEvent.RemoveEventHandler(journalEvent, handlerDelegate);
        }
        _eventHandlers.Clear();
    }

    private sealed class EventDispatcher<TArgs>(EliteJournalWatcher engine) where TArgs : JournalEventArgs, new()
    {
        public void HandleEvent(object? sender, TArgs args) => _ = engine.DispatchAsync(args);
    }

    private async Task DispatchAsync<TArgs>(TArgs args) where TArgs : JournalEventArgs, new()
    {
        using var scope = _services.CreateScope();
        var handler = scope.ServiceProvider.GetService<IJournalEventHandler<TArgs>>();
        if (handler != null)
        {
            await handler.InvokeAsync(args);
        }
    }
}