namespace Cirreum.Coordination;

/// <summary>
/// Single-instance in-memory <see cref="ILeaseProvider"/>. Correct for single-instance and development deployments;
/// it does not coordinate across instances.
/// </summary>
internal sealed class InMemoryLeaseProvider(TimeProvider? timeProvider = null) : ILeaseProvider {

	private const int SweepThreshold = 1000;

	private readonly CoordinationClock _clock = new(timeProvider);
	private readonly Lock _gate = new();
	private readonly Dictionary<string, Holding> _holdings = new(StringComparer.Ordinal);
	private long _lastFencingNumber;
	private int _takenSinceSweep;

	/// <inheritdoc />
	public ValueTask<Lease?> TryAcquireAsync(string name, TimeSpan duration, CancellationToken cancellationToken = default) {
		ArgumentException.ThrowIfNullOrWhiteSpace(name);
		CoordinationClock.ThrowIfNotPositive(duration, nameof(duration));
		cancellationToken.ThrowIfCancellationRequested();

		lock (this._gate) {
			var now = this._clock.Now;
			if (this._holdings.TryGetValue(name, out var held) && held.Deadline > now) {
				return ValueTask.FromResult<Lease?>(null);
			}

			this.MaybeSweep(now);

			// Starting from the clock keeps the numbers rising across a restart of the process.
			this._lastFencingNumber = Math.Max(this._lastFencingNumber + 1, this._clock.UnixTimeMilliseconds);
			var lease = new Lease(name, Guid.NewGuid().ToString("N"), this._lastFencingNumber);
			this._holdings[name] = new Holding(lease.Token, this._clock.DeadlineAfter(duration, nameof(duration)));
			return ValueTask.FromResult<Lease?>(lease);
		}
	}

	/// <inheritdoc />
	public ValueTask<bool> TryRenewAsync(Lease lease, TimeSpan duration, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(lease);
		CoordinationClock.ThrowIfNotPositive(duration, nameof(duration));
		cancellationToken.ThrowIfCancellationRequested();

		lock (this._gate) {
			if (!this.IsHeld(lease)) {
				return ValueTask.FromResult(false);
			}
			this._holdings[lease.Name] = new Holding(lease.Token, this._clock.DeadlineAfter(duration, nameof(duration)));
			return ValueTask.FromResult(true);
		}
	}

	/// <inheritdoc />
	public ValueTask ReleaseAsync(Lease lease, CancellationToken cancellationToken = default) {
		ArgumentNullException.ThrowIfNull(lease);
		cancellationToken.ThrowIfCancellationRequested();

		lock (this._gate) {
			if (this.IsHeld(lease)) {
				this._holdings.Remove(lease.Name);
			}
		}
		return ValueTask.CompletedTask;
	}

	private bool IsHeld(Lease lease) =>
		this._holdings.TryGetValue(lease.Name, out var held)
		&& held.Token == lease.Token
		&& held.Deadline > this._clock.Now;

	// Removes leases that expired without being released, so names that are never used again do not collect.
	private void MaybeSweep(long now) {
		if (++this._takenSinceSweep < SweepThreshold) {
			return;
		}
		this._takenSinceSweep = 0;
		foreach (var (name, held) in this._holdings) {
			if (held.Deadline <= now) {
				this._holdings.Remove(name);
			}
		}
	}

	private readonly record struct Holding(string Token, long Deadline);

}
