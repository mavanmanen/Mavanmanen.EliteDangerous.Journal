using System.Reflection;
using EliteJournalReader;
using JetBrains.Annotations;
using Mavanmanen.EliteDangerous.Journal.Core;
using Microsoft.Extensions.DependencyInjection;

namespace Mavanmanen.EliteDangerous.Journal.Extensions;

internal sealed record EventHandlerDefinition(Type EventType, Type EventArgumentType);

[UsedImplicitly(ImplicitUseTargetFlags.WithMembers)]
public static class ServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public IServiceCollection AddEliteEventHandlers(Assembly assembly)
        {
            foreach (var eventHandlerType in FindValidJournalEventHandlers(assembly))
            {
                var journalEventHandlerAttribute = eventHandlerType.GetCustomAttributes().FirstOrDefault(IsJournalEventHandlerAttribute);
                var interfaceType = eventHandlerType.GetInterfaces().FirstOrDefault(IsJournalEventHandler);

                if (journalEventHandlerAttribute == null || interfaceType == null)
                {
                    continue;
                }
                
                var eventType = journalEventHandlerAttribute.GetType().GenericTypeArguments.Single();
                var eventArgumentType = interfaceType.GetGenericArguments().Single();
                
                services.AddTransient(interfaceType, eventHandlerType);
                services.AddSingleton(new EventHandlerDefinition(eventType, eventArgumentType));
            }

            return services;
        }

        public IServiceCollection AddEliteJournalWatcher(string journalPath)
        {
            services.AddSingleton(new StatusWatcher(journalPath));
            services.AddSingleton(new JournalWatcher(journalPath));
            services.AddSingleton<IEliteJournalWatcher, EliteJournalWatcher>();

            return services;
        }

        private static List<Type> FindValidJournalEventHandlers(Assembly assembly) =>
        [
            .. assembly
                .GetTypes()
                .Where(t => t is { IsClass: true, IsAbstract: false } &&
                            t.GetInterfaces().Any(IsJournalEventHandler) &&
                            t.GetCustomAttributes().Any(IsJournalEventHandlerAttribute))
        ];
        
        private static bool IsJournalEventHandler(Type type) => type.IsGenericType && type.GetGenericTypeDefinition() == typeof(IEliteEventHandler<>);
        private static bool IsJournalEventHandlerAttribute(Attribute attribute) => attribute.GetType().IsGenericType && attribute.GetType().GetGenericTypeDefinition() == typeof(EliteEventHandlerAttribute<>);
    }
}