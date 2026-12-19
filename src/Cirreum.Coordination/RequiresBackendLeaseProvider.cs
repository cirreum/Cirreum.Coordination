namespace Cirreum.Coordination;

/// <summary>
/// Fail-closed <see cref="ILeaseProvider"/> sentinel, registered by
/// <see cref="CoordinationServiceCollectionExtensions.RequireLeases"/> until a backend is chosen. Every call throws,
/// so a misconfigured host can never silently hold a lease that covers one process only.
/// <see cref="CoordinationPostureValidator"/> detects it at startup.
/// </summary>
internal sealed class RequiresBackendLeaseProvider : ILeaseProvider {

	/// <inheritdoc />
	public ValueTask<Lease?> TryAcquireAsync(string name, TimeSpan duration, CancellationToken cancellationToken = default) =>
		throw CoordinationPostureValidator.NoBackendError(nameof(ILeaseProvider));

	/// <inheritdoc />
	public ValueTask<bool> TryRenewAsync(Lease lease, TimeSpan duration, CancellationToken cancellationToken = default) =>
		throw CoordinationPostureValidator.NoBackendError(nameof(ILeaseProvider));

	/// <inheritdoc />
	public ValueTask ReleaseAsync(Lease lease, CancellationToken cancellationToken = default) =>
		throw CoordinationPostureValidator.NoBackendError(nameof(ILeaseProvider));

}
