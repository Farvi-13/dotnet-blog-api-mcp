using BlogApi.Models;

namespace BlogApi.Dtos;

public static class PostMappings
{
    public static PostResponse ToResponse(this Post post)
    {
        return new PostResponse(post.Id, post.Title, post.Content, post.CreatedAt, post.AuthorId);
    }
    
    public static CommentResponse ToResponse(this Comment comment)
    {
        return new CommentResponse(comment.Id, comment.Author, comment.Text, comment.CreatedAt);
    }

    public static PostDetailsResponse ToDetailsResponse(this Post post)
    {
        return new PostDetailsResponse(
            post.Id,
            post.Title,
            post.Content,
            post.CreatedAt,
            post.AuthorId,
            post.Comments.Select(c => c.ToResponse()).ToList());
    }

    // Відкидає коментарі, залишаючи лише дані поста
    public static PostResponse ToResponse(this PostDetailsResponse post)
    {
        return new PostResponse(post.Id, post.Title, post.Content, post.CreatedAt, post.AuthorId);
    }
}