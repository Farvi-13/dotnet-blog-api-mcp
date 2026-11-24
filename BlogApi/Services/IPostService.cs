using BlogApi.Dtos;

namespace BlogApi.Services;

public interface IPostService
{
    Task<IEnumerable<PostResponse>> GetAllAsync();
    Task<PostDetailsResponse?> GetByIdAsync(int id);
    Task<IEnumerable<PostResponse>> SearchByTitleAsync(string title);
    Task<PostResponse> CreateAsync(CreatePostRequest post);
    Task<bool> UpdateAsync(int id, UpdatePostRequest post);
    Task<bool> DeleteAsync(int id);
}