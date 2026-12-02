using Materials.Infrastructure.Persistence;
using Materials.Infrastructure.Persistence.Write;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.DependencyInjection;

namespace Materials.IntegrationTests;

/// <summary>Konwencja nazewnictwa bazy: weryfikator czyta model zapisu — właściciela schematu (bez połączenia z bazą).</summary>
public class NamingConventionTests
{
    private const string FakeConnection = "Server=localhost;Database=naming-test;Trusted_Connection=True;TrustServerCertificate=True";

    [Fact]
    public void Model_follows_the_naming_convention_with_table_prefixes_unique_across_the_service()
    {
        var violations = NamingConventionVerifier.Verify(WriteModel());

        violations.Should().BeEmpty();
    }

    [Fact]
    public void Write_model_is_not_empty()
        => WriteModel().GetEntityTypes().Should().NotBeEmpty();

    [Fact]
    public void MassTransit_outbox_and_inbox_tables_keep_the_library_names_in_the_service_schema()
        => WriteModel().GetEntityTypes().Where(NamingConventionVerifier.IsMassTransit)
            .Select(e => (e.GetSchema(), e.GetTableName()))
            .Should().BeEquivalentTo([("materials", "InboxState"), ("materials", "OutboxMessage"), ("materials", "OutboxState")]);

    [Fact]
    public void Verifier_reports_violations_for_a_model_with_default_ef_names()
    {
        using var db = new DefaultNamesContext();
        var model = db.GetService<IDesignTimeModel>().Model;

        var violations = NamingConventionVerifier.Verify(model);

        violations.Should().Contain(v => v.Contains("schemat nie jest nadany jawnie"));
        violations.Should().Contain(v => v.Contains("nazwa tabeli") && v.Contains("nie jest nadana jawnie"));
        violations.Should().Contain(v => v.Contains("nie pasuje do ^[a-z][a-z0-9]{4}_"));
    }

    [Fact]
    public void Verifier_reports_implicit_column_key_foreign_key_and_index_names()
    {
        using var db = new ImplicitNamesContext();
        var model = db.GetService<IDesignTimeModel>().Model;

        var violations = NamingConventionVerifier.Verify(model);

        violations.Should().Contain(v => v.Contains("nazwa kolumny") && v.Contains("nie jest nadana jawnie"));
        violations.Should().Contain(v => v.Contains("nazwa klucza głównego") && v.Contains("nie jest nadana jawnie"));
        violations.Should().Contain(v => v.Contains("nazwa klucza obcego") && v.Contains("nie jest nadana jawnie"));
        violations.Should().Contain(v => v.Contains("nazwa indeksu") && v.Contains("nie jest nadana jawnie"));
    }

    [Fact]
    public void Verifier_catches_explicit_but_wrong_names()
    {
        using var db = new WrongExplicitNamesContext();
        var model = db.GetService<IDesignTimeModel>().Model;

        var violations = NamingConventionVerifier.Verify(model);

        violations.Should().Contain(v => v.Contains("nie zaczyna się od prefiksu"));
        violations.Should().Contain(v => v.Contains("indeks 'name_idx'"));
        violations.Should().Contain(v => v.Contains("klucz obcy 'fk_parent'"));
    }

    [Fact]
    public void Strict_baseline_model_has_no_violations()
        => Violations(new Names()).Should().BeEmpty();

    [Fact]
    public void Verifier_requires_the_exact_foreign_key_constraint_name()
    {
        Violations(new Names { FkName = "FK_child_paren_idx" }).Should().Contain(v => v.Contains("klucz obcy"));
        Violations(new Names { FkName = "FK_child_paren_id_owner" }).Should().BeEmpty();
    }

    [Fact]
    public void Verifier_requires_foreign_key_column_to_equal_target_or_extend_it_with_a_suffix()
    {
        Violations(new Names { FkColumn = "paren_idx" }).Should().Contain(v => v.Contains("kolumna klucza obcego"));
        Violations(new Names { FkColumn = "paren_id_owner", FkName = "FK_child_paren_id_owner", IndexName = "IX_child_paren_id_owner" })
            .Should().BeEmpty();
    }

