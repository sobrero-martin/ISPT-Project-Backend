using BD;
using BD.Entities;
using DTO.DTOs.DTO_Response;
using DTO.DTOs.SchoolYearDTO;
using DTO.ENUM;
using Microsoft.EntityFrameworkCore;
using Repositorio.Implementations.SchoolYears;
using System.Net;
using System;
using System.Collections.Generic;

namespace Repositorio.Repository.SchoolYears
{
    public class FileDivisionRepository : IFileDivisionRepository
    {
        private readonly AppDbContext bbdd;

        public FileDivisionRepository(AppDbContext bbdd)
        {
            this.bbdd = bbdd;
        }

        public async Task<ResponseDTO<List<FileDivisionDTO>>> GetByDivisionId(long divisionId)
        {
            try
            {
                var fileDivisions = await bbdd.Set<FileDivision>()
                    .Where(fd => fd.DivisionId == divisionId)
                    .Select(fd => new FileDivisionDTO
                    {
                        FileCode = fd.FileCurriculum.File.Code,
                        StudentName = fd.FileCurriculum.File.Student.Lastname + ", " + fd.FileCurriculum.File.Student.Firstname,
                        FileDivisionStatus = fd.FileDivisionAdmitedStatus.ToString(),
                        FileDivisionObservations = fd.FileDivisionObservations
                    })
                    .ToListAsync();


                return new ResponseDTO<List<FileDivisionDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Inscripciones de estudiantes obtenidas con éxito.",
                    Object = fileDivisions
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error al obtener los legajos_divisiones: {ex.Message}");

                return new ResponseDTO<List<FileDivisionDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al obtener las inscripciones de estudiantes.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> Post(StudentFileDivisionPostDTO studentFileDivisionDTO)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var fileDivisionEntity = new FileDivision
                {
                    FileCurriculumId = studentFileDivisionDTO.FileId,
                    DivisionId = studentFileDivisionDTO.DivisionId,
                    FileDivisionAdmitedStatus = EnumFileDivisionAdmitedStatus.Aceptado,
                    FileDivisionObservations = null,
                };
                bbdd.Set<FileDivision>().Add(fileDivisionEntity);
                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Inscripción de estudiante creada con éxito.",
                    Object = null
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                Console.WriteLine($"Error al crear la inscripción de estudiante: {ex.Message}");

                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al crear la inscripción de estudiante.",
                    Object = null
                };
            }

        }

        public async Task<ResponseDTO<List<InscriptionRequestDTO>>> GetInscriptionRequests(long schoolYearId)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                var schoolYear = await bbdd.SchoolYears.AsNoTracking()
                    .Where(year => year.Id == schoolYearId && year.state)
                    .Select(year => new { year.CurriculumId, year.SchoolYearNumber, year.EndDate })
                    .FirstOrDefaultAsync();
                if (schoolYear == null)
                    throw new Exception("SchoolYearNotFound");

                var schoolYearIds = await bbdd.SchoolYears.AsNoTracking()
                    .Where(year => year.CurriculumId == schoolYear.CurriculumId && year.SchoolYearNumber == schoolYear.SchoolYearNumber && year.state)
                    .Select(year => year.Id)
                    .ToListAsync();
                var isRegistrationClosed = DateTime.Today > schoolYear.EndDate.Date;
                if (isRegistrationClosed)
                    await RejectPendingRequestsAsync(schoolYearIds);

                var requests = await bbdd.FileDivisions.AsNoTracking()
                    .Where(request => request.state && schoolYearIds.Contains(request.Division!.SchoolYearId))
                    .Select(request => new
                    {
                        request.FileCurriculumId,
                        FileCode = request.FileCurriculum.File.Code,
                        request.FileCurriculum.File.Student.Firstname,
                        request.FileCurriculum.File.Student.Lastname,
                        request.Id,
                        SubjectName = request.Division!.DivisionTemplate!.Subject!.Name,
                        IsSubjectApproved = bbdd.FileDivisions.Any(approvedEnrollment =>
                            approvedEnrollment.state
                            && approvedEnrollment.FileCurriculumId == request.FileCurriculumId
                            && approvedEnrollment.Division!.DivisionTemplate!.SubjectId == request.Division.DivisionTemplate.SubjectId
                            && approvedEnrollment.StudentFileSubjectStatus == EnumStudentFileSubjectStatus.Aprobado),
                        DivisionName = request.Division.DivisionTemplate.Name,
                        Status = request.FileDivisionAdmitedStatus
                    })
                    .ToListAsync();

                var result = requests.GroupBy(request => new
                {
                    request.FileCurriculumId,
                    request.FileCode,
                    request.Firstname,
                    request.Lastname
                })
                    .Select(group => new InscriptionRequestDTO
                    {
                        FileCurriculumId = group.Key.FileCurriculumId,
                        FileCode = group.Key.FileCode,
                        FirstName = group.Key.Firstname,
                        LastName = group.Key.Lastname,
                        PendingDivisionsCount = group.Count(request => request.Status == EnumFileDivisionAdmitedStatus.Pendiente),
                        IsCompleted = group.All(request => request.Status != EnumFileDivisionAdmitedStatus.Pendiente),
                        IsRegistrationClosed = isRegistrationClosed,
                        Divisions = group.Select(request => new InscriptionRequestDivisionDTO
                        {
                            FileDivisionId = request.Id,
                            SubjectName = request.SubjectName,
                            DivisionName = request.DivisionName,
                            Status = request.Status,
                            IsSubjectApproved = request.IsSubjectApproved
                        }).ToList()
                    })
                    .ToList();

