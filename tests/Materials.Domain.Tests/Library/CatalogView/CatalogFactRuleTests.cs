using Materials.Domain.Library.CatalogView;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.CatalogView;

public class CatalogFactRuleTests
{
    [Fact]
    public void A_version_serves_its_experiences()
    {
        var version = Version(experiences: ["mental", "sleep"]);

        version.Serves(Exp("sleep")).Should().BeTrue();
        version.Serves(Exp("fizjo")).Should().BeFalse();
    }

    [Fact]
    public void A_course_version_knows_its_lessons_and_the_contents_they_teach()
    {
        var course = Course(ContentId);

        course.Serves(Exp("mental")).Should().BeTrue();
        course.Serves(Exp("sleep")).Should().BeFalse();
        course.HasLesson(course.Lessons[0].LessonId).Should().BeTrue();
        course.HasLesson(Guid.NewGuid()).Should().BeFalse();
        course.Teaches(ContentId).Should().BeTrue();
        course.Teaches(Guid.NewGuid()).Should().BeFalse();
    }

    [Fact]
    public void A_content_serves_the_experiences_of_its_available_versions()
    {
        var content = new ContentFacts(ContentId, [Exp("mental")]);
        content.Serves(Exp("mental")).Should().BeTrue();
        content.Serves(Exp("sleep")).Should().BeFalse();
    }
}
