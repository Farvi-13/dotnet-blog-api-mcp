using BlogApi.Dtos;

namespace BlogApi.Services;

public interface IPostService
{
    Task<IEnumerable<PostResponse>> GetAllAsync();
    Task<PostDetailsResponse?> GetByIdAsync(int id);
    Task<IEnumerable<PostResponse>> SearchByTitleAsync(string title);
    Task<IEnumerable<PostSummaryResponse>> SearchAsync(string query, int limit);
    Task<PostResponse> CreateAsync(CreatePostRequest post, int authorId);
    Task<OperationResult> UpdateAsync(int id, UpdatePostRequest request, int userId);
    Task<OperationResult> DeleteAsync(int id, int userId);
}