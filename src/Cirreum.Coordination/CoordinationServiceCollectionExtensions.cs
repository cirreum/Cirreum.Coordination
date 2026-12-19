namespace Cirreum.Coordination;

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

/// <summary>
/// <see cref="IServiceCollection"/> extensions for registering the coordination backend
/// (<see cref="IReplayGuard"/> + <see cref="IRequestThrottle"/> + <see cref="ISignalBroadcaster"/> +
/// <see cref="ILeaseProvider"/>). All are idempotent and safe to call from anywhere, any number of times — a consumer that
/// <em>needs</em> coordination calls the parameterless overload to pull a requirement, and the application
/// calls the configuring overload once to choose the backend. The order of those calls does not matter.
/// </summary>
public static class CoordinationServiceCollectionExtensions {

	/// <summary>
	/// Asks for the replay guard, the throttle and the signal broadcaster: the same as <see cref="RequireReplayGuard"/>,
	/// <see cref="RequireRequestThrottle"/> and <see cref="AddSignalBroadcaster"/> together. A component that uses
	/// only one of them calls that method instead, so the application need not choose a backend for the others.
	/// A component that uses leases also calls <see cref="RequireLeases"/>.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddCoordination(this IServiceCollection services) {
		ArgumentNullException.ThrowIfNull(services);
		return services
			.RequireReplayGuard()
			.RequireRequestThrottle()
			.AddSignalBroadcaster();
	}

	/// <summary>
	/// Declares that the caller needs <see cref="IReplayGuard"/>. Until a backend provides one, a fail-closed
	/// placeholder is registered that throws when used, and
	/// <see cref="CoordinationPostureValidator.Validate(IServiceCollection)"/> fails at startup.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection RequireReplayGuard(this IServiceCollection services) {
		ArgumentNullException.ThrowIfNull(services);
		services.TryAddSingleton<IReplayGuard, RequiresBackendReplayGuard>();
		return services;
	}

	/// <summary>
	/// Declares that the caller needs <see cref="IRequestThrottle"/>. Until a backend provides one, a fail-closed
	/// placeholder is registered that throws when used, and
	/// <see cref="CoordinationPostureValidator.Validate(IServiceCollection)"/> fails at startup.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection RequireRequestThrottle(this IServiceCollection services) {
		ArgumentNullException.ThrowIfNull(services);
		services.TryAddSingleton<IRequestThrottle, RequiresBackendRequestThrottle>();
		return services;
	}

	/// <summary>
	/// Declares that the caller needs <see cref="ILeaseProvider"/>. Until a backend provides one, a fail-closed
	/// placeholder is registered that throws when used, and
	/// <see cref="CoordinationPostureValidator.Validate(IServiceCollection)"/> fails at startup.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection RequireLeases(this IServiceCollection services) {
		ArgumentNullException.ThrowIfNull(services);
		services.TryAddSingleton<ILeaseProvider, RequiresBackendLeaseProvider>();
		return services;
	}

	/// <summary>
	/// Ensures an <see cref="ISignalBroadcaster"/> is registered. Without a chosen backend it delivers within the
	/// process only, which is safe, so it never fails at startup.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddSignalBroadcaster(this IServiceCollection services) {
		ArgumentNullException.ThrowIfNull(services);
		services.TryAddSingleton<ISignalBroadcaster, InMemorySignalBroadcaster>();
		return services;
	}

	/// <summary>
	/// Ensures the coordination machinery is present and selects the backend via <paramref name="configure"/>
	/// (e.g. <c>c =&gt; c.UseInMemory()</c> for single-node/development, or <c>c =&gt; c.UseRedis()</c> with the
	/// <c>Cirreum.Coordination.Redis</c> package referenced). The chosen backend <em>replaces</em> the
	/// fail-closed sentinel, so the last call wins regardless of registration order.
	/// </summary>
	/// <param name="services">The service collection.</param>
	/// <param name="configure">Selects the coordination backend.</param>
	/// <returns>The same <paramref name="services"/> for chaining.</returns>
	public static IServiceCollection AddCoordination(this IServiceCollection services, Action<CoordinationBuilder> configure) {
		ArgumentNullException.ThrowIfNull(services);
		ArgumentNullException.ThrowIfNull(configure);
		services.AddCoordination();
		configure(new CoordinationBuilder(services));
		return services;
	}

}
