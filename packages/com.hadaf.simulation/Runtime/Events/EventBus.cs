using System;
using System.Collections.Generic;

namespace Hadaf.Sim.Events
{
    /// Typed, synchronous event bus. The simulation publishes; subscribers must not mutate
    /// simulation state (enforced by design: the bus only hands out readonly event structs,
    /// and subscribers outside the simulation have no reference to mutable state).
    /// Every published event is also kept in the tick's journal for replays and tests.
    public sealed class EventBus
    {
        interface IChannel { void Clear(); }
        sealed class Channel<T> : IChannel where T : struct, IMatchEvent
        {
            public readonly List<Action<T>> Handlers = new List<Action<T>>();
            public void Clear() => Handlers.Clear();
        }

        readonly Dictionary<Type, IChannel> _channels = new Dictionary<Type, IChannel>();
        readonly List<IMatchEvent> _journal = new List<IMatchEvent>();

        public IReadOnlyList<IMatchEvent> Journal => _journal;
        public bool KeepJournal = true;

        public IDisposable Subscribe<T>(Action<T> handler) where T : struct, IMatchEvent
        {
            var ch = GetChannel<T>();
            ch.Handlers.Add(handler);
            return new Unsubscriber(() => ch.Handlers.Remove(handler));
        }

        public void Publish<T>(in T evt) where T : struct, IMatchEvent
        {
            if (KeepJournal) _journal.Add(evt);
            if (!_channels.TryGetValue(typeof(T), out var c)) return;
            var handlers = ((Channel<T>)c).Handlers;
            for (int i = 0; i < handlers.Count; i++) handlers[i](evt);
        }

        public int Count<T>() where T : struct, IMatchEvent
        {
            int n = 0;
            for (int i = 0; i < _journal.Count; i++) if (_journal[i] is T) n++;
            return n;
        }

        Channel<T> GetChannel<T>() where T : struct, IMatchEvent
        {
            if (!_channels.TryGetValue(typeof(T), out var c)) { c = new Channel<T>(); _channels[typeof(T)] = c; }
            return (Channel<T>)c;
        }

        sealed class Unsubscriber : IDisposable
        {
            Action _a; public Unsubscriber(Action a) { _a = a; }
            public void Dispose() { _a?.Invoke(); _a = null; }
        }
    }
}
