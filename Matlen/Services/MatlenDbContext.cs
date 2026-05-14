using Matlen.Models;
using Microsoft.EntityFrameworkCore;

namespace Matlen.Services;

public sealed class MatlenDbContext(DbContextOptions<MatlenDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<DictionaryDefinition> Dictionaries => Set<DictionaryDefinition>();
    public DbSet<WordEntry> Words => Set<WordEntry>();
    public DbSet<UserWordProgress> Progress => Set<UserWordProgress>();
    public DbSet<LearningCourse> Courses => Set<LearningCourse>();
    public DbSet<CourseWord> CourseWords => Set<CourseWord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.UserName).IsUnique();
            entity.OwnsOne(x => x.TrainerSettings);
        });

        modelBuilder.Entity<DictionaryDefinition>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasMany(x => x.Words)
                .WithOne()
                .HasForeignKey(x => x.DictionaryId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WordEntry>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.DictionaryId);
        });

        modelBuilder.Entity<UserWordProgress>(entity =>
        {
            entity.HasKey(x => new { x.UserId, x.DictionaryId, x.WordId });
            entity.HasIndex(x => new { x.UserId, x.DictionaryId, x.IsFavorite });
            entity.HasIndex(x => new { x.UserId, x.Score });
        });

        modelBuilder.Entity<LearningCourse>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasMany(x => x.Words)
                .WithOne()
                .HasForeignKey(x => x.CourseId)
                .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(x => new { x.UserId, x.CompletedAtUtc });
        });

        modelBuilder.Entity<CourseWord>(entity =>
        {
            entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.CourseId, x.Order });
        });
    }
}
