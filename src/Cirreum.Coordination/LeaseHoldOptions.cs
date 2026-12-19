namespace Cirreum.Coordination;

using Microsoft.Extensions.Logging;

/// <summary>
/// Options for <see cref="LeaseProviderExtensions.extension(ILeaseProvider).TryHoldAsync"/>.
/// </summary>
public sealed record LeaseHoldOptions {

	/// <summary>
	/// How often the lease is renewed. Must be positive and shorter than the lease. Defaults to a third of it.
	/// </summary>
	public TimeSpan? RenewEvery { get; init; }

	/// <summary>The clock. Defaults to <see cref="TimeProvider.System"/>.</summary>
	public TimeProvider? TimeProvider { get; init; }

	/// <summary>Receives failed renewals, a lost lease and a failed release.</summary>
	public ILogger? Logger { get; init; }

}
