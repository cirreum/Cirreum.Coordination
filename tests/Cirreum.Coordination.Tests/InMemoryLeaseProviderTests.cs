namespace Cirreum.Coordination.Tests;

using Cirreum.Coordination;
using Microsoft.Extensions.Time.Testing;

public sealed class InMemoryLeaseProviderTests {

	private static readonly TimeSpan Minute = TimeSpan.FromMinutes(1);

	private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
	private readonly InMemoryLeaseProvider _leases;

	public InMemoryLeaseProviderTests() {
		this._leases = new InMemoryLeaseProvider(this._time);
	}

	[Fact]
	public async Task A_held_lease_cannot_be_taken() {
		(await this._leases.TryAcquireAsync("a", Minute)).Should().NotBeNull();
		(await this._leases.TryAcquireAsync("a", Minute)).Should().BeNull();
		(await this._leases.TryAcquireAsync("b", Minute)).Should().NotBeNull();
	}

	[Fact]
	public async Task Only_one_of_many_callers_takes_the_lease() {
		var taken = await Task.WhenAll(Enumerable.Range(0, 200)
			.Select(_ => Task.Run(async () => await this._leases.TryAcquireAsync("a", Minute))));

		taken.Count(lease => lease is not null).Should().Be(1);
	}

	[Fact]
	public async Task An_expired_lease_can_be_taken_and_its_holder_can_no_longer_affect_it() {
		var first = await this._leases.TryAcquireAsync("a", Minute);
		this._time.Advance(Minute);

		var second = await this._leases.TryAcquireAsync("a", Minute);
		second.Should().NotBeNull();
		(await this._leases.TryRenewAsync(first!, Minute)).Should().BeFalse();
		await this._leases.ReleaseAsync(first!);

		(await this._leases.TryAcquireAsync("a", Minute)).Should().BeNull();
		(await this._leases.TryRenewAsync(second!, Minute)).Should().BeTrue();
	}

	[Fact]
	public async Task An_expired_lease_cannot_be_renewed_even_when_nobody_took_it() {
		var lease = await this._leases.TryAcquireAsync("a", Minute);
		this._time.Advance(Minute);

		(await this._leases.TryRenewAsync(lease!, Minute)).Should().BeFalse();
	}

	[Fact]
	public async Task Renewing_counts_from_now() {
		var lease = await this._leases.TryAcquireAsync("a", Minute);
		this._time.Advance(TimeSpan.FromSeconds(50));
		(await this._leases.TryRenewAsync(lease!, Minute)).Should().BeTrue();
		this._time.Advance(TimeSpan.FromSeconds(59));

		(await this._leases.TryAcquireAsync("a", Minute)).Should().BeNull();
		this._time.Advance(TimeSpan.FromSeconds(1));
		(await this._leases.TryAcquireAsync("a", Minute)).Should().NotBeNull();
	}

	[Fact]
	public async Task A_released_lease_can_be_taken_at_once() {
		var lease = await this._leases.TryAcquireAsync("a", Minute);
		await this._leases.ReleaseAsync(lease!);

		(await this._leases.TryAcquireAsync("a", Minute)).Should().NotBeNull();
	}

	[Fact]
	public async Task Fencing_numbers_rise_with_each_taking_and_across_a_restart() {
		var first = await this._leases.TryAcquireAsync("a", Minute);
		await this._leases.ReleaseAsync(first!);
		var second = await this._leases.TryAcquireAsync("a", Minute);

		this._time.Advance(TimeSpan.FromSeconds(1));
		var afterRestart = await new InMemoryLeaseProvider(this._time).TryAcquireAsync("a", Minute);

		second!.FencingNumber.Should().BeGreaterThan(first!.FencingNumber);
		afterRestart!.FencingNumber.Should().BeGreaterThan(second.FencingNumber);
	}

	[Fact]
	public async Task Sweeping_expired_leases_keeps_the_live_ones() {
		await this._leases.TryAcquireAsync("live", TimeSpan.FromDays(1));
		for (var i = 0; i < 2500; i++) {
			await this._leases.TryAcquireAsync($"name-{i}", TimeSpan.FromMilliseconds(1));
			this._time.Advance(TimeSpan.FromMilliseconds(1));
		}

		(await this._leases.TryAcquireAsync("live", Minute)).Should().BeNull();
	}

	[Fact]
	public async Task A_cancelled_call_has_no_effect() {
		var cancelled = new CancellationToken(canceled: true);

		var act = async () => await this._leases.TryAcquireAsync("a", Minute, cancelled);

		await act.Should().ThrowAsync<OperationCanceledException>();
		(await this._leases.TryAcquireAsync("a", Minute)).Should().NotBeNull();
	}

	[Theory]
	[InlineData(0)]
	[InlineData(-1)]
	public async Task A_non_positive_duration_is_rejected(int milliseconds) {
		var act = async () => await this._leases.TryAcquireAsync("a", TimeSpan.FromMilliseconds(milliseconds));

		await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
	}

}