    [Fact]
    public void Verifier_requires_index_names_to_list_the_indexed_columns()
    {
        Violations(new Names { IndexName = "IX_child_child_flag" }).Should().Contain(v => v.Contains("indeks"));
        Violations(new Names { IndexName = "IX_child_paren_idx" }).Should().Contain(v => v.Contains("indeks"));
        Violations(new Names { IndexName = "IX_child_paren_id_by_parent" }).Should().BeEmpty();
        Violations(new Names { ParentUniqueName = "UQ_paren_paren_other" }).Should().Contain(v => v.Contains("indeks"));
    }

    [Fact]
    public void Verifier_requires_check_constraint_names_to_start_with_a_table_column()
    {
        Violations(new Names { CheckName = "CK_child_other_positive" }).Should().Contain(v => v.Contains("check constraint"));
        Violations(new Names { CheckName = "CK_child_child_flag_any" }).Should().BeEmpty();
    }

    [Fact]
    public void Verifier_requires_explicit_default_constraint_names()
    {
        Violations(new Names { DefaultName = null }).Should().Contain(v => v.Contains("default constraint"));
        Violations(new Names { DefaultName = "DF_child_flag" }).Should().Contain(v => v.Contains("default constraint"));
    }

    [Fact]
    public void Verifier_flags_the_same_prefix_used_by_the_same_table_name_in_two_schemas()
        => Violations(new Names { ChildTable = "paren_parent", ChildSchema = "other" })
            .Should().Contain(v => v.Contains("prefiks") && v.Contains("zajęty"));

    [Fact]
    public void Verifier_requires_DateTimeOffset_properties_to_be_mapped_to_datetime2()
    {
        using var db = new DateTimeOffsetContext(convention: false);
        var violations = NamingConventionVerifier.Verify(db.GetService<IDesignTimeModel>().Model);

        violations.Should().Contain(v => v.Contains("child_at") && v.Contains("datetime2"));
        violations.Should().Contain(v => v.Contains("child_seen_at") && v.Contains("datetime2"));
    }

    [Fact]
    public void Verifier_accepts_DateTimeOffset_properties_mapped_to_datetime2_with_the_shared_convention()
    {
        using var db = new DateTimeOffsetContext(convention: true);

        NamingConventionVerifier.Verify(db.GetService<IDesignTimeModel>().Model).Should().BeEmpty();
    }

