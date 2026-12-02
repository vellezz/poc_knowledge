using MassTransit;
using Materials.Contracts;
using Materials.Infrastructure.Messaging;

namespace Materials.ArchitectureTests;

/// <summary>
/// Nazwy, z którymi wiążą się inne serwisy (docs/contracts/events.md), zapisane literałami: exchange kontraktu i URN typu
/// w kopercie. Exchange wylicza nasz formater z nazwy typu; URN — MassTransit z przestrzeni nazw i nazwy typu, więc
/// przestrzeń nazw i nazwy typów są zamrożone jako część kontraktu. Zmiana nazwy albo przeniesienie typu łamie ten test.
/// </summary>
public class ContractTopologyTests
{
    public static TheoryData<string, string, string> Contracts => new()
    {
        { "Materials.Contracts.ContentCompleted", "Materials.Contracts:ContentCompleted", "urn:message:Materials.Contracts:ContentCompleted" },
        { "Materials.Contracts.ContentOpened", "Materials.Contracts:ContentOpened", "urn:message:Materials.Contracts:ContentOpened" },
        { "Materials.Contracts.ContentPublished", "Materials.Contracts:ContentPublished", "urn:message:Materials.Contracts:ContentPublished" },
        { "Materials.Contracts.ContentRated", "Materials.Contracts:ContentRated", "urn:message:Materials.Contracts:ContentRated" },
        { "Materials.Contracts.ContentWithdrawn", "Materials.Contracts:ContentWithdrawn", "urn:message:Materials.Contracts:ContentWithdrawn" },
        { "Materials.Contracts.CourseCompleted", "Materials.Contracts:CourseCompleted", "urn:message:Materials.Contracts:CourseCompleted" },
        { "Materials.Contracts.CourseEnrolled", "Materials.Contracts:CourseEnrolled", "urn:message:Materials.Contracts:CourseEnrolled" },
        { "Materials.Contracts.CoursePublished", "Materials.Contracts:CoursePublished", "urn:message:Materials.Contracts:CoursePublished" },
        { "Materials.Contracts.CourseWithdrawn", "Materials.Contracts:CourseWithdrawn", "urn:message:Materials.Contracts:CourseWithdrawn" },
        { "Materials.Contracts.FavoriteAdded", "Materials.Contracts:FavoriteAdded", "urn:message:Materials.Contracts:FavoriteAdded" },
        { "Materials.Contracts.QuizCompleted", "Materials.Contracts:QuizCompleted", "urn:message:Materials.Contracts:QuizCompleted" },
    };

    private static Type[] ContractTypes => typeof(ContentPublished).Assembly.GetExportedTypes();

    [Fact]
    public void Every_contract_type_has_pinned_names()
        => ContractTypes.Select(t => t.FullName).Should()
            .BeEquivalentTo(Contracts.Select(row => row.Data.Item1), "nowy kontrakt dostaje tu swoje nazwy topologii");

    [Theory]
    [MemberData(nameof(Contracts))]
    public void A_contract_goes_to_its_pinned_exchange_with_its_pinned_message_urn(string type, string exchange, string urn)
    {
        var contract = ContractTypes.Single(t => t.FullName == type);
        var formatter = new ContractEntityNameFormatter(new NoFallback());

        var formatted = (string)typeof(ContractEntityNameFormatter).GetMethod(nameof(ContractEntityNameFormatter.FormatEntityName))!
            .MakeGenericMethod(contract).Invoke(formatter, null)!;

        formatted.Should().Be(exchange);
        MessagingTopology.ExchangeFor(contract).Should().Be(exchange);
        MessageUrn.ForTypeString(contract).Should().Be(urn);
    }

    private sealed class NoFallback : IEntityNameFormatter
    {
        public string FormatEntityName<T>() => throw new InvalidOperationException($"Kontrakt {typeof(T)} nie powinien trafić do formatera domyślnego.");
    }
}
