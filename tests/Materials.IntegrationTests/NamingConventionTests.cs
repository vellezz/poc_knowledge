using Materials.Activity;
using Materials.Catalog;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata;

namespace Materials.IntegrationTests;

/// <summary>Konwencja nazewnictwa bazy: weryfikator czyta modele EF obu modułów (bez połączenia z bazą).</summary>
public class NamingConventionTests
{
    private const string FakeConnection = "Server=localhost;Database=naming-test;Trusted_Connection=True;TrustServerCertificate=True";

    public static TheoryData<string> Contexts => ["Catalog", "Activity"];

    [Theory]
    [MemberData(nameof(Contexts))]
    public void Model_follows_the_naming_convention(string module)
    {
        var violations = NamingConventionVerifier.Verify(ModelOf(module));

        violations.Should().BeEmpty();
    }

    [Fact]
    public void Table_prefixes_are_unique_across_the_service()
    {
        var violations = NamingConventionVerifier.Verify(ModelOf("Catalog"), ModelOf("Activity"));

        violations.Should().BeEmpty();
    }

    [Fact]
    public void Catalog_model_is_not_empty()
        => ModelOf("Catalog").GetEntityTypes().Should().NotBeEmpty();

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
        violations.Should().Contain(v => v.Contains("powinien zaczynać się od 'IX_"));
        violations.Should().Contain(v => v.Contains("powinien zaczynać się od 'FK_"));
    }

    private static IModel ModelOf(string module)
    {
        DbContext db = module switch
        {
            "Catalog" => new CatalogDbContext(Options<CatalogDbContext>(CatalogDbContext.Configure)),
            "Activity" => new ActivityDbContext(Options<ActivityDbContext>(ActivityDbContext.Configure)),
            _ => throw new ArgumentOutOfRangeException(nameof(module)),
        };
        using (db)
            return db.GetService<IDesignTimeModel>().Model;
    }

    private static DbContextOptions<T> Options<T>(Action<DbContextOptionsBuilder, string> configure) where T : DbContext
    {
        var builder = new DbContextOptionsBuilder<T>();
        configure(builder, FakeConnection);
        return builder.Options;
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