    private static IReadOnlyList<string> Violations(Names names)
    {
        using var db = new ConfigurableContext(mb =>
        {
            mb.Entity<Parent>(b =>
            {
                b.ToTable("paren_parent", "wrong");
                b.HasKey(x => x.Id).HasName("PK_paren_parent");
                b.Property(x => x.Id).HasColumnName("paren_id");
                b.Property(x => x.Name).HasColumnName("paren_name");
                b.HasIndex(x => x.Name).IsUnique().HasDatabaseName(names.ParentUniqueName);
            });
            mb.Entity<Child>(b =>
            {
                b.ToTable(names.ChildTable, names.ChildSchema, t =>
                {
                    if (names.CheckName is not null)
                        t.HasCheckConstraint(names.CheckName, "[child_flag] IN (0, 1)");
                });
                b.HasKey(x => x.Id).HasName("PK_" + names.ChildTable);
                b.Property(x => x.Id).HasColumnName("child_id");
                b.Property(x => x.ParentId).HasColumnName(names.FkColumn);
                var flag = b.Property(x => x.Flag).HasColumnName("child_flag");
                if (names.DefaultName is null)
                    flag.HasDefaultValue(true);
                else
                    flag.HasDefaultValue(true, names.DefaultName);
                b.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentId).HasConstraintName(names.FkName);
                b.HasIndex(x => x.ParentId).HasDatabaseName(names.IndexName);
            });
        });
        return NamingConventionVerifier.Verify(db.GetService<IDesignTimeModel>().Model);
    }

    private sealed record Names
    {
        public string FkName { get; init; } = "FK_child_paren_id";
        public string FkColumn { get; init; } = "paren_id";
        public string IndexName { get; init; } = "IX_child_paren_id";
        public string ParentUniqueName { get; init; } = "UQ_paren_paren_name";
        public string? CheckName { get; init; } = "CK_child_child_flag";
        public string? DefaultName { get; init; } = "DF_child_child_flag";
        public string ChildTable { get; init; } = "child_child";
        public string ChildSchema { get; init; } = "wrong";
    }

    private sealed class ConfigurableContext(Action<ModelBuilder> configure) : DbContext
    {
        // Bez własnego dostawcy usług EF buforowałby model po typie kontekstu i każdy test dostałby model pierwszego.
        protected override void OnConfiguring(DbContextOptionsBuilder options)
            => options.UseSqlServer(FakeConnection).EnableServiceProviderCaching(false);

        protected override void OnModelCreating(ModelBuilder modelBuilder) => configure(modelBuilder);
    }

    private static IModel WriteModel()
    {
        var builder = new DbContextOptionsBuilder<MaterialsWriteDbContext>();
        MaterialsWriteDbContext.Configure(builder, FakeConnection);
        using var db = new MaterialsWriteDbContext(builder.Options, new Materials.Infrastructure.Events.DomainEventDispatcher(new ServiceCollection().BuildServiceProvider()));
        return db.GetService<IDesignTimeModel>().Model;
    }

    private sealed class Stamped
    {
        public int Id { get; set; }
        public DateTimeOffset At { get; set; }
        public DateTimeOffset? SeenAt { get; set; }
    }

    /// <summary>Model z kolumnami czasu: bez konwencji kolumny mają typ domyślny (datetimeoffset), z konwencją datetime2.</summary>
    private sealed class DateTimeOffsetContext(bool convention) : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder options)
            => options.UseSqlServer(FakeConnection).EnableServiceProviderCaching(false);

        protected override void ConfigureConventions(ModelConfigurationBuilder builder)
        {
            if (convention)
                builder.Properties<DateTimeOffset>().HaveConversion<UtcDateTimeOffsetConverter>().HaveColumnType("datetime2");
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
            => modelBuilder.Entity<Stamped>(b =>
            {
                b.ToTable("child_stamped", "wrong");
                b.HasKey(x => x.Id).HasName("PK_child_stamped");
                b.Property(x => x.Id).HasColumnName("child_id");
                b.Property(x => x.At).HasColumnName("child_at");
                b.Property(x => x.SeenAt).HasColumnName("child_seen_at");
            });
    }

    private sealed class Parent
    {
        public int Id { get; set; }
        public string Name { get; set; } = "";
        public List<Child> Children { get; set; } = [];
    }

    private sealed class Child
    {
        public int Id { get; set; }
        public int ParentId { get; set; }
        public bool Flag { get; set; }
        public Parent Parent { get; set; } = null!;
    }

    /// <summary>Model z nazwami domyślnymi EF: weryfikator musi je odrzucić.</summary>
    private sealed class DefaultNamesContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlServer(FakeConnection);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Parent>();
            modelBuilder.Entity<Child>();
        }
    }

    /// <summary>Tabela nazwana jawnie poprawnie, reszta (kolumny, klucze, indeksy) domyślna.</summary>
    private sealed class ImplicitNamesContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlServer(FakeConnection);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Parent>().ToTable("paren_parent", "wrong");
            modelBuilder.Entity<Child>().ToTable("child_child", "wrong");
        }
    }

    /// <summary>Nazwy jawne, ale złe: weryfikator sprawdza też wzorce, nie tylko jawność.</summary>
    private sealed class WrongExplicitNamesContext : DbContext
    {
        protected override void OnConfiguring(DbContextOptionsBuilder options) => options.UseSqlServer(FakeConnection);

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<Parent>(b =>
            {
                b.ToTable("paren_parent", "wrong");
                b.HasKey(x => x.Id).HasName("PK_paren_parent");
                b.Property(x => x.Id).HasColumnName("paren_id");
                b.Property(x => x.Name).HasColumnName("name");
                b.HasIndex(x => x.Name).HasDatabaseName("name_idx");
            });
            modelBuilder.Entity<Child>(b =>
            {
                b.ToTable("child_child", "wrong");
                b.HasKey(x => x.Id).HasName("PK_child_child");
                b.Property(x => x.Id).HasColumnName("child_id");
                b.Property(x => x.ParentId).HasColumnName("paren_id");
                b.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentId).HasConstraintName("fk_parent");
                b.HasIndex(x => x.ParentId).HasDatabaseName("IX_child_paren_id");
            });
        }
    }
}
