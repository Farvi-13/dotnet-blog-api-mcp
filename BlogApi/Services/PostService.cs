using Microsoft.EntityFrameworkCore;
using BlogApi.Data;
using BlogApi.Dtos;
using BlogApi.Models;

namespace BlogApi.Services;

public class PostService : IPostService
{
    private readonly BlogDbContext _db;

    public PostService(BlogDbContext db)
    {
        _db = db;
    }

    public async Task<IEnumerable<PostResponse>> GetAllAsync()
    {
        return await _db.Posts
            .Select(p => p.ToResponse())
            .ToListAsync();
    }
    
    public async Task<PostDetailsResponse?> GetByIdAsync(int id)
    {
        var post = await _db.Posts
            .Include(p => p.Comments)
            .FirstOrDefaultAsync(p => p.Id == id);
        return post?.ToDetailsResponse();
    }
    
    public async Task<IEnumerable<PostResponse>> SearchByTitleAsync(string title)
    {
        return await _db.Posts
            .Where(p => p.Title.Contains(title))
            .Select(p => p.ToResponse())
            .ToListAsync();
    }
    
    public async Task<PostResponse> CreateAsync(CreatePostRequest request)
    {
        var post = new Post
        {
            Title = request.Title,
            Content = request.Content,
            CreatedAt = DateTime.UtcNow
        };

        _db.Posts.Add(post);              // Add не звертається до БД, тому без await
        await _db.SaveChangesAsync();     // а тут іде INSERT у базу
        return post.ToResponse();
    }
    
    public async Task<bool> UpdateAsync(int id, UpdatePostRequest request)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post is null) return false;

        post.Title = request.Title;
        post.Content = request.Content;
        await _db.SaveChangesAsync();
        return true;
    }
    
    public async Task<bool> DeleteAsync(int id)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post is null) return false;

        _db.Posts.Remove(post);
        await _db.SaveChangesAsync();
        return true;
    }
}