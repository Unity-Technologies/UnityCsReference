// Unity C# reference source
// Copyright (c) Unity Technologies. For terms of use, see
// https://unity3d.com/legal/licenses/Unity_Reference_Only_License

using System;
using System.Runtime.CompilerServices;
using Unity.IntegerTime;

namespace Unity.Animations
{
    /// <summary>
    /// Structure representing a time interval.
    /// </summary>
    public struct DiscreteTimeInterval : System.IEquatable<DiscreteTimeInterval>, IFormattable
    {
        /// <summary>The largest time interval that a <see cref="DiscreteTime"/> can represent.</summary>
        /// <remarks>
        /// The real duration of this interval overflows, so <see cref="Duration"/> returns `DiscreteTime.MaxValue`
        /// instead.
        /// </remarks>
        public static readonly DiscreteTimeInterval MaxRange = new DiscreteTimeInterval(DiscreteTime.MinValue, DiscreteTime.MaxValue);

        ///<summary>Unit time interval [0, 1]</summary>
        public static readonly DiscreteTimeInterval UnitRange = new DiscreteTimeInterval(DiscreteTime.Zero, DiscreteTimeExtensions.One);

        /// <summary>The starting time of the interval</summary>
        public readonly DiscreteTime Start;

        /// <summary>The ending time of the interval</summary>
        public readonly DiscreteTime End;

        /// <summary>Creates an interval between two times.</summary>
        /// <remarks>
        /// The constructor sets <see cref="Start"/> to the smaller of the two times and <see cref="End"/> to the larger
        /// one, so the order of the arguments doesn't matter.
        /// </remarks>
        /// <param name="time0">The first bound of the interval.</param>
        /// <param name="time1">The second bound of the interval.</param>
        public DiscreteTimeInterval(DiscreteTime time0, DiscreteTime time1)
        {
            Start = time0.Min(time1);
            End = time0.Max(time1);
        }

        /// <summary>The duration of the interval</summary>
        /// <remarks>
        /// The duration of the interval is capped at `DiscreteTime.MaxValue`, so very large intervals might not satisfy
        /// `End = Start + Duration`.
        /// </remarks>
        public DiscreteTime Duration
        {
            get
            {
                // overflow
                if (unchecked(End.Value - Start.Value) < 0)
                    return DiscreteTime.MaxValue;
                return DiscreteTime.FromTicks(End.Value - Start.Value);
            }
        }

        /// <summary>The duration of the interval, in ticks, as a `ulong`.</summary>
        /// <remarks>Use this property if the duration can be larger than `DiscreteTime.MaxValue`.</remarks>
        public ulong DurationAsTick => (ulong)End.Value - (ulong)Start.Value;

        /// <summary>Checks whether a time value is inside the interval.</summary>
        /// <param name="t">The time value to test.</param>
        /// <returns>`true` if <paramref name="t"/> is between <see cref="Start"/> and <see cref="End"/>, inclusive. Otherwise, `false`.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Contains(DiscreteTime t) => t >= Start && t <= End;

        /// <summary>Checks whether another interval overlaps this interval.</summary>
        /// <remarks>Intervals that only touch at an endpoint overlap.</remarks>
        /// <param name="other">The interval to test against this interval.</param>
        /// <returns>`true` if the two intervals share at least one time value. Otherwise, `false`.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Overlaps(DiscreteTimeInterval other) => Start <= other.End && other.Start <= End;

        /// <summary>Returns the smallest interval containing both this interval and another one.</summary>
        /// <remarks>If there is a gap between the two intervals, the result includes the gap.</remarks>
        /// <param name="other">The interval to combine with this interval.</param>
        /// <returns>The smallest interval that contains this interval and <paramref name="other"/>.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public DiscreteTimeInterval Union(DiscreteTimeInterval other) => new DiscreteTimeInterval(Start.Min(other.Start), End.Max(other.End));

        /// <summary>Limits a time value to the interval.</summary>
        /// <param name="time">The time value to limit to the interval.</param>
        /// <returns><see cref="Start"/> if <paramref name="time"/> is before the interval, <see cref="End"/> if it is after the interval, and <paramref name="time"/> otherwise.</returns>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public DiscreteTime Clamp(DiscreteTime time) => End.Min(Start.Max(time));

        /// <summary>Determines whether this interval equals another object.</summary>
        /// <param name="o">The object to compare with this interval.</param>
        /// <returns>`true` if <paramref name="o"/> is a <see cref="DiscreteTimeInterval"/> with the same
        /// <see cref="Start"/> and <see cref="End"/>. Otherwise, `false`, including when <paramref name="o"/> is
        /// another type or `null`.</returns>
        public override bool Equals(object o) => o is DiscreteTimeInterval other && Equals(other);

        /// <summary>Determines whether this interval has the same start and end as another interval.</summary>
        /// <param name="other">The interval to compare with this interval.</param>
        /// <returns>`true` if <paramref name="other"/> has the same <see cref="Start"/> and <see cref="End"/>.
        /// Otherwise, `false`.</returns>
        public bool Equals(DiscreteTimeInterval other) =>  Start == other.Start && End == other.End;

        /// <summary>Computes a hash code for the interval.</summary>
        /// <returns>A hash code that combines <see cref="Start"/> and <see cref="End"/>.</returns>
        public override int GetHashCode() => (Start.GetHashCode() * 397) ^ End.GetHashCode();

        /// <summary>Converts the interval to a string.</summary>
        /// <returns>A string that lists <see cref="Start"/> and <see cref="End"/>.</returns>
        public override string ToString()
        {
            return $"{nameof(DiscreteTimeInterval)}({Start}, {End})";
        }

        /// <summary>Converts the interval to a string, using a format and culture-specific format information.</summary>
        /// <param name="format">The format string to apply to <see cref="Start"/> and <see cref="End"/>.</param>
        /// <param name="formatProvider">The object that provides culture-specific formatting information.</param>
        /// <returns>A string that lists <see cref="Start"/> and <see cref="End"/>, each formatted with
        /// <paramref name="format"/>.</returns>
        public string ToString(string format, IFormatProvider formatProvider)
        {
            return $"{nameof(DiscreteTimeInterval)}({Start.ToString(format,formatProvider)}, {End.ToString(format, formatProvider)})";
        }
    }
}
