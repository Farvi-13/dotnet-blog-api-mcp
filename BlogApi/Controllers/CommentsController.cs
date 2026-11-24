using BlogApi.Dtos;
using BlogApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace BlogApi.Controllers;

[ApiController]
[Route("api/posts/{postId:int}/comments")]
public class CommentsController : ControllerBase
{
    private readonly ICommentService _commentService;

    public CommentsController(ICommentService commentService)
    {
        _commentService = commentService;
    }
    
    // GET api/posts/5/comments
    [HttpGet]
    public async Task<ActionResult<IEnumerable<CommentResponse>>> GetAll(int postId)
    {
        var comments = await _commentService.GetByPostIdAsync(postId);
        if (comments is null)
            return NotFound();

        return Ok(comments);
    }

    // POST api/posts/5/comments
    [HttpPost]
    public async Task<ActionResult<CommentResponse>> Create(int postId, CreateCommentRequest request)
    {
        var created = await _commentService.CreateAsync(postId, request);
        if (created is null)
            return NotFound();
        
        
        return Created($"/api/posts/{postId}/comments/{created.Id}", created);
    }

    [HttpDelete("{commentId:int}")]
    public async Task<IActionResult> Delete(int postId, int commentId)
    {
        if (!await _commentService.DeleteAsync(postId, commentId))
            return NotFound();
        
        return NoContent();
    }
}