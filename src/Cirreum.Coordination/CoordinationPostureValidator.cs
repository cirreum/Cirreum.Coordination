namespace Cirreum.Coordination;

using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// Boot-time validator that fails fast when a component required a primitive (via
/// <see cref="CoordinationServiceCollectionExtensions.RequireReplayGuard"/>,
/// <see cref="CoordinationServiceCollectionExtensions.RequireRequestThrottle"/>,
/// <see cref="CoordinationServiceCollectionExtensions.RequireLeases"/> or
/// <see cref="CoordinationServiceCollectionExtensions.AddCoordination(IServiceCollection)"/>) but the
/// application never chose a backend for it — i.e. a fail-closed sentinel is still registered. Host composers call
/// <see cref="Validate(IServiceCollection)"/> once after all registrations have run (e.g. the authentication
/// umbrella invokes it at the end of its composition), turning a silent mis-configuration into a clear
/// startup error instead of a runtime failure on the first coordinated request.
/// </summary>
public static class CoordinationPostureValidator {

	/// <summary>
	/// Throws <see cref="InvalidOperationException"/> if a required primitive would still resolve to its
	/// fail-closed sentinel (it was required but no backend provides it), then runs every
	/// backend-contributed <see cref="ICoordinationPostureCheck"/> and throws on the first failure.
	/// Order-independent: call it once after the composition callback has run, so it sees every
	/// contribution.
	/// </summary>
	/// <param name="services">The fully-composed service collection.</param>
	public static void Validate(IServiceCollection services) {
		ArgumentNullException.ThrowIfNull(services);

		if (ResolvesTo(services, typeof(IReplayGuard), typeof(RequiresBackendReplayGuard))) {
			throw NoBackendError(nameof(IReplayGuard));
		}

		if (ResolvesTo(services, typeof(IRequestThrottle), typeof(RequiresBackendRequestThrottle))) {
			throw NoBackendError(nameof(IRequestThrottle));
		}

		if (ResolvesTo(services, typeof(ILeaseProvider), typeof(RequiresBackendLeaseProvider))) {
			throw NoBackendError(nameof(ILeaseProvider));
		}

		// Backend-contributed checks. No provider exists yet, so only instance registrations
		// are discoverable — the ICoordinationPostureCheck contract requires exactly that.
		foreach (var descriptor in services) {
			if (descriptor.ServiceType == typeof(ICoordinationPostureCheck)
				&& !descriptor.IsKeyedService
				&& descriptor.ImplementationInstance is ICoordinationPostureCheck check) {
				var error = check.Check(services);
				if (error is not null) {
					throw new InvalidOperationException(error);
				}
			}
		}
	}

	// The container resolves the last registration of a service type.
	private static bool ResolvesTo(IServiceCollection services, Type serviceType, Type implementationType) =>
		services.LastOrDefault(d => d.ServiceType == serviceType && !d.IsKeyedService)?.ImplementationType == implementationType;

	/// <summary>The shared "no backend chosen" error, used by both the validator and the sentinels.</summary>
	internal static InvalidOperationException NoBackendError(string primitive) =>
		new($"A component requires {primitive}, but no coordination backend was chosen to provide it. Call services.AddCoordination(c => c.UseInMemory()) for " +
			"single-node / development, or c => c.UseRedis() (reference Cirreum.Coordination.Redis) for " +
			"distributed, multi-instance deployments.");

}
