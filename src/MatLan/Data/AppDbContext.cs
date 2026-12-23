using MatLan.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace MatLan.Data;

/// <summary>
/// The database (PostgreSQL). Tables are PascalCase and singular, the key is always <c>Id</c> (BIGINT), every record has CreateDate, CreateUserId, UpdateDate and UpdateUserId
/// (filled in <see cref="SaveChangesAsync(bool, CancellationToken)"/>), and a record with an <c>UpdateState</c> is deleted softly (0 = deleted, 1 = created, 2 = updated).
/// </summary>
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, CurrentUser? current = null) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();

    public DbSet<UserSession> Sessions => Set<UserSession>();

    public DbSet<Learner> Learners => Set<Learner>();

    public DbSet<Deck> Decks => Set<Deck>();

    public DbSet<Word> Words => Set<Word>();

    public DbSet<LearnerDeck> LearnerDecks => Set<LearnerDeck>();

    public DbSet<Card> Cards => Set<Card>();

    public DbSet<Review> Reviews => Set<Review>();

    public DbSet<Dialogue> Dialogues => Set<Dialogue>();

    public DbSet<AiProfile> AiProfiles => Set<AiProfile>();

    public DbSet<AiRun> AiRuns => Set<AiRun>();

    public DbSet<AiRunStep> AiRunSteps => Set<AiRunStep>();

    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();

    /// <summary>
    /// The records below a soft-deleted user, list or word are never read on their own: every query reaches them through their owner
    /// (<c>Services.Learning</c>), so the hint of EF Core about required ends with a query filter says nothing here.
    /// </summary>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.ConfigureWarnings(w => w.Ignore(CoreEventId.PossibleIncorrectRequiredNavigationWithQueryFilterInteractionWarning));

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.ToTable("User");
            e.HasIndex(x => x.Email).IsUnique();
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.DisplayName).HasMaxLength(120);
            e.Property(x => x.TimeZone).HasMaxLength(64);
            e.Property(x => x.Language).HasMaxLength(5);
            e.Property(x => x.Theme).HasMaxLength(10);
            e.Property(x => x.Scheme).HasMaxLength(10);
            e.Property(x => x.ExternalSubject).HasMaxLength(200);
            e.HasIndex(x => x.ExternalSubject).IsUnique().HasFilter("\"ExternalSubject\" IS NOT NULL");
            e.HasQueryFilter(x => x.UpdateState != SoftEntity.Deleted);
        });

        b.Entity<UserSession>(e =>
        {
            e.ToTable("UserSession");
            e.HasIndex(x => x.Token).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.UserAgent).HasMaxLength(300);
            e.Property(x => x.IpAddress).HasMaxLength(64);
            e.Property(x => x.IdentitySessionId).HasMaxLength(200);
            e.HasIndex(x => x.IdentitySessionId);
        });

        b.Entity<Learner>(e =>
        {
            e.ToTable("Learner");
            e.HasIndex(x => new { x.UserId, x.Language }).IsUnique();
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Language).HasMaxLength(8);
            e.Property(x => x.NativeLanguage).HasMaxLength(8);
            e.Property(x => x.Level).HasMaxLength(4);
        });

        b.Entity<Deck>(e =>
        {
            e.ToTable("Deck");
            e.HasIndex(x => new { x.TopicId, x.Language, x.NativeLanguage }).IsUnique().HasFilter("\"TopicId\" IS NOT NULL");
            e.HasIndex(x => new { x.OwnerId, x.Language });
            e.HasIndex(x => x.Token).IsUnique();
            e.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.TopicId).HasMaxLength(40);
            e.Property(x => x.Language).HasMaxLength(8);
            e.Property(x => x.NativeLanguage).HasMaxLength(8);
            e.Property(x => x.Level).HasMaxLength(4);
            e.Property(x => x.Name).HasMaxLength(120);
            e.Property(x => x.Description).HasMaxLength(500);
            e.Property(x => x.Icon).HasMaxLength(40);
            e.HasQueryFilter(x => x.UpdateState != SoftEntity.Deleted);
        });

        b.Entity<Word>(e =>
        {
            e.ToTable("Word");
            e.HasIndex(x => new { x.DeckId, x.Position });
            e.HasIndex(x => new { x.DeckId, x.Key }).IsUnique().HasFilter("\"Key\" IS NOT NULL");
            e.HasOne(x => x.Deck).WithMany(x => x.Words).HasForeignKey(x => x.DeckId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Key).HasMaxLength(60);
            e.Property(x => x.Term).HasMaxLength(200);
            e.Property(x => x.Meaning).HasMaxLength(300);
            e.Property(x => x.PartOfSpeech).HasMaxLength(10);
            e.Property(x => x.Example).HasMaxLength(400);
            e.Property(x => x.ExampleMeaning).HasMaxLength(400);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.HasQueryFilter(x => x.UpdateState != SoftEntity.Deleted);
        });

        b.Entity<LearnerDeck>(e =>
        {
            e.ToTable("LearnerDeck");
            e.HasIndex(x => new { x.LearnerId, x.DeckId }).IsUnique();
            e.HasOne(x => x.Learner).WithMany().HasForeignKey(x => x.LearnerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Deck).WithMany().HasForeignKey(x => x.DeckId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Card>(e =>
        {
            e.ToTable("Card");
            e.HasIndex(x => new { x.LearnerId, x.WordId }).IsUnique();
            e.HasIndex(x => new { x.LearnerId, x.DueDate });
            e.HasOne(x => x.Learner).WithMany().HasForeignKey(x => x.LearnerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Word).WithMany().HasForeignKey(x => x.WordId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Review>(e =>
        {
            e.ToTable("Review");
            e.HasIndex(x => new { x.LearnerId, x.ClientToken }).IsUnique();
            e.HasIndex(x => new { x.LearnerId, x.Day });
            e.HasOne(x => x.Learner).WithMany().HasForeignKey(x => x.LearnerId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Word).WithMany().HasForeignKey(x => x.WordId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Dialogue>(e =>
        {
            e.ToTable("Dialogue");
            e.HasIndex(x => new { x.LearnerId, x.UpdateDate });
            e.HasOne(x => x.Learner).WithMany().HasForeignKey(x => x.LearnerId).OnDelete(DeleteBehavior.Cascade);
            e.Property(x => x.Scene).HasMaxLength(40);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.Messages).HasColumnType("jsonb");
            e.HasQueryFilter(x => x.UpdateState != SoftEntity.Deleted);
        });

        b.Entity<AiProfile>(e =>
        {
            e.ToTable("AiProfile");
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.Preset).HasMaxLength(40);
            e.Property(x => x.BaseUrl).HasMaxLength(300);
            e.Property(x => x.Model).HasMaxLength(120);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasIndex(x => x.SecretToken).IsUnique();
            e.HasQueryFilter(x => x.UpdateState != SoftEntity.Deleted);
        });

        b.Entity<AiRun>(e =>
        {
            e.ToTable("AiRun");
            e.HasIndex(x => x.StartDate);
            e.HasIndex(x => new { x.UserId, x.StartDate });
            e.Property(x => x.ProfileName).HasMaxLength(80);
            e.Property(x => x.Model).HasMaxLength(120);
            e.Property(x => x.AddressHash).HasMaxLength(64);
            e.Property(x => x.Error).HasMaxLength(2000);
            e.Property(x => x.Prompt).HasMaxLength(4000);
            e.Property(x => x.ResultJson).HasColumnType("jsonb");
            e.Ignore(x => x.TotalTokens);
        });

        b.Entity<AiRunStep>(e =>
        {
            e.ToTable("AiRunStep");
            e.HasIndex(x => new { x.AiRunId, x.Number });
            e.HasOne(x => x.AiRun).WithMany(x => x.Steps).HasForeignKey(x => x.AiRunId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<SystemSetting>(e =>
        {
            e.ToTable("SystemSetting");
            e.Property(x => x.PublicUrl).HasMaxLength(300);
            e.Property(x => x.AiSettings).HasColumnType("jsonb");
        });
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        Stamp();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        Stamp();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>Fills the audit columns, and turns the delete of a soft record into UpdateState 0.</summary>
    private void Stamp()
    {
        var now = DateTime.UtcNow;
        var user = current?.Id;
        foreach (var entry in ChangeTracker.Entries<Entity>().ToList())
        {
            var entity = entry.Entity;
            if (entry.State == EntityState.Deleted && entity is SoftEntity soft)
            {
                entry.State = EntityState.Modified;
                soft.UpdateState = SoftEntity.Deleted;
            }

            switch (entry.State)
            {
                case EntityState.Added:
                    if (entity.CreateDate == default)
                    {
                        entity.CreateDate = now;
                    }

                    entity.CreateUserId ??= user;
                    entity.UpdateDate = now;
                    entity.UpdateUserId = user ?? entity.CreateUserId;
                    break;
                case EntityState.Modified:
                    entity.UpdateDate = now;
                    entity.UpdateUserId = user ?? entity.UpdateUserId;
                    if (entity is SoftEntity { UpdateState: not SoftEntity.Deleted } updated)
                    {
                        updated.UpdateState = SoftEntity.Updated;
                    }

                    break;
            }
        }
    }
}

/// <summary>For <c>dotnet ef migrations add</c>: no database is needed to create a migration.</summary>
public sealed class DesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
        => new(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql("Host=localhost;Database=matlan;Username=matlan;Password=matlan").Options);
}
