using System;
using System.Collections.Generic;

namespace CrusaderWars.Tests.Ambush
{
    /// <summary>
    /// Deterministic <see cref="Random"/> test double for CC-171 ambush resolution tests.
    ///
    /// <see cref="AmbushResolver.Resolve"/> consumes draws in a fixed order (player roll first,
    /// then the AI roll), and skips the player roll entirely when the player's effective chance
    /// is zero. Handing the resolver a queued-value stub lets a test pin the exact outcome of a
    /// roll instead of relying on a seed, and <see cref="CallCount"/> lets it assert how many
    /// draws were burned - which is how the stance gating is proven.
    /// </summary>
    internal sealed class StubRandom : Random
    {
        private readonly Queue<double> _values;
        private readonly List<double> _consumed = new List<double>();
        private readonly double _fallback;

        /// <param name="values">Values returned in order; the queue is drained front-to-back.</param>
        /// <param name="fallback">Value returned once the queue is empty (default 0.0 = always succeeds).</param>
        public StubRandom(IEnumerable<double> values, double fallback = 0.0)
        {
            _values = new Queue<double>(values);
            _fallback = fallback;
        }

        /// <summary>Number of <see cref="NextDouble"/> calls the resolver made.</summary>
        public int CallCount => _consumed.Count;

        /// <summary>Every value handed out, in call order.</summary>
        public IReadOnlyList<double> Consumed => _consumed;

        public override double NextDouble()
        {
            double value = _values.Count > 0 ? _values.Dequeue() : _fallback;
            _consumed.Add(value);
            return value;
        }
    }
}
