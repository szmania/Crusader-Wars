using System;
using System.Collections.Generic;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// CC-171 Phase 11: deterministic Random test double. Yields queued NextDouble
    /// values in order and records how many draws were consumed, so a test can pin
    /// the exact roll outcome and assert how many rolls the resolver burned
    /// (the mutual-exclusion contract: when the player roll succeeds, the AI roll
    /// is never drawn).
    /// </summary>
    public sealed class StubRandom : Random
    {
        private readonly Queue<double> _values;

        /// <summary>Number of NextDouble draws consumed so far.</summary>
        public int CallCount { get; private set; }

        public StubRandom(params double[] values)
        {
            _values = new Queue<double>(values ?? Array.Empty<double>());
        }

        public override double NextDouble()
        {
            CallCount++;
            // Default when the queue is exhausted: 1.0 (fails every chance check).
            return _values.Count > 0 ? _values.Dequeue() : 1.0;
        }
    }
}
