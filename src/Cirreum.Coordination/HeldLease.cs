namespace Cirreum.Coordination;

using Microsoft.Extensions.Logging;

/// <summary>
/// A lease that is renewed in the background until it is disposed, which releases it.
/// </summary>
/// <remarks>
/// A renewal that fails is tried again at the next interval. <see cref="Lost"/> is cancelled when the provider
/// reports that the lease is no longer held, or when its time runs out with no successful renewal.
/// </remarks>
public sealed partial class HeldLease : IAsyncDisposable {

	private readonly ILeaseProvider _provider;
	private readonly TimeSpan _duration;
	private readonly TimeSpan _renewEvery;
	private readonly TimeProvider _time;
	private readonly ILogger? _logger;
	private readonly CancellationTokenSource _lost;
	private readonly CancellationTokenSource _stop;
	private readonly Task _renewing;
	private int _disposed;

	internal HeldLease(
		ILeaseProvider provider,
		Lease lease,
		TimeSpan duration,
		TimeSpan renewEvery,
		long asked,
		TimeProvider time,
		ILogger? logger) {

		this._provider = provider;
		this._duration = duration;
		this._renewEvery = renewEvery;
		this._time = time;
		this._logger = logger;
		this._lost = new CancellationTokenSource(this.RemainingSince(asked), time);
		this._stop = CancellationTokenSource.CreateLinkedTokenSource(this._lost.Token);
		this.Lease = lease;
		this.Lost = this._lost.Token;
		this._renewing = this.RenewAsync(this._stop.Token);
	}

	/// <summary>The lease.</summary>
	public Lease Lease { get; }

	/// <summary>
	/// Cancelled when the lease is lost, so the work can stop. Disposing does not cancel it.
	/// </summary>
	public CancellationToken Lost { get; }

	/// <summary>
	/// Stops renewing and releases the lease. A release that fails is logged; the lease then expires by itself.
	/// </summary>
	public async ValueTask DisposeAsync() {
		if (Interlocked.Exchange(ref this._disposed, 1) != 0) {
			return;
		}

		await this._stop.CancelAsync().ConfigureAwait(false);
		await this._renewing.ConfigureAwait(false);
		this._lost.CancelAfter(Timeout.InfiniteTimeSpan);

		try {
			await this._provider.ReleaseAsync(this.Lease, CancellationToken.None).ConfigureAwait(false);
		} catch (Exception e) {
			this.LogReleaseFailed(e, this.Lease.Name);
		}

		this._stop.Dispose();
		this._lost.Dispose();
	}

	private async Task RenewAsync(CancellationToken stopping) {
		while (true) {
			try {
				await Task.Delay(this._renewEvery, this._time, stopping).ConfigureAwait(false);

				var asked = this._time.GetTimestamp();
				if (!await this._provider.TryRenewAsync(this.Lease, this._duration, stopping).ConfigureAwait(false)) {
					await this.LoseAsync().ConfigureAwait(false);
					break;
				}
				this._lost.CancelAfter(this.RemainingSince(asked));
			} catch (Exception) when (stopping.IsCancellationRequested) {
				break;
			} catch (Exception e) {
				this.LogRenewalFailed(e, this.Lease.Name);
			}
		}

		if (this._lost.IsCancellationRequested) {
			this.LogLost(this.Lease.Name);
		}
	}

	// A callback registered on Lost that throws must not fail the disposal that awaits the renewals.
	private async Task LoseAsync() {
		try {
			await this._lost.CancelAsync().ConfigureAwait(false);
		} catch (AggregateException e) {
			this.LogLostCallbackFailed(e, this.Lease.Name);
		}
	}

	private TimeSpan RemainingSince(long asked) {
		var remaining = this._duration - this._time.GetElapsedTime(asked);
		return remaining > TimeSpan.Zero ? remaining : TimeSpan.Zero;
	}

	private void LogRenewalFailed(Exception exception, string name) {
		if (this._logger is not null) {
			Log.RenewalFailed(this._logger, exception, name);
		}
	}

	private void LogLost(string name) {
		if (this._logger is not null) {
			Log.Lost(this._logger, name);
		}
	}

	private void LogLostCallbackFailed(Exception exception, string name) {
		if (this._logger is not null) {
			Log.LostCallbackFailed(this._logger, exception, name);
		}
	}

	private void LogReleaseFailed(Exception exception, string name) {
		if (this._logger is not null) {
			Log.ReleaseFailed(this._logger, exception, name);
		}
	}

	private static partial class Log {

		[LoggerMessage(EventId = 1, Level = LogLevel.Warning,
			Message = "Renewing the lease '{Name}' failed. It is tried again at the next interval.")]
		public static partial void RenewalFailed(ILogger logger, Exception exception, string name);

		[LoggerMessage(EventId = 2, Level = LogLevel.Warning,
			Message = "The lease '{Name}' was lost while it was still in use.")]
		public static partial void Lost(ILogger logger, string name);

		[LoggerMessage(EventId = 3, Level = LogLevel.Error,
			Message = "A callback for the loss of the lease '{Name}' failed.")]
		public static partial void LostCallbackFailed(ILogger logger, Exception exception, string name);

		[LoggerMessage(EventId = 4, Level = LogLevel.Warning,
			Message = "Releasing the lease '{Name}' failed. It expires by itself.")]
		public static partial void ReleaseFailed(ILogger logger, Exception exception, string name);

	}

}
