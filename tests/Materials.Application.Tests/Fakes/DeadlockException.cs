namespace Materials.Application.Tests.Fakes;

/// <summary>Ofiara zakleszczenia — nie jest przegraną współbieżności potoku, host odpowiada „ponów później”.</summary>
internal sealed class DeadlockException : Exception;
