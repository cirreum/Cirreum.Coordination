namespace Cirreum.Coordination;

/// <summary>
/// Extensions for <see cref="ISignalBroadcaster"/>.
/// </summary>
public static class SignalBroadcasterExtensions {

	extension(ISignalBroadcaster broadcaster) {

		/// <summary>
		/// Registers <paramref name="handler"/> for every signal published to <paramref name="channel"/>, without
		/// being told when signals may have been missed.
		/// </summary>
		/// <param name="channel">The channel name.</param>
		/// <param name="handler">Invoked once per received signal.</param>
		/// <param name="cancellationToken">Cancellation token for the subscribe operation itself, not the
		/// subscription's lifetime.</param>
		public ValueTask SubscribeAsync(
			string channel,
			Func<ReadOnlyMemory<byte>, CancellationToken, ValueTask> handler,
			CancellationToken cancellationToken = default) {

			ArgumentNullException.ThrowIfNull(broadcaster);
			return broadcaster.SubscribeAsync(channel, handler, onReconnected: null, cancellationToken);
		}

	}

}
