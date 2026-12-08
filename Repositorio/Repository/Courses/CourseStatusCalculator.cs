using BD.Entities;
using DTO.ENUM;

namespace Repositorio.Repository.Courses;

internal sealed record EffectiveCourseGrade(DivisionExam Evaluation, short GradeNumber);

internal static class CourseStatusCalculator
{
    public static EnumStudentFileSubjectStatus Calculate(
        long fileDivisionId,
        IReadOnlyCollection<DivisionExam> evaluations,
        IEnumerable<Grade> grades,
        IEnumerable<DivisionExamRecoveryStudent> recoveryStudents,
        IEnumerable<Attendance> attendance,
        bool isPractical = false)
    {
        var studentGrades = grades.Where(grade => grade.FileDivisionId == fileDivisionId && grade.state).ToList();
        var studentAttendance = attendance.Where(item => item.FileDivisionId == fileDivisionId).ToList();
        var enoughAttendance = studentAttendance.Count > 0
            && studentAttendance.Count(item => item.Status == EnumAttendanceStatus.Presente) * 100d / studentAttendance.Count >= 75;
        var effectiveGrades = GetEffectiveGradeResults(fileDivisionId, evaluations, studentGrades, recoveryStudents)
            .Select(grade => grade.GradeNumber)
            .ToList();
        var gradesForEvaluations = effectiveGrades.Select(grade => (int)grade).ToList();
        var hasGrades = gradesForEvaluations.Count > 0;
        var requiredEvaluationsCount = evaluations.Count(evaluation => evaluation.Type != EnumExamTypes.Recuperatorio);
        var hasAllEvaluationsGraded = requiredEvaluationsCount > 0 && effectiveGrades.Count == requiredEvaluationsCount;

        if (!hasGrades && studentAttendance.Count == 0)
            return EnumStudentFileSubjectStatus.SinCursar;

        if (!isPractical && enoughAttendance && hasAllEvaluationsGraded && gradesForEvaluations.All(grade => grade >= 7))
            return EnumStudentFileSubjectStatus.Promocional;
        if (enoughAttendance && hasGrades && gradesForEvaluations.All(grade => grade >= 4))
            return EnumStudentFileSubjectStatus.Regular;
        return EnumStudentFileSubjectStatus.Libre;
    }

    public static List<short> GetEffectiveGrades(
        long fileDivisionId,
        IReadOnlyCollection<DivisionExam> evaluations,
        IEnumerable<Grade> grades,
        IEnumerable<DivisionExamRecoveryStudent> recoveryStudents)
        => GetEffectiveGradeResults(fileDivisionId, evaluations, grades, recoveryStudents)
            .Select(grade => grade.GradeNumber)
            .ToList();

    public static List<EffectiveCourseGrade> GetEffectiveGradeResults(
        long fileDivisionId,
        IReadOnlyCollection<DivisionExam> evaluations,
        IEnumerable<Grade> grades,
        IEnumerable<DivisionExamRecoveryStudent> recoveryStudents)
    {
        var studentGrades = grades.Where(grade => grade.FileDivisionId == fileDivisionId && grade.state).ToList();
        var selectedRecoveryIds = recoveryStudents
            .Where(item => item.FileDivisionId == fileDivisionId)
            .Select(item => item.DivisionExamId)
            .ToHashSet();
        var effectiveGrades = new List<EffectiveCourseGrade>();

        foreach (var evaluation in evaluations.Where(item => item.Type != EnumExamTypes.Recuperatorio))
        {
            var recovery = evaluations.FirstOrDefault(item => item.Type == EnumExamTypes.Recuperatorio
                && item.RecoveredEvaluationId == evaluation.Id);
            var recoveryGrade = recovery != null && selectedRecoveryIds.Contains(recovery.Id)
                ? studentGrades.FirstOrDefault(grade => grade.DivisionExamId == recovery.Id)
                : null;
            var originalGrade = studentGrades.FirstOrDefault(grade => grade.DivisionExamId == evaluation.Id);
            var effectiveGrade = recoveryGrade ?? originalGrade;
            if (effectiveGrade != null)
                effectiveGrades.Add(new EffectiveCourseGrade(evaluation, effectiveGrade.GradeNumber));
        }

        return effectiveGrades;
    }
}
