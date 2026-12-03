using DTO.DTOs.DTO_Response;
using DTO.DTOs.ExamDTO;
using System;
using System.Collections.Generic;
using System.Text;

namespace Repositorio.Implementations.Exams
{
    public interface IFinalExamRepository
    {
        Task<ResponseDTO<List<FinalExamReadDTO>>> GetFull(long? teacherPersonId = null);
        Task<ResponseDTO<FinalExamDetailReadDTO>> GetFinalExamById(long id, long? teacherPersonId = null);
        Task<ResponseDTO<string>> Post(FinalExamPostDTO exam);
        Task<ResponseDTO<string>> Edit(FinalExamPostDTO exam);
        Task<ResponseDTO<string>> Delete(long id);
        Task<ResponseDTO<List<StudentFinalExamOptionDTO>>> GetStudentOptions(long fileDivisionId, long studentPersonId);
        Task<ResponseDTO<string>> RegisterStudent(long finalExamId, long fileDivisionId, long studentPersonId);
        Task<ResponseDTO<string>> CancelStudentRegistration(long finalExamId, long fileDivisionId, long studentPersonId);
        Task<ResponseDTO<List<FinalExamStudentGradeDTO>>> GetRegisteredStudents(long finalExamId, long? teacherPersonId = null);
        Task<ResponseDTO<string>> SaveStudentGrade(long finalExamId, long fileDivisionId, int? grade, long teacherPersonId);
    }
}
