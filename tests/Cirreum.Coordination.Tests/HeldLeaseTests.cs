namespace Cirreum.Coordination.Tests;

using Cirreum.Coordination;
using Microsoft.Extensions.Time.Testing;

public sealed class HeldLeaseTests {

	private static readonly TimeSpan Duration = TimeSpan.FromSeconds(60);
	private static readonly TimeSpan Interval = TimeSpan.FromSeconds(20);

	private readonly FakeTimeProvider _time = new(DateTimeOffset.UtcNow);
	private readonly ScriptedLeases _leases;

	public HeldLeaseTests() {
		this._leases = new ScriptedLeases(new InMemoryLeaseProvider(this._time));
	}

	// The real in-memory provider, with renewals and releases that a test can make fail.
	private sealed class ScriptedLeases(ILeaseProvider inner) : ILeaseProvider {

		public Func<Task>? OnAcquired { get; set; }
		public Func<Task>? BeforeRenew { get; set; }
		public Exception? ReleaseError { get; set; }
		public int Renewals { get; private set; }
		public int Releases { get; private set; }
		public CancellationToken ReleaseToken { get; private set; }

		public async ValueTask<Lease?> TryAcquireAsync(string name, TimeSpan duration, CancellationToken cancellationToken = default) {
			var lease = await inner.TryAcquireAsync(name, duration, cancellationToken);
			if (this.OnAcquired is not null) {
				await this.OnAcquired();
			}
			return lease;
		}

		public async ValueTask<bool> TryRenewAsync(Lease lease, TimeSpan duration, CancellationToken cancellationToken = default) {
			this.Renewals++;
			if (this.BeforeRenew is not null) {
				await this.BeforeRenew();
			}
			return await inner.TryRenewAsync(lease, duration, cancellationToken);
		}

		public ValueTask ReleaseAsync(Lease lease, CancellationToken cancellationToken = default) {
			this.Releases++;
			this.ReleaseToken = cancellationToken;
			return this.ReleaseError is null ? inner.ReleaseAsync(lease, cancellationToken) : throw this.ReleaseError;
		}

	}

	private ValueTask<HeldLease?> HoldAsync(CancellationToken cancellationToken = default) =>
		this._leases.TryHoldAsync("a", Duration, new() { TimeProvider = this._time }, cancellationToken);

	// Advances one interval and waits for the renewal it starts, which may continue on another thread.
	private async Task AdvanceToRenewalAsync() {
		var before = this._leases.Renewals;
		this._time.Advance(Interval);
		await EventuallyAsync(() => this._leases.Renewals > before);
		await Task.Delay(20);
	}

	private static async Task EventuallyAsync(Func<bool> condition) {
		using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(10));
		while (!condition()) {
			await Task.Delay(5, limit.Token);
		}
	}

	[Fact]
	public async Task Nothing_is_returned_when_another_holds_the_lease() {
		await using var held = await this.HoldAsync();

		(await this.HoldAsync()).Should().BeNull();
	}

	[Fact]
	public async Task The_lease_is_renewed_for_as_long_as_it_is_held() {
		await using var held = await this.HoldAsync();

		for (var i = 0; i < 6; i++) {
			await this.AdvanceToRenewalAsync();
		}

		held!.Lost.IsCancellationRequested.Should().BeFalse();
		(await this._leases.TryAcquireAsync("a", Duration)).Should().BeNull();
	}

	[Fact]
	public async Task Disposing_releases_the_lease_once_and_does_not_report_it_lost() {
		using var request = new CancellationTokenSource();
		var held = await this.HoldAsync(request.Token);
		await request.CancelAsync();

		await held!.DisposeAsync();
		await held.DisposeAsync();

		this._leases.Releases.Should().Be(1);
		this._leases.ReleaseToken.CanBeCanceled.Should().BeFalse();
		this._time.Advance(Duration * 2);
		held.Lost.IsCancellationRequested.Should().BeFalse();
		this._leases.Renewals.Should().Be(0);
		(await this._leases.TryAcquireAsync("a", Duration)).Should().NotBeNull();
	}

	[Fact]
	public async Task One_failed_renewal_does_not_lose_the_lease() {
		await using var held = await this.HoldAsync();
		this._leases.BeforeRenew = () => throw new TimeoutException();
		await this.AdvanceToRenewalAsync();
		this._leases.BeforeRenew = null;
		await this.AdvanceToRenewalAsync();
		await this.AdvanceToRenewalAsync();

		held!.Lost.IsCancellationRequested.Should().BeFalse();
	}

	[Fact]
	public async Task The_lease_is_lost_when_its_time_runs_out_with_no_successful_renewal() {
		await using var held = await this.HoldAsync();
		this._leases.BeforeRenew = () => throw new TimeoutException();
		await this.AdvanceToRenewalAsync();
		await this.AdvanceToRenewalAsync();
		held!.Lost.IsCancellationRequested.Should().BeFalse();

		this._time.Advance(Interval);

		held.Lost.IsCancellationRequested.Should().BeTrue();
	}

	[Fact]
	public async Task The_lease_is_lost_on_time_while_a_renewal_hangs() {
		var never = new TaskCompletionSource();
		await using var held = await this.HoldAsync();
		this._leases.BeforeRenew = () => never.Task;
		await this.AdvanceToRenewalAsync();

		this._time.Advance(Interval * 2);

		held!.Lost.IsCancellationRequested.Should().BeTrue();
		never.SetResult();
	}

	[Fact]
	public async Task The_lease_is_lost_at_once_when_the_provider_no_longer_holds_it() {
		await using var held = await this.HoldAsync();
		await this._leases.ReleaseAsync(held!.Lease);

		await this.AdvanceToRenewalAsync();

		await EventuallyAsync(() => held.Lost.IsCancellationRequested);
	}

	[Fact]
	public async Task The_time_of_a_slow_reply_counts_against_the_lease() {
		this._leases.OnAcquired = () => {
			this._time.Advance(TimeSpan.FromSeconds(50));
			return Task.CompletedTask;
		};
		await using var held = await this.HoldAsync();
		held!.Lost.IsCancellationRequested.Should().BeFalse();

		this._time.Advance(TimeSpan.FromSeconds(10));

		held.Lost.IsCancellationRequested.Should().BeTrue();
	}

	[Fact]
	public async Task A_failed_release_or_lost_callback_does_not_fail_the_disposal() {
		var held = await this.HoldAsync();
		held!.Lost.Register(() => throw new InvalidOperationException("callback"));
		await this._leases.ReleaseAsync(held.Lease);
		await this.AdvanceToRenewalAsync();
		this._leases.ReleaseError = new TimeoutException();

		var act = async () => await held.DisposeAsync();

		await act.Should().NotThrowAsync();
	}

	[Theory]
	[InlineData(0)]
	[InlineData(60)]
	public async Task A_renewal_interval_outside_the_lease_is_rejected_before_taking_it(int seconds) {
		var act = async () => await this._leases.TryHoldAsync("a", Duration, new() { RenewEvery = TimeSpan.FromSeconds(seconds) });

		await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
		(await this._leases.TryAcquireAsync("a", Duration)).Should().NotBeNull();
	}

	[Fact]
	public async Task A_duration_no_timer_can_hold_is_rejected_before_taking_it() {
		var act = async () => await this._leases.TryHoldAsync("a", TimeSpan.MaxValue);

		await act.Should().ThrowAsync<ArgumentOutOfRangeException>();
		(await this._leases.TryAcquireAsync("a", Duration)).Should().NotBeNull();
	}

}
