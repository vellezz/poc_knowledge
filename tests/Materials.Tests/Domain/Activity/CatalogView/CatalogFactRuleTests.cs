using Materials.Activity.Domain.CatalogView;
using Materials.Activity.Domain.ClientEvents;
using static Materials.Tests.Domain.Activity.ActivitySamples;

namespace Materials.Tests.Domain.Activity.CatalogView;

public class CatalogFactRuleTests
{
    [Fact]
    public void A_version_admits_events_of_its_content_in_one_of_its_experiences()
    {
        var version = Version(experiences: ["mental", "sleep"]);

        version.Refuses(ContentId, "sleep").Should().BeNull();
        version.Refuses(Guid.NewGuid(), "sleep").Should().Be(IgnoreReason.InvalidValue, "wersja innego materiału");
        version.Refuses(ContentId, "Sleep").Should().Be(IgnoreReason.NotInExperience, "kody porównywane dokładnie");
    }

    [Fact]
    public void A_course_version_admits_enrolment_into_its_own_course_only()
    {
        var courseId = Guid.NewGuid();
        var course = new CourseFacts(courseId, Guid.NewGuid(), "pl", [new LessonFact(Guid.NewGuid(), ContentId)], ["mental"]);

        course.Refuses(courseId, "mental").Should().BeNull();
        course.Refuses(Guid.NewGuid(), "mental").Should().Be(IgnoreReason.UnknownCourse);
        course.Refuses(courseId, "sleep").Should().Be(IgnoreReason.NotInExperience);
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
