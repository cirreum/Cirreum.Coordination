namespace Cirreum.Coordination.Tests;

using Cirreum.Coordination;

/// <summary>
/// The in-memory backend behaves as a distributed one does when a handler fails or a caller cancels.
/// </summary>
public sealed class InMemoryParityTests {

	private static readonly CancellationToken Cancelled = new(canceled: true);

	[Theory]
	[InlineData(true)]
	[InlineData(false)]
	public async Task A_failing_handler_reaches_neither_the_publisher_nor_the_other_handlers(bool synchronously) {
		var broadcaster = new InMemorySignalBroadcaster();
		var received = false;
		await broadcaster.SubscribeAsync("channel", (_, _) => synchronously
			? throw new InvalidOperationException("handler")
			: ValueTask.FromException(new InvalidOperationException("handler")));
		await broadcaster.SubscribeAsync("channel", (_, _) => { received = true; return ValueTask.CompletedTask; });

		var act = async () => await broadcaster.PublishAsync("channel", default);

		await act.Should().NotThrowAsync();
		received.Should().BeTrue();
	}

	[Fact]
	public async Task A_handler_is_not_cancelled_by_the_publisher() {
		var broadcaster = new InMemorySignalBroadcaster();
		using var publisher = new CancellationTokenSource();
		var handlerToken = publisher.Token;
		await broadcaster.SubscribeAsync("channel", (_, token) => {
			publisher.Cancel();
			handlerToken = token;
			return ValueTask.CompletedTask;
		});

		await broadcaster.PublishAsync("channel", default, publisher.Token);

		handlerToken.IsCancellationRequested.Should().BeFalse();
	}

	[Fact]
	public async Task A_cancelled_publish_or_subscribe_has_no_effect() {
		var broadcaster = new InMemorySignalBroadcaster();
		var received = 0;
		ValueTask Handler(ReadOnlyMemory<byte> payload, CancellationToken token) { received++; return ValueTask.CompletedTask; }

		var subscribe = async () => await broadcaster.SubscribeAsync("channel", Handler, Cancelled);
		await subscribe.Should().ThrowAsync<OperationCanceledException>();
		await broadcaster.PublishAsync("channel", default);
		await broadcaster.SubscribeAsync("channel", Handler);
		var publish = async () => await broadcaster.PublishAsync("channel", default, Cancelled);
		await publish.Should().ThrowAsync<OperationCanceledException>();

		received.Should().Be(0);
	}

	[Fact]
	public async Task A_cancelled_claim_does_not_use_up_the_token() {
		var guard = new InMemoryReplayGuard();

		var act = async () => await guard.TryClaimAsync("token", TimeSpan.FromMinutes(1), Cancelled);

		await act.Should().ThrowAsync<OperationCanceledException>();
		(await guard.TryClaimAsync("token", TimeSpan.FromMinutes(1))).Should().BeTrue();
	}

	[Fact]
	public async Task A_cancelled_hit_is_not_counted() {
		var throttle = new InMemoryRequestThrottle();

		var act = async () => await throttle.RecordAsync("key", TimeSpan.FromMinutes(1), 5, Cancelled);

		await act.Should().ThrowAsync<OperationCanceledException>();
		(await throttle.RecordAsync("key", TimeSpan.FromMinutes(1), 5)).Count.Should().Be(1);
	}

}
