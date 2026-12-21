namespace Materials.Infrastructure.Migrations;

/// <summary>The statements that give the versions a full-text index; safe to run again.</summary>
public static class FullTextIndex
{
    public const string Create = """
        IF CAST(FULLTEXTSERVICEPROPERTY('IsFullTextInstalled') AS int) = 1
        BEGIN
            IF NOT EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = 'FTC_materials')
                EXEC('CREATE FULLTEXT CATALOG FTC_materials WITH ACCENT_SENSITIVITY = OFF');
            -- A catalogue made before that tells "kregoslup" from "kręgosłup"; rebuilding it reads every version again.
            IF CAST(FULLTEXTCATALOGPROPERTY('FTC_materials', 'AccentSensitivity') AS int) = 1
                EXEC('ALTER FULLTEXT CATALOG FTC_materials REBUILD WITH ACCENT_SENSITIVITY = OFF');
            IF NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('materials.covex_content_version'))
                EXEC('CREATE FULLTEXT INDEX ON materials.covex_content_version (covex_title LANGUAGE 0, covex_summary LANGUAGE 0, covex_body_markdown LANGUAGE 0) KEY INDEX PK_covex_content_version ON FTC_materials WITH (CHANGE_TRACKING AUTO, STOPLIST = OFF)');
            IF NOT EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('materials.cuvex_course_version'))
                EXEC('CREATE FULLTEXT INDEX ON materials.cuvex_course_version (cuvex_title LANGUAGE 0, cuvex_summary LANGUAGE 0, cuvex_body_markdown LANGUAGE 0) KEY INDEX PK_cuvex_course_version ON FTC_materials WITH (CHANGE_TRACKING AUTO, STOPLIST = OFF)');
        END
        """;

    public const string Drop = """
        IF EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('materials.covex_content_version'))
            EXEC('DROP FULLTEXT INDEX ON materials.covex_content_version');
        IF EXISTS (SELECT 1 FROM sys.fulltext_indexes WHERE object_id = OBJECT_ID('materials.cuvex_course_version'))
            EXEC('DROP FULLTEXT INDEX ON materials.cuvex_course_version');
        IF EXISTS (SELECT 1 FROM sys.fulltext_catalogs WHERE name = 'FTC_materials')
            EXEC('DROP FULLTEXT CATALOG FTC_materials');
        """;
}
