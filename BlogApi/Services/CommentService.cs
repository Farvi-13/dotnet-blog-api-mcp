using BlogApi.Data;
using BlogApi.Dtos;
using BlogApi.Models;
using Microsoft.EntityFrameworkCore;

namespace BlogApi.Services;

public class CommentService : ICommentService
{
    private readonly BlogDbContext _db;
    
    public CommentService(BlogDbContext db)
    {
        _db = db;
    }
    
    public async Task<IEnumerable<CommentResponse>?> GetByPostIdAsync(int postId)
    {
        // null означає "пост не знайдено", порожній список — "коментарів немає"
        var postExists = await _db.Posts.AnyAsync(p => p.Id == postId);
        if (!postExists) return null;

        return await _db.Comments
            .Where(c => c.PostId == postId)
            .OrderBy(c => c.CreatedAt)
            .ThenBy(c => c.Id)          // стабільний порядок для однакового часу
            .Select(c => c.ToResponse())
            .ToListAsync();
    }
    
    public async Task<CommentResponse?> CreateAsync(int postId, CreateCommentRequest request)
    {
        var postExists = await _db.Posts.AnyAsync(p => p.Id == postId);
        if (!postExists) return null;

        var comment = new Comment
        {
            PostId = postId,          // просто ключ, пост завантажувати не треба
            Author = request.Author,
            Text = request.Text,
            CreatedAt = DateTime.UtcNow
        };

        _db.Comments.Add(comment);
        await _db.SaveChangesAsync();
        return comment.ToResponse();
    }
    
    public async Task<bool> DeleteAsync(int postId, int commentId)
    {
        var comment = await _db.Comments
            .FirstOrDefaultAsync(c => c.Id == commentId && c.PostId == postId);
        if (comment is null) return false;

        _db.Comments.Remove(comment);
        await _db.SaveChangesAsync();
        return true;
    }
}
