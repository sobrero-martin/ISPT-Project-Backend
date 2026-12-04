using DTO.DTOs.DTO_Response;
using DTO.DTOs.NewsDTO;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Repositorio.Implementations.News;

namespace ISPT_Project_Backend.Server.Controllers.News;

[ApiController]
[Route("api-v1/news")]
[Authorize]
public class NewsController : ControllerBase
{
    private readonly INewsRepository newsRepository;

    public NewsController(INewsRepository newsRepository)
    {
        this.newsRepository = newsRepository;
    }

    [HttpGet]
    public async Task<ActionResult<ResponseDTO<List<NewsReadDTO>>>> GetAll()
    {
        var response = await newsRepository.GetAll();
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpPost]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<ActionResult<ResponseDTO<NewsReadDTO>>> Create(NewsPostDTO newsPostDTO)
    {
        var authorUserId = User.FindFirst("ID")?.Value;
        if (!Guid.TryParse(authorUserId, out _))
            return Unauthorized();

        var response = await newsRepository.Create(newsPostDTO, authorUserId!);
        return StatusCode((int)response.StatusCode, response);
    }

    [HttpDelete("{id:long}")]
    [Authorize(Roles = "Directivo,Preceptor")]
    public async Task<ActionResult<ResponseDTO<string>>> Delete(long id)
    {
        var response = await newsRepository.Delete(id);
        return StatusCode((int)response.StatusCode, response);
    }
}
