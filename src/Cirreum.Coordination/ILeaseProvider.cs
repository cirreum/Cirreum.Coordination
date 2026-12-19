namespace Cirreum.Coordination;

/// <summary>
/// Gives a named lease to one holder at a time, for a limited time. If the holder stops, the lease expires and
/// another can take it.
/// </summary>
/// <remarks>
/// <para>
/// Most callers use <see cref="LeaseProviderExtensions.extension(ILeaseProvider).TryHoldAsync"/>, which renews the
/// lease while the work runs and releases it afterwards.
/// </para>
/// <para>
/// A lease cannot prevent every overlap: a holder that is paused may outlive its lease and then continue. Where that
/// would do harm, store <see cref="Lease.FencingNumber"/> with the data and refuse a write that carries a lower one.
/// </para>
/// </remarks>
public interface ILeaseProvider {

	/// <summary>
	/// Takes the lease if nobody holds it. Does not wait.
	/// </summary>
	/// <param name="name">The name of the lease. Must be non-empty.</param>
	/// <param name="duration">How long the lease is held unless it is renewed; must be positive.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>The lease, or <see langword="null"/> when another holder has it.</returns>
	ValueTask<Lease?> TryAcquireAsync(string name, TimeSpan duration, CancellationToken cancellationToken = default);

	/// <summary>
	/// Extends the lease to <paramref name="duration"/> from now, if it is still held.
	/// </summary>
	/// <param name="lease">The lease to renew.</param>
	/// <param name="duration">How long the lease is held from now; must be positive.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns><see langword="true"/> when renewed; <see langword="false"/> when the lease has expired or been
	/// released, whether or not another holder has taken it since.</returns>
	ValueTask<bool> TryRenewAsync(Lease lease, TimeSpan duration, CancellationToken cancellationToken = default);

	/// <summary>
	/// Gives the lease up. Does nothing when it is no longer held.
	/// </summary>
	/// <param name="lease">The lease to release.</param>
	/// <param name="cancellationToken">Cancellation token. Do not pass the token of the work itself: cancelled work
	/// would keep its lease until it expires.</param>
	ValueTask ReleaseAsync(Lease lease, CancellationToken cancellationToken = default);

}