                await transaction.CommitAsync();
                return new ResponseDTO<List<InscriptionRequestDTO>>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Solicitudes de inscripción obtenidas con éxito.",
                    Object = result
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();

                if (ex.Message == "SchoolYearNotFound")
                    return new ResponseDTO<List<InscriptionRequestDTO>>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró el ciclo lectivo.",
                        Object = null
                    };

                Console.WriteLine($"Error al consultar solicitudes de inscripción: {ex.Message}");
                return new ResponseDTO<List<InscriptionRequestDTO>>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al obtener las solicitudes.",
                    Object = null
                };
            }
        }

        public async Task<ResponseDTO<string>> ReviewInscriptionRequests(long schoolYearId, ReviewInscriptionRequestsDTO review)
        {
            using var transaction = await bbdd.Database.BeginTransactionAsync();
            try
            {
                if (review?.Decisions == null || review.Decisions.Count == 0)
                    throw new Exception("InscriptionDecisionsRequired");

                if (review.Decisions.Select(decision => decision.FileDivisionId).Distinct().Count() != review.Decisions.Count
                    || review.Decisions.Any(decision => decision.Status is not (EnumFileDivisionAdmitedStatus.Pendiente or EnumFileDivisionAdmitedStatus.Aceptado or EnumFileDivisionAdmitedStatus.Rechazado)))
                    throw new Exception("InvalidOrDuplicateInscriptionDecisions");

                var schoolYear = await bbdd.SchoolYears.AsNoTracking()
                    .Where(year => year.Id == schoolYearId && year.state)
                    .Select(year => new { year.CurriculumId, year.SchoolYearNumber, year.EndDate })
                    .FirstOrDefaultAsync();
                if (schoolYear == null)
                    throw new Exception("SchoolYearNotFound");

                var schoolYearIds = await bbdd.SchoolYears.AsNoTracking()
                    .Where(year => year.CurriculumId == schoolYear.CurriculumId && year.SchoolYearNumber == schoolYear.SchoolYearNumber && year.state)
                    .Select(year => year.Id)
                    .ToListAsync();
                if (DateTime.Today > schoolYear.EndDate.Date)
                {
                    await RejectPendingRequestsAsync(schoolYearIds);
                    throw new Exception("InscriptionPeriodClosed");
                }

                var decisionIds = review.Decisions.Select(decision => decision.FileDivisionId).ToList();
                var requestsToUpdate = await bbdd.FileDivisions
                    .Where(request => request.state && decisionIds.Contains(request.Id)
                        && schoolYearIds.Contains(request.Division!.SchoolYearId))
                    .ToListAsync();

                if (requestsToUpdate.Count != review.Decisions.Count)
                    throw new Exception("InscriptionRequestsNotFoundOrOutsideSchoolYear");

                foreach (var request in requestsToUpdate)
                {
                    request.FileDivisionAdmitedStatus = review.Decisions.First(decision => decision.FileDivisionId == request.Id).Status;
                }

                await bbdd.SaveChangesAsync();
                await transaction.CommitAsync();
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.OK,
                    Message = "Cambios de inscripción guardados con éxito.",
                    Object = "Cambios guardados."
                };
            }
            catch (Exception ex)
            {
                if (ex.Message == "InscriptionPeriodClosed")
                {
                    await transaction.CommitAsync();
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "El período de inscripción finalizó. Las solicitudes pendientes fueron rechazadas automáticamente y solo se pueden consultar.",
                        Object = null
                    };
                }

                await transaction.RollbackAsync();
                if (ex.Message == "InscriptionDecisionsRequired")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No hay decisiones para guardar.",
                        Object = null
                    };
                if (ex.Message == "InvalidOrDuplicateInscriptionDecisions")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "La solicitud contiene decisiones inválidas o repetidas.",
                        Object = null
                    };
                if (ex.Message == "SchoolYearNotFound")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "No se encontró el ciclo lectivo.",
                        Object = null
                    };
                if (ex.Message == "InscriptionRequestsNotFoundOrOutsideSchoolYear")
                    return new ResponseDTO<string>
                    {
                        StatusCode = HttpStatusCode.BadRequest,
                        Message = "Una o más solicitudes ya fueron revisadas o no pertenecen a este ciclo lectivo.",
                        Object = null
                    };

                Console.WriteLine($"Error al guardar decisiones de inscripción: {ex.Message}");
                return new ResponseDTO<string>
                {
                    StatusCode = HttpStatusCode.InternalServerError,
                    Message = "Error al guardar las decisiones de inscripción.",
                    Object = null
                };
            }
        }

        private async Task<int> RejectPendingRequestsAsync(IReadOnlyCollection<long> schoolYearIds)
        {
            var pendingRequests = await bbdd.FileDivisions
                .Where(request => request.state
                    && schoolYearIds.Contains(request.Division!.SchoolYearId)
                    && request.FileDivisionAdmitedStatus == EnumFileDivisionAdmitedStatus.Pendiente)
                .ToListAsync();

            foreach (var request in pendingRequests)
                request.FileDivisionAdmitedStatus = EnumFileDivisionAdmitedStatus.Rechazado;

            if (pendingRequests.Count > 0)
                await bbdd.SaveChangesAsync();

            return pendingRequests.Count;
        }
    }
}
