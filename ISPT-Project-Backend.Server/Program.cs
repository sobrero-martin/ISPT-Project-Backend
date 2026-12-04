using System.Text;
using BD;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Repositorio.Implementations.Careers;
using Repositorio.Implementations.SchoolYears;
using Repositorio.Repository;
using Repositorio.Repository.Positions;
using Repositorio.Repository.Careers;
using Repositorio.Repository.SchoolYears;
using Repositorio.Implementations.Exams;
using Repositorio.Implementations.Students;
using Repositorio.Repository.Exams;
using Resend;
using Repositorio.Implementations.Courses;
using Repositorio.Repository.Courses;
using Repositorio.Implementations.News;
using Repositorio.Repository.News;
using Repositorio.Repository.Assitance;
using Repositorio.Implementations.Assistance;
using ISPT_Project_Backend.Server.Services;


var builder = WebApplication.CreateBuilder(args);
var resendApiKey = builder.Configuration["Resend:ApiKey"];

builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseMySql(builder.Configuration.GetConnectionString("DBConnection"),
        new MySqlServerVersion(new Version(10, 4, 32))));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IAuditActor, HttpAuditActor>();

builder.Services.AddIdentity<IdentityUser, IdentityRole>(opt =>
{
    opt.Password.RequireDigit = false;
    opt.Password.RequireLowercase = false;
    opt.Password.RequireUppercase = false;
    opt.Password.RequireNonAlphanumeric = false;
    opt.Password.RequiredLength = 4;
    opt.Password.RequiredUniqueChars = 1;
}).AddEntityFrameworkStores<AppDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddAuthentication(opt =>
{
    opt.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    opt.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(opt =>
{
    opt.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = builder.Configuration["Jwt:Issuer"],
        ValidAudience = builder.Configuration["Jwt:Audience"],
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(builder.Configuration["Jwt:Key"]!)),
        ClockSkew = TimeSpan.Zero,
        NameClaimType = "Username",
        RoleClaimType = "Role"
    };
});

builder.Services.AddOptions();
builder.Services.AddHttpClient<Resend.IResend, Resend.ResendClient>();
builder.Services.AddResend(options =>
{
    options.ApiToken = builder.Configuration["Resend:ApiKey"]!;
});

// Add services to the container.
builder.Services.AddControllers();

builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IStudentRepository, StudentRepository>();
builder.Services.AddScoped<IDegreesRepository, DegreesRepository>();
builder.Services.AddScoped<IFileRepository, FileRepository>();
builder.Services.AddScoped<IFileDocsRepository, FileDocsRepository>();

builder.Services.AddScoped<ITeacherRepository, TeacherRepository>();
builder.Services.AddScoped<IPositionRepository, PositionRepository>();
builder.Services.AddScoped<IAuthRepository, AuthRepository>();
builder.Services.AddScoped<ITokenService, TokenService>();

builder.Services.AddScoped<ICareerRepository, CareerRepository>();
builder.Services.AddScoped<ICurriculumRepository, CurriculumRepository>();
builder.Services.AddScoped<ISubjectRepository, SubjectRepository>();
builder.Services.AddScoped<ICorrelativeRepository, CorrelativeRepository>();
builder.Services.AddScoped<IDivisionTemplateRepository, DivisionTemplateRepository>();
builder.Services.AddScoped<IDivisionRepository, DivisionRepository>();
builder.Services.AddScoped<IScheduleTemplateRepository, ScheduleTemplateRepository>();
builder.Services.AddScoped<ITeacherDivisionRepository, TeacherDivisionRepository>();

builder.Services.AddScoped<ISchoolYearRepository, SchoolYearRepository>();
builder.Services.AddScoped<IScheduleRepository, ScheduleRepository>();
builder.Services.AddScoped<IFileDivisionRepository, FileDivisionRepository>();

builder.Services.AddScoped<IFinalExamRepository, FinalExamRepository>();
builder.Services.AddScoped<IIEFIRepository, IEFIRepository>();
builder.Services.AddScoped<INewsRepository, NewsRepository>();

builder.Services.AddScoped<ITeacherCoursesRepository, TeacherCoursesRepository>();
builder.Services.AddScoped<IStudentCoursesRepository, StudentCoursesRepository>();
builder.Services.AddScoped<IDivisionExamRepository, DivisionExamRepository>();
builder.Services.AddScoped<IGradesRepository, GradesRepository>();
builder.Services.AddScoped<IAttendanceRepository, AttendanceRepository>();
builder.Services.AddHostedService<InscriptionRequestClosureService>();
builder.Services.AddHostedService<RegularityExpirationService>();
builder.Services.AddHostedService<NewsExpirationService>();

builder.Services.AddAuthorization();

builder.Services.AddCors(options =>
{
    options.AddPolicy("ReactPolicy", policy =>
    {
        policy.AllowAnyHeader().AllowAnyMethod();

        var isRunningOnRender = !string.IsNullOrWhiteSpace(builder.Configuration["RENDER"]);
        if (builder.Environment.IsDevelopment() && !isRunningOnRender)
        {
            policy.AllowAnyOrigin();
            return;
        }

        policy.WithOrigins("https://ispt-project-frontend.vercel.app");
    });
});

System.Text.Encoding.RegisterProvider(System.Text.CodePagesEncodingProvider.Instance);

var app = builder.Build();

app.UseCors("ReactPolicy");

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{

}

//app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();