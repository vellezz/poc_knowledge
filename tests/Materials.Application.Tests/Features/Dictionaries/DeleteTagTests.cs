using Materials.Application.Features.Dictionaries;
using Materials.Application.Tests.Fakes;
using Materials.Domain.Common;
using Materials.Domain.Tags;

namespace Materials.Application.Tests.Features.Dictionaries;

public class DeleteTagTests
{
    private readonly PipelineHarness _app = new();
    private readonly Tag _tag = Tag.Create(DictionaryCode.FromTrusted("sen"), LanguageCode.FromTrusted("pl"), "Sen");

    public DeleteTagTests()
    {
        _app.Tags.Add(_tag);
        _app.User.Scopes.Add(MaterialsScopes.DictionariesWrite);
    }

    [Fact]
    public async Task A_tag_in_use_is_409_and_stays()
    {
        _app.Tags.UsedByLiveContent.Add(_tag);

        var result = await _app.SendAsync(new DeleteTag("sen", "pl"));

        result.Failure!.Code.Should().Be("in_use");
        _app.Tags.Items.Should().Contain(_tag);
    }

    [Fact]
    public async Task An_unused_tag_is_removed_and_an_unknown_one_is_404()
    {
        (await _app.SendAsync(new DeleteTag("sen", "pl"))).IsSuccess.Should().BeTrue();
        _app.Tags.Items.Should().BeEmpty();

        (await _app.SendAsync(new DeleteTag("sen", "pl"))).Failure!.Code.Should().Be("not_found");
    }

    [Fact]
    public async Task Upserting_in_an_unknown_language_is_422_on_the_language_field()
    {
        var result = await _app.SendAsync(new UpsertTag("noc", "xx", new TagInput("Noc")));

        result.Failure!.Errors.Should().ContainSingle(e => e.Field == "language" && e.Code == "unknown_language");
    }

    [Fact]
    public async Task Upserting_creates_then_renames()
    {
        (await _app.SendAsync(new UpsertTag("noc", "pl", new TagInput("Noc")))).Value.Created.Should().BeTrue();
        var renamed = await _app.SendAsync(new UpsertTag("noc", "pl", new TagInput("Nocka")));

        renamed.Value.Should().BeEquivalentTo(new { Created = false, Value = new TagDto("noc", "pl", "Nocka") });
    }
}
