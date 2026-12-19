namespace Media.Domain.Tests;

public sealed class MediaContentTypeTests
{
    [Theory]
    [InlineData("image/png", "image/png", MediaKind.Image)]
    [InlineData("image/PNG; x=y", "image/png", MediaKind.Image)]
    [InlineData(" Image/Jpeg ", "image/jpeg", MediaKind.Image)]
    [InlineData("image/svg+xml", "image/svg+xml", MediaKind.Image)]
    [InlineData("audio/mpeg", "audio/mpeg", MediaKind.Audio)]
    [InlineData("audio/wav", "audio/wav", MediaKind.Audio)]
    [InlineData("video/mp4", "video/mp4", MediaKind.Video)]
    [InlineData("video/quicktime", "video/quicktime", MediaKind.Video)]
    [InlineData("video/webm", "video/webm", MediaKind.Video)]
    [InlineData("application/pdf", "application/pdf", MediaKind.Attachment)]
    [InlineData("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "application/vnd.openxmlformats-officedocument.wordprocessingml.document", MediaKind.Attachment)]
    public void An_allowed_type_is_normalised_and_gives_its_kind(string declared, string value, MediaKind kind)
    {
        var type = MediaContentType.Create(declared).Ok();

        type.Value.Should().Be(value);
        type.Kind.Should().Be(kind);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("text/html")]
    [InlineData("video/x-msvideo")]
    [InlineData("application/octet-stream")]
    public void Another_type_is_unsupported(string? declared)
    {
        var failure = MediaContentType.Create(declared).Failed();

        failure.Code.Should().Be(MediaErrorCodes.UnsupportedMediaType);
        failure.Kind.Should().Be(FailureKind.Validation);
    }
}
