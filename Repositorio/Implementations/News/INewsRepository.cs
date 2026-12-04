using DTO.DTOs.DTO_Response;
using DTO.DTOs.NewsDTO;

namespace Repositorio.Implementations.News;

public interface INewsRepository
{
    Task<ResponseDTO<List<NewsReadDTO>>> GetAll();
    Task<ResponseDTO<NewsReadDTO>> Create(NewsPostDTO newsPostDTO, string authorUserId);
    Task<ResponseDTO<string>> Delete(long id);
}
