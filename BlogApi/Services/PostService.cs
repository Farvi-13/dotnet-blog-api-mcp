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
    
    // Пошук у Title і Content, найновіші першими.
    // УВАГА: пошук чутливий до регістру — EF Core на SQLite перекладає Contains в instr().
    // Відоме обмеження, виправимо пізніше.
    public async Task<IEnumerable<PostSummaryResponse>> SearchAsync(string query, int limit)
    {
        return await _db.Posts
            .Where(p => p.Title.Contains(query) || p.Content.Contains(query))
            .OrderByDescending(p => p.CreatedAt)
            .Take(limit)
            .Select(p => new PostSummaryResponse(p.Id, p.Title, p.CreatedAt))
            .ToListAsync();
    }

    public async Task<PostResponse> CreateAsync(CreatePostRequest request, int authorId)
    {
        var post = new Post
        {
            Title = request.Title,
            Content = request.Content,
            CreatedAt = DateTime.UtcNow,
            AuthorId = authorId
        };

        _db.Posts.Add(post);              // Add не звертається до БД, тому без await
        await _db.SaveChangesAsync();     // а тут іде INSERT у базу
        return post.ToResponse();
    }
    
    public async Task<OperationResult> UpdateAsync(int id, UpdatePostRequest request, int  userId)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post is null) 
            return OperationResult.NotFound;
        
        if (post.AuthorId != userId)
            return OperationResult.Forbidden;

        post.Title = request.Title;
        post.Content = request.Content;
        await _db.SaveChangesAsync();
        return OperationResult.Success;
    }
    
    public async Task<OperationResult> DeleteAsync(int id,  int userId)
    {
        var post = await _db.Posts.FindAsync(id);
        if (post is null) 
            return OperationResult.NotFound;
        
        if (post.AuthorId != userId)
            return OperationResult.Forbidden;

        _db.Posts.Remove(post);
        await _db.SaveChangesAsync();
        return OperationResult.Success;
    }
}