using Materials.Domain.Library.CatalogView;
using static Materials.Domain.Tests.Library.ActivitySamples;

namespace Materials.Domain.Tests.Library.CatalogView;

public class CatalogFactRuleTests
{
    [Fact]
    public void A_version_serves_its_experiences_compared_exactly()
    {
        var version = Version(experiences: ["mental", "sleep"]);

        version.Serves("sleep").Should().BeTrue();
        version.Serves("Sleep").Should().BeFalse("kody porównywane dokładnie");
        version.Serves("fizjo").Should().BeFalse();
    }

    [Fact]
    public void A_course_version_knows_its_lessons_and_the_contents_they_teach()
    {
        var course = Course(ContentId);

        course.Serves("mental").Should().BeTrue();
        course.Serves("sleep").Should().BeFalse();
        course.HasLesson(course.Lessons[0].LessonId).Should().BeTrue();
        course.HasLesson(Guid.NewGuid()).Should().BeFalse();
        course.Teaches(ContentId).Should().BeTrue();
        course.Teaches(Guid.NewGuid()).Should().BeFalse();
    }

    [Fact]
    public void A_content_serves_the_experiences_of_its_available_versions()
    {
        var content = new ContentFacts(ContentId, ["mental"]);
        content.Serves("mental").Should().BeTrue();
        content.Serves("sleep").Should().BeFalse();
    }
}
