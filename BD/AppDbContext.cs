using System;
using System.Collections.Generic;
using System.Text;
using BD.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using File = BD.Entities.File;
using DTO.ENUM;

namespace BD
{
    public class AppDbContext : IdentityDbContext<IdentityUser>
    {
        private readonly IAuditActor? auditActor;

        public AppDbContext(DbContextOptions<AppDbContext> options, IAuditActor? auditActor = null) : base(options)
        {
            this.auditActor = auditActor;
        }

        public DbSet<Person> People { get; set; }
        public DbSet<Location> Locations { get; set; }
        public DbSet<Documentation> Documentations { get; set; }
        public DbSet<Degree> Degrees { get; set; }
        public DbSet<Contact> Contacts { get; set; }

        public DbSet<File> Files { get; set; }
        public DbSet<FileCurriculum> FileCurriculum { get; set; }
        public DbSet<FileDivision> FileDivisions { get; set; }
        public DbSet<TeacherDivision> TeacherDivisions { get; set; }

        public DbSet<AttendanceDay> AttendanceDays { get; set; }
        public DbSet<Attendance> Attendances { get; set; }
        public DbSet<Grade> Grades { get; set; }
        public DbSet<DivisionExam> DivisionExams { get; set; }
        public DbSet<DivisionExamRecoveryStudent> DivisionExamRecoveryStudents { get; set; }
        public DbSet<Division> Divisions { get; set; }
        public DbSet<DivisionTemplate> DivisionTemplates { get; set; }
        public DbSet<ScheduleTemplate> ScheduleTemplates { get; set; }
        public DbSet<Schedule> Schedules { get; set; }

        public DbSet<Career> Careers { get; set; }
        public DbSet<Curriculum> Curriculums { get; set; }
        public DbSet<SchoolYear> SchoolYears { get; set; }
        public DbSet<Subject> Subjects { get; set; }
        public DbSet<Correlative> Correlatives { get; set; }

