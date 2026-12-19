namespace Cirreum.Coordination;

/// <summary>
/// Extensions for <see cref="ILeaseProvider"/>.
/// </summary>
public static class LeaseProviderExtensions {

	// The longest delay a timer accepts.
	private static readonly TimeSpan MaxDuration = TimeSpan.FromMilliseconds(uint.MaxValue - 1);

	extension(ILeaseProvider provider) {

		/// <summary>
		/// Takes the lease if nobody holds it, and renews it until the result is disposed.
		/// </summary>
		/// <param name="name">The name of the lease. Must be non-empty.</param>
		/// <param name="duration">How long the lease outlives a holder that stops; must be positive and at most
		/// 49 days.</param>
		/// <param name="options">Optional settings.</param>
		/// <param name="cancellationToken">Cancels taking the lease. It does not affect a lease already held.</param>
		/// <returns>The held lease, or <see langword="null"/> when another holder has it.</returns>
		public async ValueTask<HeldLease?> TryHoldAsync(
			string name,
			TimeSpan duration,
			LeaseHoldOptions? options = null,
			CancellationToken cancellationToken = default) {

			ArgumentNullException.ThrowIfNull(provider);
			ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration, TimeSpan.Zero);
			ArgumentOutOfRangeException.ThrowIfGreaterThan(duration, MaxDuration);

			var renewEvery = options?.RenewEvery ?? (duration / 3);
			if (renewEvery <= TimeSpan.Zero || renewEvery >= duration) {
				throw new ArgumentOutOfRangeException(
					nameof(options), renewEvery, "The renewal interval must be positive and shorter than the lease.");
			}

			// Measured from before the call, so a slow reply never makes the lease look longer than it is.
			var time = options?.TimeProvider ?? TimeProvider.System;
			var asked = time.GetTimestamp();

			return await provider.TryAcquireAsync(name, duration, cancellationToken).ConfigureAwait(false) is { } lease
				? new HeldLease(provider, lease, duration, renewEvery, asked, time, options?.Logger)
				: null;
		}

	}

}
