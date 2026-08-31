using System;
using System.Collections.Generic;
using System.Reflection;
using TEngine;

namespace GameLogic
{
    internal static class GlobalEventSystem
    {
        private sealed class EventRegistration
        {
            internal int EventType { get; }
            internal Delegate Handler { get; }

            internal EventRegistration(int eventType, Delegate handler)
            {
                EventType = eventType;
                Handler = handler;
            }
        }

        private static readonly List<EventRegistration> m_Registrations = new List<EventRegistration>();

        internal static void Initialize(IEnumerable<Assembly> assemblies)
        {
            foreach (Assembly assembly in assemblies)
            {
                foreach (Type handlerType in assembly.GetTypes())
                {
                    object[] attributes = handlerType.GetCustomAttributes(typeof(EventHandlerAttribute), false);
                    for (int i = 0; i < attributes.Length; i++)
                    {
                        Register(handlerType, (EventHandlerAttribute)attributes[i]);
                    }
                }
            }
        }

        internal static void Shutdown()
        {
            for (int i = m_Registrations.Count - 1; i >= 0; i--)
            {
                EventRegistration registration = m_Registrations[i];
                GameEvent.EventMgr.Dispatcher.RemoveEventListener(registration.EventType, registration.Handler);
            }

            m_Registrations.Clear();
        }

        private static void Register(Type handlerType, EventHandlerAttribute attribute)
        {
            object handler = Activator.CreateInstance(handlerType, true);
            InterfaceMapping interfaceMapping = handlerType.GetInterfaceMap(attribute.EventInterfaceType);

            for (int i = 0; i < interfaceMapping.InterfaceMethods.Length; i++)
            {
                MethodInfo interfaceMethod = interfaceMapping.InterfaceMethods[i];
                MethodInfo targetMethod = interfaceMapping.TargetMethods[i];
                Type delegateType = GetActionType(interfaceMethod.GetParameters());
                Delegate callback = Delegate.CreateDelegate(delegateType, handler, targetMethod);
                int eventType = RuntimeId.ToRuntimeId($"{attribute.EventInterfaceType.Name}_Event.{interfaceMethod.Name}");

                GameEvent.EventMgr.Dispatcher.AddEventListener(eventType, callback);
                m_Registrations.Add(new EventRegistration(eventType, callback));
            }
        }

        private static Type GetActionType(ParameterInfo[] parameters)
        {
            Type[] parameterTypes = new Type[parameters.Length];
            for (int i = 0; i < parameters.Length; i++)
            {
                parameterTypes[i] = parameters[i].ParameterType;
            }

            switch (parameterTypes.Length)
            {
                case 0:
                    return typeof(Action);
                case 1:
                    return typeof(Action<>).MakeGenericType(parameterTypes);
                case 2:
                    return typeof(Action<,>).MakeGenericType(parameterTypes);
                case 3:
                    return typeof(Action<,,>).MakeGenericType(parameterTypes);
                case 4:
                    return typeof(Action<,,,>).MakeGenericType(parameterTypes);
                case 5:
                    return typeof(Action<,,,,>).MakeGenericType(parameterTypes);
                case 6:
                    return typeof(Action<,,,,,>).MakeGenericType(parameterTypes);
                default:
                    throw new NotSupportedException("Event handler supports up to six parameters.");
            }
        }
    }
}