        public DbSet<FinalExam> FinalExams { get; set; }
        public DbSet<IEFI> IEFIs { get; set; }
        public DbSet<IEFIGrade> IEFIGrades { get; set; }
        public DbSet<FinalExamGrade> FinalExamGrades { get; set; }
        public DbSet<FinalExamTribunal> FinalExamTribunals { get; set; }
        public DbSet<News> News { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);
            builder.Entity<Correlative>().HasKey(item => new { item.SubjectId, item.SubjectCorrelativeId });
            builder.Entity<Attendance>().HasKey(item => new { item.AttendanceDayId, item.FileDivisionId });
            builder.Entity<FinalExamGrade>().HasKey(item => new { item.FinalExamId, item.FileDivisionId });
            builder.Entity<IEFIGrade>().HasKey(x => new { x.IEFIId, x.FileDivisionId });
            builder.Entity<DivisionExam>()
                .HasOne(evaluation => evaluation.RecoveredEvaluation)
                .WithMany()
                .HasForeignKey(evaluation => evaluation.RecoveredEvaluationId)
                .OnDelete(DeleteBehavior.Restrict);
            builder.Entity<DivisionExamRecoveryStudent>()
                .HasKey(item => new { item.DivisionExamId, item.FileDivisionId });
            builder.Entity<DivisionExamRecoveryStudent>()
                .HasOne(item => item.DivisionExam)
                .WithMany(evaluation => evaluation.RecoveryStudents)
                .HasForeignKey(item => item.DivisionExamId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<DivisionExamRecoveryStudent>()
                .HasOne(item => item.FileDivision)
                .WithMany()
                .HasForeignKey(item => item.FileDivisionId)
                .OnDelete(DeleteBehavior.Cascade);
            builder.Entity<FileDivision>()
                .Property(fileDivision => fileDivision.StudentRiskFollowUpStatus)
                .HasDefaultValue(EnumStudentRiskFollowUpStatus.PorAvisar)
                .HasSentinel(EnumStudentRiskFollowUpStatus.PorAvisar);
            builder.Entity<FileCurriculum>()
                .Property(fileCurriculum => fileCurriculum.DocumentationRiskFollowUpStatus)
                .HasDefaultValue(EnumStudentRiskFollowUpStatus.PorAvisar)
                .HasSentinel(EnumStudentRiskFollowUpStatus.PorAvisar);
            builder.Entity<News>()
                .HasOne(news => news.AuthorPerson)
                .WithMany()
                .HasForeignKey(news => news.AuthorPersonId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<IdentityRole>().HasData(
                new IdentityRole
                {
                    Id = "rol-directivo-id",
                    Name = "Directivo",
                    NormalizedName = "DIRECTIVO",
                    ConcurrencyStamp = "1"
                },
                new IdentityRole
                {
                    Id = "9f1c6290-97fd-4fbf-a821-c7d4c5fe65e0",
                    Name = "Preceptor",
                    NormalizedName = "PRECEPTOR",
                    ConcurrencyStamp = "2"
                },
                new IdentityRole
                {
                    Id = "f9d22b20-b3bf-4468-9729-735a73d99f5f",
                    Name = "Preceptor_Auxiliar",
                    NormalizedName = "PRECEPTOR_AUXILIAR",
                    ConcurrencyStamp = "3"
                },
                new IdentityRole
                {
                    Id = "061b9ec5-72ff-4df4-b37b-47a1c9dc85cb",
                    Name = "Docente",
                    NormalizedName = "DOCENTE",
                    ConcurrencyStamp = "4"
                },
                new IdentityRole
                {
                    Id = "b9fafadd-8e23-4e0e-b6f9-2fb0bf5b8697",
                    Name = "Estudiante",
                    NormalizedName = "ESTUDIANTE",
                    ConcurrencyStamp = "5"
                });

            string superadminId = "ae65a54a-aab5-4d0c-aa17-554334b49e8c";
            var adminUser = new IdentityUser()
            {
                Id = superadminId,
                UserName = "SuperadminISPT-2026",
                NormalizedUserName = "SUPERADMINISPT-2026",
                Email = "",
                NormalizedEmail = "",
                EmailConfirmed = true,
                SecurityStamp = Guid.NewGuid().ToString()
            };

            adminUser.PasswordHash = new PasswordHasher<IdentityUser>().HashPassword(adminUser, "!ISPT-AQUILES-#2026#");
            builder.Entity<IdentityUser>().HasData(adminUser);

            builder.Entity<IdentityUserRole<string>>().HasData(
                new IdentityUserRole<string>
                {
                    UserId = superadminId,
                    RoleId = "rol-directivo-id"
                }
            );
        }

        public override int SaveChanges() => SaveChanges(true);

        public override int SaveChanges(bool acceptAllChangesOnSuccess)
        {
            ApplyAuditory();
            return base.SaveChanges(acceptAllChangesOnSuccess);
        }

        public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
            => SaveChangesAsync(true, cancellationToken);

        public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
        {
            ApplyAuditory();
            return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        }

        private void ApplyAuditory()
        {
            ChangeTracker.DetectChanges();
            var actorId = auditActor?.GetActorId() ?? AuditActorDefaults.SystemActorId;
            var now = DateTime.UtcNow;
            var entries = ChangeTracker.Entries().ToList();

            foreach (var entry in entries)
            {
                if (entry.Entity is BaseEntityWithoutId entity)
                {
                    if (entry.State == EntityState.Added)
                    {
                        entity.CreatedAt = now;
                        entity.CreatedBy = actorId;
                        entity.UpdatedAt = null;
                        entity.UpdatedBy = null;
                    }
                    else if (entry.State == EntityState.Modified)
                    {
                        entity.UpdatedAt = now;
                        entity.UpdatedBy = actorId;
                        entry.Property(nameof(BaseEntityWithoutId.UpdatedAt)).IsModified = true;
                        entry.Property(nameof(BaseEntityWithoutId.UpdatedBy)).IsModified = true;
                        entry.Property(nameof(BaseEntityWithoutId.CreatedAt)).IsModified = false;
                        entry.Property(nameof(BaseEntityWithoutId.CreatedBy)).IsModified = false;
                    }
                }

            }
        }
    }
}
