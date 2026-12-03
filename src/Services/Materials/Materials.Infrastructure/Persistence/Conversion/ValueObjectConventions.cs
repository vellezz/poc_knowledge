using Materials.Domain.BuildingBlocks;
using Materials.Domain.Codes;
using Materials.Domain.Common;
using Materials.Domain.Contents;
using Materials.Domain.ContentVersions;
using Materials.Domain.Courses;
using Materials.Domain.CourseVersions;
using Materials.Domain.Experiences;
using Materials.Domain.Languages;
using Materials.Domain.Library.Checklists;
using Materials.Domain.Library.ClientEvents;
using Materials.Domain.Library.Common;
using Materials.Domain.Library.Enrollments;
using Materials.Domain.Library.Favorites;
using Materials.Domain.Library.Learners;
using Materials.Domain.Library.Progress;
using Materials.Domain.Library.Quizzes;
using Materials.Domain.Library.Ratings;
using Materials.Domain.Persons;
using Materials.Domain.Tags;
using Materials.Domain.Terms;
using Microsoft.EntityFrameworkCore;

namespace Materials.Infrastructure.Persistence.Conversion;

internal static class ValueObjectConventions
{
    public static void Apply(ModelConfigurationBuilder builder)
    {
        Id<ContentId>(builder);
        Id<ContentVersionId>(builder);
        Id<CourseId>(builder);
        Id<CourseVersionId>(builder);
        Id<CourseModuleId>(builder);
        Id<LessonId>(builder);
        Id<TagId>(builder);
        Id<PersonId>(builder);
        Id<TermId>(builder);
        Id<ExperienceId>(builder);
        Id<LanguageId>(builder);
        Id<ProcessedClientEventId>(builder);
        Id<FavoriteId>(builder);
        Id<ContentRatingId>(builder);
        Id<ChecklistStateId>(builder);
        Id<QuizCompletionId>(builder);
        Id<EnrollmentId>(builder);
        Id<LearnerId>(builder);
        Id<ContentProgressId>(builder);

        builder.Properties<ExperienceCode>().HaveConversion<ExperienceCodeConverter>();
        builder.Properties<LanguageCode>().HaveConversion<LanguageCodeConverter>();
        builder.Properties<DictionaryCode>().HaveConversion<DictionaryCodeConverter>();
        builder.Properties<Slug>().HaveConversion<SlugConverter>();
        builder.Properties<VersionNo>().HaveConversion<VersionNoConverter>();
        builder.Properties<Collation>().HaveConversion<CollationConverter>();
        builder.Properties<UserId>().HaveConversion<UserIdConverter>();
    }

    private static void Id<TId>(ModelConfigurationBuilder builder)
        where TId : struct, IStronglyTypedId<TId>
        => builder.Properties<TId>().HaveConversion<StronglyTypedIdConverter<TId>>();
}
