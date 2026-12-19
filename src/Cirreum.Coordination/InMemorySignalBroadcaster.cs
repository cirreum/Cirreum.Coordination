namespace Cirreum.Coordination;

using System.Collections.Concurrent;
using System.Collections.Immutable;
using Microsoft.Extensions.Logging;

/// <summary>
/// Single-instance in-memory <see cref="ISignalBroadcaster"/>. A genuine, correct in-process publish/subscribe
/// bus — <see cref="PublishAsync"/> invokes every handler currently subscribed to the channel, in-process,
/// awaited in registration order. A handler that fails is logged and
/// does not affect the others or the publisher. The built-in default backend; correct for single-instance
/// deployments and for signals that only ever need to reach subscribers within the same process. For multi-instance
/// deployments register a distributed adapter (e.g. Redis), since a per-process subscriber list does not
/// reach subscribers in other instances.
/// </summary>
internal sealed partial class InMemorySignalBroadcaster(
	ILogger<InMemorySignalBroadcaster>? logger = null
) : ISignalBroadcaster {

	private readonly ConcurrentDictionary<string, ImmutableArray<Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask>>> _subscribers =
		new(StringComparer.Ordinal);

	/// <inheritdoc />
	public async ValueTask PublishAsync(string channel, ReadOnlyMemory<byte> payload, CancellationToken cancellationToken = default) {
		ArgumentException.ThrowIfNullOrWhiteSpace(channel);
		cancellationToken.ThrowIfCancellationRequested();

		if (!this._subscribers.TryGetValue(channel, out var handlers)) {
			return;
		}

		foreach (var handler in handlers) {
			try {
				await handler(payload, CancellationToken.None).ConfigureAwait(false);
			} catch (Exception e) {
				// A failing handler is isolated: the other handlers still run and the publisher is not affected.
				if (logger is not null) {
					LogHandlerFailed(logger, e, channel);
				}
			}
		}
	}

	/// <inheritdoc />
	/// <remarks>There is no connection to lose, so <paramref name="onReconnected"/> is never called.</remarks>
	public ValueTask SubscribeAsync(
		string channel,
		Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> handler,
		Func<CancellationToken, ValueTask>? onReconnected,
		CancellationToken cancellationToken = default) {

		ArgumentException.ThrowIfNullOrWhiteSpace(channel);
		ArgumentNullException.ThrowIfNull(handler);
		cancellationToken.ThrowIfCancellationRequested();

		this._subscribers.AddOrUpdate(
			channel,
			[handler],
			(_, existing) => existing.Add(handler));

		return ValueTask.CompletedTask;
	}

	[LoggerMessage(EventId = 1, Level = LogLevel.Error, Message = "A handler for signals on channel '{Channel}' failed.")]
	private static partial void LogHandlerFailed(ILogger logger, Exception exception, string channel);

}
