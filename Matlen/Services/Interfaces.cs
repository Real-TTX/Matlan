using System.Security.Claims;
using Matlen.Models;

namespace Matlen.Services;

public interface IDataStore
{
    Task EnsureCreatedAsync();
    Task<AppData> ReadAsync();
    Task WriteAsync(AppData data);
}

public interface IPasswordService
{
    string HashPassword(AppUser user, string password);
    bool VerifyPassword(AppUser user, string password);
}

public interface IAuthService
{
    Task<AppUser?> AuthenticateAsync(LoginRequest request);
    ClaimsPrincipal CreatePrincipal(AppUser user);
}

public interface IDictionaryImportService
{
    Task EnsureTemplatesImportedAsync();
    Task<DictionaryDefinition> CreateDictionaryAsync(CreateDictionaryRequest request);
    Task SetActiveDictionaryAsync(Guid dictionaryId);
    Task AddWordAsync(Guid dictionaryId, WordEntry word);
    Task<int> ImportFreeDictAsync(Guid dictionaryId, string codeOrUrl);
    Task<DictionaryImportPreview> PreviewImportAsync(DictionaryImportPreviewRequest request);
    Task<int> ImportIntoDictionaryAsync(DictionaryImportApplyRequest request);
    Task ImportAsync(ImportDictionaryRequest request);
}

public interface ITrainingService
{
    Task<DashboardStats> GetDashboardAsync(Guid userId);
    Task<LearningCourse> StartCourseAsync(Guid userId, Guid dictionaryId, bool favoritesOnly = false);
    Task<LearningCourse?> GetCourseAsync(Guid courseId, Guid userId);
    Task CancelOpenCourseAsync(Guid userId, Guid? courseId = null);
    Task SubmitAnswerAsync(Guid userId, CourseAnswer answer);
    Task<bool> ToggleFavoriteAsync(Guid userId, Guid dictionaryId, Guid wordId);
}

public interface ISetupService
{
    Task<bool> NeedsSetupAsync();
    Task<AppUser> CreateFirstAdminAsync(SetupRequest request);
}
