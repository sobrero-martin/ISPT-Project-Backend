using System.Net;
using BD;
using BD.Entities;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.NewsDTO;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.News;

namespace Repositorio.Repository.News;

public class NewsRepository : INewsRepository
{
    private readonly AppDbContext bbdd;

    public NewsRepository(AppDbContext bbdd)
    {
        this.bbdd = bbdd;
    }

    public async Task<ResponseDTO<List<NewsReadDTO>>> GetAll()
    {
        try
        {
            var now = DateTime.UtcNow;
            var records = await bbdd.News
                .AsNoTracking()
                .Where(item => item.state && (!item.ExpiresAt.HasValue || item.ExpiresAt.Value > now))
                .OrderByDescending(item => item.CreatedAt)
                .Select(item => new
                {
                    Id = item.Id,
                    Title = item.Title,
                    Content = item.Content,
                    CreatedAt = item.CreatedAt,
                    ExpiresAt = item.ExpiresAt,
                    item.CreatedBy,
                    AuthorName = item.AuthorPerson == null
                        ? null
                        : $"{item.AuthorPerson.Firstname} {item.AuthorPerson.Lastname}"
                })
                .ToListAsync();

            var unmatchedUserIds = records
                .Where(item => item.AuthorName == null)
                .Select(item => item.CreatedBy.ToString())
                .Distinct()
                .ToList();
            var usernames = await bbdd.Users
                .Where(user => unmatchedUserIds.Contains(user.Id))
                .Select(user => new { user.Id, user.UserName })
                .ToDictionaryAsync(user => user.Id, user => user.UserName);

            var news = records.Select(item => new NewsReadDTO
            {
                Id = item.Id,
                Title = item.Title,
                Content = item.Content,
                CreatedAt = item.CreatedAt,
                ExpiresAt = item.ExpiresAt.HasValue
                    ? DateTime.SpecifyKind(item.ExpiresAt.Value, DateTimeKind.Utc)
                    : null,
                AuthorName = item.AuthorName ?? usernames.GetValueOrDefault(item.CreatedBy.ToString())
            }).ToList();

            return new ResponseDTO<List<NewsReadDTO>>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Novedades obtenidas exitosamente.",
                Object = news
            };

        }
        catch (Exception ex)
        {
            return new ResponseDTO<List<NewsReadDTO>>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }
    }

    public async Task<ResponseDTO<NewsReadDTO>> Create(NewsPostDTO newsPostDTO, long? authorPersonId)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var title = newsPostDTO.Title.Trim();
            var content = newsPostDTO.Content.Trim();
            if (title.Length < 3 || content.Length < 3)
            {
                throw new Exception("BusinessRule_000");
            }

            var news = new BD.Entities.News
            {
                Title = title,
                Content = content,
                AuthorPersonId = authorPersonId,
                ExpiresAt = newsPostDTO.ExpirationHours.HasValue
                    ? DateTime.UtcNow.AddHours(newsPostDTO.ExpirationHours.Value)
                    : null
            };

            if (authorPersonId.HasValue)
                news.AuthorPerson = await bbdd.People.FindAsync(authorPersonId.Value);
            bbdd.News.Add(news);
            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();

            var authorName = news.AuthorPerson == null
                ? await bbdd.Users.Where(user => user.Id == news.CreatedBy.ToString()).Select(user => user.UserName).FirstOrDefaultAsync()
                : $"{news.AuthorPerson.Firstname} {news.AuthorPerson.Lastname}";

            return new ResponseDTO<NewsReadDTO>
            {
                StatusCode = HttpStatusCode.Created,
                Message = "Novedad publicada exitosamente.",
                Object = new NewsReadDTO
                {
                    Id = news.Id,
                    Title = news.Title,
                    Content = news.Content,
                    CreatedAt = news.CreatedAt,
                    ExpiresAt = news.ExpiresAt,
                    AuthorName = authorName
                }
            };

        }
        catch (Exception ex)
        {

            await transaction.RollbackAsync();
            if (ex.Message == "BusinessRule_000")
                return new ResponseDTO<NewsReadDTO>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "El título y el texto deben tener al menos 3 caracteres.",
                    Object = null
                };

            return new ResponseDTO<NewsReadDTO>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }

    }

    public async Task<ResponseDTO<string>> Delete(long id)
    {
        using var transaction = await bbdd.Database.BeginTransactionAsync();
        try
        {
            var news = await bbdd.News.FirstOrDefaultAsync(item => item.Id == id && item.state);
            if (news == null)
            {
                throw new Exception("BusinessRule_000");
            }

            news.state = false;
            await bbdd.SaveChangesAsync();
            await transaction.CommitAsync();

            return new ResponseDTO<string>
            {
                StatusCode = HttpStatusCode.OK,
                Message = "Novedad eliminada exitosamente.",
                Object = "Novedad eliminada exitosamente."
            };

        }
        catch (Exception ex)
        {

            await transaction.RollbackAsync();
            if (ex.Message == "BusinessRule_000")
                return new ResponseDTO<string>
                {
                    StatusCode = System.Net.HttpStatusCode.BadRequest,
                    Message = "Novedad no encontrada.",
                    Object = null
                };

            return new ResponseDTO<string>
            {
                StatusCode = System.Net.HttpStatusCode.InternalServerError,
                Message = "Ocurrió un error al completar la operación.",
                Object = null
            };
        }

    }
}
