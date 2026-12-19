namespace Cirreum.Coordination.Tests;

using Cirreum.Coordination;
using Microsoft.Extensions.DependencyInjection;

/// <summary>
/// A component asks for the primitives it uses, and startup fails only when one of those has no backend.
/// </summary>
public sealed class CoordinationRequirementTests {

	private sealed class CustomReplayGuard : IReplayGuard {
		public ValueTask<bool> TryClaimAsync(string token, TimeSpan ttl, CancellationToken cancellationToken = default) => new(true);
	}

	private static Action Validating(IServiceCollection services) => () => CoordinationPostureValidator.Validate(services);

	[Fact]
	public void The_signal_broadcaster_alone_needs_no_backend() {
		var services = new ServiceCollection().AddSignalBroadcaster();

		Validating(services).Should().NotThrow();
		using var provider = services.BuildServiceProvider();
		provider.GetRequiredService<ISignalBroadcaster>().Should().BeOfType<InMemorySignalBroadcaster>();
		provider.GetService<IReplayGuard>().Should().BeNull();
		provider.GetService<IRequestThrottle>().Should().BeNull();
	}

	[Fact]
	public void A_required_replay_guard_without_a_backend_is_named_in_the_error() {
		Validating(new ServiceCollection().RequireReplayGuard())
			.Should().Throw<InvalidOperationException>().WithMessage("*IReplayGuard*").Which.Message.Should().NotContain("IRequestThrottle");
	}

	[Fact]
	public void A_required_throttle_without_a_backend_is_named_in_the_error() {
		Validating(new ServiceCollection().RequireRequestThrottle())
			.Should().Throw<InvalidOperationException>().WithMessage("*IRequestThrottle*").Which.Message.Should().NotContain("IReplayGuard");
	}

	[Fact]
	public void A_required_lease_without_a_backend_is_named_in_the_error() {
		Validating(new ServiceCollection().RequireLeases())
			.Should().Throw<InvalidOperationException>().WithMessage("*ILeaseProvider*");
	}

	[Fact]
	public async Task A_required_lease_without_a_backend_refuses_every_call() {
		using var provider = new ServiceCollection().RequireLeases().BuildServiceProvider();
		var leases = provider.GetRequiredService<ILeaseProvider>();

		var act = async () => await leases.TryHoldAsync("name", TimeSpan.FromMinutes(1));

		await act.Should().ThrowAsync<InvalidOperationException>().WithMessage("*ILeaseProvider*");
	}

	[Fact]
	public void Asking_for_coordination_does_not_ask_for_leases() {
		new ServiceCollection().AddCoordination().Should().NotContain(d => d.ServiceType == typeof(ILeaseProvider));
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void A_backend_that_offers_only_a_replay_guard_satisfies_that_requirement(bool backendFirst) {
		var services = new ServiceCollection();
		if (backendFirst) {
			services.AddSingleton<IReplayGuard, CustomReplayGuard>().RequireReplayGuard();
		} else {
			services.RequireReplayGuard().AddSingleton<IReplayGuard, CustomReplayGuard>();
		}

		Validating(services).Should().NotThrow();
		using var provider = services.BuildServiceProvider();
		provider.GetRequiredService<IReplayGuard>().Should().BeOfType<CustomReplayGuard>();
	}

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public void A_chosen_backend_satisfies_every_requirement_in_either_order(bool backendFirst) {
		var services = new ServiceCollection();
		if (backendFirst) {
			services.AddCoordination(c => c.UseInMemory());
		}
		services.RequireReplayGuard().RequireRequestThrottle().RequireLeases().AddSignalBroadcaster();
		if (!backendFirst) {
			services.AddCoordination(c => c.UseInMemory());
		}

		Validating(services).Should().NotThrow();
		services.Should().HaveCount(4);
	}

	[Fact]
	public void A_keyed_backend_does_not_satisfy_the_requirement() {
		var services = new ServiceCollection().RequireReplayGuard();
		services.AddKeyedSingleton<IReplayGuard, CustomReplayGuard>("key");

		Validating(services).Should().Throw<InvalidOperationException>();
	}

}
