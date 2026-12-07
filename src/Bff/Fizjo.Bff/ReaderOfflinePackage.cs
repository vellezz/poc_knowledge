using Fizjo.Bff.Clients.Materials;
using Fizjo.Bff.Clients.Media;

namespace Fizjo.Bff;

// The package of the materials service with the download addresses of all its files; the addresses expire, so it is never cached.
public sealed record ReaderOfflinePackage(ReadingContentDetail Content, ICollection<string> MediaCodes, long SizeBytes, ResolveResult Media);
