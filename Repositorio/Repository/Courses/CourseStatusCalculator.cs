using BD.Entidades;
using DTO.ENUM;

namespace Repositorio.Repository.Courses;

internal static class CourseStatusCalculator
{
    public static EnumStudentFileSubjectStatus Calculate(
        long fileDivisionId,
        IReadOnlyCollection<long> evaluationIds,
        IEnumerable<Grade> grades,
        IEnumerable<Attendance> attendance)
    {
        var studentGrades = grades.Where(grade => grade.FileDivisionId == fileDivisionId).ToList();
        var studentAttendance = attendance.Where(item => item.FileDivisionId == fileDivisionId).ToList();
        var enoughAttendance = studentAttendance.Count > 0
            && studentAttendance.Count(item => item.Status == EnumAttendanceStatus.Presente) * 100d / studentAttendance.Count >= 75;
        var hasAllGrades = evaluationIds.Count > 0
            && evaluationIds.All(evaluationId => studentGrades.Any(grade => grade.DivisionExamId == evaluationId));
        var gradesForAllEvaluations = evaluationIds
            .Select(evaluationId => studentGrades.FirstOrDefault(grade => grade.DivisionExamId == evaluationId)?.GradeNumber)
            .ToList();

        if (enoughAttendance && hasAllGrades && gradesForAllEvaluations.All(grade => grade >= 7))
            return EnumStudentFileSubjectStatus.Promocional;
        if (enoughAttendance && hasAllGrades && gradesForAllEvaluations.All(grade => grade >= 4))
            return EnumStudentFileSubjectStatus.Regular;
        return EnumStudentFileSubjectStatus.Libre;
    }
}
