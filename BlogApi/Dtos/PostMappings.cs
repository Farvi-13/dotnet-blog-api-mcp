using System.Linq.Expressions;
using BlogApi.Models;

namespace BlogApi.Dtos;

public static class PostMappings
{
    // Проєкція для запитів до БД: EF Core перекладає її в SQL (з JOIN на Users для AuthorName).
    // Метод ToResponse усередині Select виконався б на клієнті, де p.Author не завантажений.
    public static readonly Expression<Func<Post, PostResponse>> ResponseProjection = p =>
        new PostResponse(p.Id, p.Title, p.Content, p.CreatedAt, p.UpdatedAt, p.AuthorId, p.Author.DisplayName);

    // Потребує завантаженого post.Author
    public static PostResponse ToResponse(this Post post)
    {
        return new PostResponse(
            post.Id, post.Title, post.Content, post.CreatedAt, post.UpdatedAt, post.AuthorId, post.Author.DisplayName);
    }

    public static CommentResponse ToResponse(this Comment comment)
    {
        return new CommentResponse(comment.Id, comment.Author, comment.Text, comment.CreatedAt);
    }

    // Потребує завантажених post.Author і post.Comments
    public static PostDetailsResponse ToDetailsResponse(this Post post)
    {
        return new PostDetailsResponse(
            post.Id,
            post.Title,
            post.Content,
            post.CreatedAt,
            post.UpdatedAt,
            post.AuthorId,
            post.Author.DisplayName,
            post.Comments.Select(c => c.ToResponse()).ToList());
    }

    // Відкидає коментарі, залишаючи лише дані поста
    public static PostResponse ToResponse(this PostDetailsResponse post)
    {
        return new PostResponse(
            post.Id, post.Title, post.Content, post.CreatedAt, post.UpdatedAt, post.AuthorId, post.AuthorName);
    }
}