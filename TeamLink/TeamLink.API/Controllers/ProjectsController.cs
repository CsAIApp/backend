using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using TeamLink.API.DTO;
using TeamLink.Core.Entities;
using TeamLink.Data;

namespace TeamLink.API.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProjectsController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly IConfiguration _configuration;

        public ProjectsController(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _configuration = configuration;
        }

        // Yönetici e-postaları: ortam değişkeni Admin__Emails (virgülle ayrılmış).
        // Tanımlı değilse TeamLink'in resmi hesabı yöneticidir.
        private bool IsAdmin()
        {
            var email = User.FindFirstValue(ClaimTypes.Email);
            if (string.IsNullOrEmpty(email)) return false;
            var admins = (_configuration["Admin:Emails"] ?? "teamlink.contact@gmail.com")
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return admins.Contains(email, StringComparer.OrdinalIgnoreCase);
        }

        private static readonly string[] AllowedSeeking = { "project", "company", "hackathon" };

        private static ProjectDto ToDto(Project p) => new ProjectDto
        {
            Id = p.Id,
            Title = p.Title,
            Description = p.Description,
            OwnerId = p.OwnerId,
            OwnerName = p.Owner?.FullName ?? p.Owner?.UserName ?? "İsimsiz",
            CreatedAt = p.CreatedAt,
            Budget = p.Budget,
            Category = p.Category,
            Technologies = p.Technologies,
            CandidateQuestions = p.CandidateQuestions,
            ExternalLink = p.ExternalLink,
            SeekingType = p.SeekingType,
            Roles = p.Roles
        };

        // GET: api/projects?seeking=company
        // Tüm aktif ilanları getirir. Herkes görebilir (Authorize yok).
        [HttpGet]
        public async Task<ActionResult<IEnumerable<ProjectDto>>> GetProjects([FromQuery] string? seeking)
        {
            var query = _context.Projects
                .Include(p => p.Owner)
                .Where(p => p.IsActive);

            if (!string.IsNullOrWhiteSpace(seeking))
                query = query.Where(p => p.SeekingType == seeking);

            var projects = await query
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return Ok(projects.Select(ToDto));
        }

        // GET: api/projects/mine — giriş yapan kişinin kendi projeleri
        [Authorize]
        [HttpGet("mine")]
        public async Task<ActionResult<IEnumerable<ProjectDto>>> GetMyProjects()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var projects = await _context.Projects
                .Include(p => p.Owner)
                .Where(p => p.OwnerId == userId)
                .OrderByDescending(p => p.CreatedAt)
                .ToListAsync();

            return Ok(projects.Select(ToDto));
        }

        // GET: api/projects/{id}
        [HttpGet("{id:int}")]
        public async Task<ActionResult<ProjectDto>> GetProject(int id)
        {
            var project = await _context.Projects
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (project == null)
            {
                return NotFound(new { message = "Proje bulunamadı." });
            }

            return Ok(ToDto(project));
        }

        // POST: api/projects
        // Yeni ilan ekler. SADECE GİRİŞ YAPANLAR (Kilitli).
        [Authorize]
        [HttpPost]
        public async Task<ActionResult<ProjectDto>> CreateProject(CreateProjectDto request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var seeking = string.IsNullOrWhiteSpace(request.SeekingType) ? "project" : request.SeekingType;
            if (!AllowedSeeking.Contains(seeking))
                return BadRequest(new { message = "Geçersiz arama türü." });

            var project = new Project
            {
                Title = request.Title,
                Description = request.Description,
                OwnerId = userId,
                CreatedAt = DateTime.UtcNow,
                Budget = request.Budget,
                Category = request.Category,
                Technologies = request.Technologies ?? new List<string>(),
                CandidateQuestions = request.CandidateQuestions ?? new List<string>(),
                ExternalLink = request.ExternalLink,
                SeekingType = seeking,
                Roles = request.Roles ?? new List<string>()
            };

            _context.Projects.Add(project);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Proje başarıyla oluşturuldu", projectId = project.Id });
        }

        // DELETE: api/projects/{id}
        // Projeyi ve ona gelen başvuruları siler. Sadece proje sahibi ya da yönetici.
        [Authorize]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteProject(int id)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var project = await _context.Projects.FindAsync(id);
            if (project == null) return NotFound(new { message = "Proje bulunamadı." });

            if (project.OwnerId != userId && !IsAdmin())
                return StatusCode(403, new { message = "Bu projeyi silme yetkiniz yok." });

            var applications = _context.Applications.Where(a => a.ProjectId == id);
            _context.Applications.RemoveRange(applications);
            _context.Projects.Remove(project);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Proje silindi." });
        }
    }
}
