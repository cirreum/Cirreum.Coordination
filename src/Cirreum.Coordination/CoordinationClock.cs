namespace Cirreum.Coordination;

/// <summary>
/// The clock of the in-memory backend. Deadlines use the monotonic timestamp of the <see cref="TimeProvider"/>, so a
/// change to the wall clock can neither expire a live entry nor extend it.
/// </summary>
internal sealed class CoordinationClock(TimeProvider? timeProvider) {

	private readonly TimeProvider _time = timeProvider ?? TimeProvider.System;

	/// <summary>The monotonic time in milliseconds. Only comparable with values of the same clock.</summary>
	internal long Now => (long)this._time.GetElapsedTime(0).TotalMilliseconds;

	/// <summary>The wall clock in Unix milliseconds.</summary>
	internal long UnixTimeMilliseconds => this._time.GetUtcNow().ToUnixTimeMilliseconds();

	/// <summary>
	/// The deadline <paramref name="window"/> from now, rounded up so that a positive window below a millisecond
	/// does not expire at once. <see cref="TimeSpan.MaxValue"/> does not overflow.
	/// </summary>
	internal long DeadlineAfter(TimeSpan window, string paramName) {
		ThrowIfNotPositive(window, paramName);
		return this.Now + (long)Math.Ceiling(window.TotalMilliseconds);
	}

	/// <summary>Rejects a window that would never expire or would expire at once.</summary>
	internal static void ThrowIfNotPositive(TimeSpan window, string paramName) {
		if (window <= TimeSpan.Zero) {
			throw new ArgumentOutOfRangeException(
				paramName, window,
				"Coordination windows require a positive duration; a non-positive value would create an entry that never expires.");
		}
	}

}
