namespace Cirreum.Coordination.Tests;

using Cirreum.Coordination;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

public sealed class SignalHandlerFailureTests {

	private sealed class RecordingLogger : ILogger<InMemorySignalBroadcaster> {
		public List<(LogLevel Level, string Message, Exception? Exception)> Entries { get; } = [];
		public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
		public bool IsEnabled(LogLevel logLevel) => true;
		public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
			this.Entries.Add((logLevel, formatter(state, exception), exception));
	}

	[Fact]
	public async Task A_failing_handler_is_logged_with_its_channel() {
		var logger = new RecordingLogger();
		using var provider = new ServiceCollection()
			.AddSingleton<ILogger<InMemorySignalBroadcaster>>(logger)
			.AddSignalBroadcaster()
			.BuildServiceProvider();
		var broadcaster = provider.GetRequiredService<ISignalBroadcaster>();
		var failure = new InvalidOperationException("handler");
		await broadcaster.SubscribeAsync("orders", (_, _) => throw failure);

		await broadcaster.PublishAsync("orders", default);

		var entry = logger.Entries.Should().ContainSingle().Subject;
		entry.Level.Should().Be(LogLevel.Error);
		entry.Message.Should().Contain("orders");
		entry.Exception.Should().BeSameAs(failure);
	}

	[Fact]
	public async Task The_in_memory_backend_never_reports_a_reconnection() {
		var broadcaster = new InMemorySignalBroadcaster();
		var received = 0;
		var reconnected = 0;
		await broadcaster.SubscribeAsync(
			"channel",
			(_, _) => { received++; return ValueTask.CompletedTask; },
			_ => { reconnected++; return ValueTask.CompletedTask; });

		await broadcaster.PublishAsync("channel", default);

		received.Should().Be(1);
		reconnected.Should().Be(0);
	}

}
