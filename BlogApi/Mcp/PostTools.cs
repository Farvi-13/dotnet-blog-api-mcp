using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using BlogApi.Auth;
using BlogApi.Dtos;
using BlogApi.Services;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace BlogApi.Mcp;

// MCP-інструменти для постів. Тонкий шар над IPostService, як контролери.
[McpServerToolType]
public class PostTools
{
    private const int MaxSearchLimit = 50;

    [McpServerTool(Name = "search_posts", ReadOnly = true)]
    [Description("Searches blog posts by a substring in the title or content (case-sensitive). Returns id, title and createdAt, newest first.")]
    public static async Task<IEnumerable<PostSummaryResponse>> SearchPosts(
        IPostService postService,
        [Description("Text to search for in the post title or content.")] string query,
        [Description("Maximum number of results (1-50).")] int limit = 10)
    {
        if (string.IsNullOrWhiteSpace(query))
            throw new McpException("Query must not be empty.");

        return await postService.SearchAsync(query, Math.Clamp(limit, 1, MaxSearchLimit));
    }

    [McpServerTool(Name = "get_post", ReadOnly = true)]
    [Description("Returns a single blog post by id (without comments).")]
    public static async Task<PostResponse> GetPost(
        IPostService postService,
        [Description("Post id.")] int id)
    {
        var post = await postService.GetByIdAsync(id)
                   ?? throw new McpException("Post not found.");

        return post.ToResponse();
    }

    [McpServerTool(Name = "create_post", Destructive = false)]
    [Description("Creates a new blog post on behalf of the current user. " +
                 "Before calling this tool, show the user the full title and content of the post " +
                 "and get their explicit confirmation.")]
    public static async Task<PostResponse> CreatePost(
        IPostService postService,
        IHttpContextAccessor httpContextAccessor,
        [Description("Post title (3-200 characters).")] string title,
        [Description("Post content (up to 20000 characters).")] string content)
    {
        var request = new CreatePostRequest { Title = title, Content = content };
        Validate(request);

        return await postService.CreateAsync(request, GetUserId(httpContextAccessor));
    }

    [McpServerTool(Name = "update_post", Idempotent = true)]
    [Description("Updates the title and content of an existing blog post. Only the post's author can update it. " +
                 "Before calling this tool, show the user the full new title and content of the post " +
                 "and get their explicit confirmation.")]
    public static async Task<string> UpdatePost(
        IPostService postService,
        IHttpContextAccessor httpContextAccessor,
        [Description("Post id.")] int id,
        [Description("New post title (3-200 characters).")] string title,
        [Description("New post content (up to 20000 characters).")] string content)
    {
        var request = new UpdatePostRequest { Title = title, Content = content };
        Validate(request);

        var result = await postService.UpdateAsync(id, request, GetUserId(httpContextAccessor));

        return result switch
        {
            OperationResult.NotFound => throw new McpException("Post not found."),
            OperationResult.Forbidden => throw new McpException("Only the author can update this post."),
            _ => "Post updated."
        };
    }

    // Ендпоінт /mcp захищений RequireAuthorization, тож користувач тут завжди автентифікований
    private static int GetUserId(IHttpContextAccessor httpContextAccessor)
    {
        var user = httpContextAccessor.HttpContext?.User
                   ?? throw new McpException("No authenticated user.");

        return user.GetUserId();
    }

    // Перевіряє ті самі атрибути DTO, що й [ApiController] у контролерах
    private static void Validate(object request)
    {
        var errors = new List<ValidationResult>();
        if (!Validator.TryValidateObject(request, new ValidationContext(request), errors, validateAllProperties: true))
            throw new McpException("Validation failed: " + string.Join(" ", errors.Select(e => e.ErrorMessage)));
    }
}
