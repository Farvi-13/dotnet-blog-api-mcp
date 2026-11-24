using BlogApi.Dtos;

namespace BlogApi.Services;

public interface ICommentService
{
    Task<IEnumerable<CommentResponse>?> GetByPostIdAsync(int postId);
    Task<CommentResponse?> CreateAsync(int postId, CreateCommentRequest request);
    Task<bool> DeleteAsync(int postId, int commentId);
}