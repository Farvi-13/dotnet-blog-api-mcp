using BlogApi.Dtos;
using BlogApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace BlogApi.Controllers;

[ApiController]
[Route("api/[controller]")]
public class PostsController : ControllerBase
{
    private readonly IPostService _postService;

    public PostsController(IPostService postService)
    {
        _postService = postService;
    }
    
    // GET api/posts
    [HttpGet]
    public async Task<ActionResult<IEnumerable<PostResponse>>> GetAll()
    {
        return Ok(await _postService.GetAllAsync());
    }
    
    // GET api/posts/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<PostDetailsResponse>> GetById(int id)
    {
        var post = await _postService.GetByIdAsync(id);
        if (post is null)
            return NotFound();

        return post;
    }
    
    // GET api/posts/search?title=пост
    [HttpGet("search")]
    public async Task<ActionResult<IEnumerable<PostResponse>>> GetByTitle([FromQuery] string title)
    {
        var posts = await _postService.SearchByTitleAsync(title);
        
        return Ok(posts);
    }
    
    // POST api/posts
    [HttpPost]
    public async Task<ActionResult<PostResponse>> Create(CreatePostRequest request)
    {
        var created = await _postService.CreateAsync(request);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }
    
    // PUT api/posts/5
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, UpdatePostRequest request)
    {
        if (!await _postService.UpdateAsync(id, request))
            return NotFound();
        
        return NoContent();
    }
    
    // DELETE api/posts/5
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        if (!await _postService.DeleteAsync(id))
            return NotFound();

        return NoContent();
    }
}
