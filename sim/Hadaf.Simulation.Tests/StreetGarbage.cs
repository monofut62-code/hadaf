using System;
using Hadaf.Sim.Street;
using NUnit.Framework;

namespace Hadaf.Simulation.Tests
{
    public class StreetGarbageTests
    {
        /// The rooftop's own simulation runs twice a frame (the match and the one a goal's replay is taken from): it must not leave work for the garbage collector.
        [Test]
        public void A_tick_leaves_next_to_nothing_for_the_garbage_collector()
        {
            var m = new StreetMatch(5); for (int i = 0; i < 600; i++) m.Step(default, default);
            long before = GC.GetAllocatedBytesForCurrentThread(); const int N = 3000; for (int i = 0; i < N; i++) m.Step(default, default); double each = (GC.GetAllocatedBytesForCurrentThread() - before) / (double)N;
            TestContext.WriteLine($"bytes a tick: {each:0}"); Assert.Less(each, 200.0);
        }
    }
}
