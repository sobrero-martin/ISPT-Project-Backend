using DTO.DTOs.Documentation;
using DTO.DTOs.DTO_Response;

namespace Repositorio.Implementations.Students;

public interface IFileDocsRepository
{
    Task<ResponseDTO<FileDocumentationReadDTO>> GetAllDocumentsByFileId(long fileId);
    Task<ResponseDTO<List<FileDocumentationRowReadDTO>>> ReloadDocumentsDeliverableByYear(long fileId);
    Task<ResponseDTO<string>> ChangeDocumentsStatus(FileDocumentationPostDTO documentation);
    Task<ResponseDTO<string>> AddYearInDeliverableDocumentsPerYear(AddDeliverableDocYearDTO DTO);
    Task<ResponseDTO<string>> DeleteYearInDeliverableDocumentsPerYear(long id);
}
