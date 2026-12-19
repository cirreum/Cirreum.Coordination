namespace Cirreum.Coordination;

/// <summary>
/// One taking of a named lease, as returned by <see cref="ILeaseProvider.TryAcquireAsync"/>.
/// </summary>
/// <param name="Name">The name of the lease.</param>
/// <param name="Token">Identifies this taking. Only its holder can renew or release the lease.</param>
/// <param name="FencingNumber">A number that is higher for each later taking of the same name. The numbers are not
/// consecutive. Storage that remembers the highest number it has seen can refuse a write from an earlier holder.</param>
public sealed record Lease(string Name, string Token, long FencingNumber);
