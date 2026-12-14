using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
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
    [Authorize]
    public class UsersController : ControllerBase
    {
        private readonly AppDbContext _context;

        public UsersController(AppDbContext context)
        {
            _context = context;
        }

        // ~500 KB'lık bir JPEG'in base64 hali
        private const int MaxAvatarLength = 700_000;
        public static readonly string[] AllowedLookingFor = { "project", "teammate", "company", "hackathon" };

        // 1. KENDİ PROFİLİMİ GETİR (GET: api/users/me)
        [HttpGet("me")]
        public async Task<IActionResult> GetMyProfile()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var user = await _context.Users
                .Where(u => u.Id == userId)
                .Select(u => new
                {
                    u.Id,
                    u.Email,
                    u.UserName,
                    u.FullName,
                    u.Title,
                    u.Bio,
                    u.AvatarUrl,
                    u.LookingFor,
                    u.ProfileCompleted,
                    Skills = u.Skills.Select(s => s.Name).ToList()
                })
                .FirstOrDefaultAsync();

            if (user == null) return NotFound(new { message = "Kullanıcı bulunamadı." });

            return Ok(user);
        }

        // KULLANICILARI LİSTELE (GET: api/users?skill=React&lookingFor=project)
        // Ekip arkadaşı eşleşmesi için: giriş yapan kişi hariç, profilini tamamlamış herkes.
        [HttpGet]
        public async Task<ActionResult<IEnumerable<PublicUserDto>>> GetUsers([FromQuery] string? skill, [FromQuery] string? lookingFor)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var query = _context.Users
                .Where(u => u.Id != userId && u.ProfileCompleted);

            if (!string.IsNullOrWhiteSpace(lookingFor))
                query = query.Where(u => u.LookingFor == lookingFor);

            if (!string.IsNullOrWhiteSpace(skill))
            {
                var s = skill.ToLower();
                query = query.Where(u => u.Skills.Any(k => k.Name.ToLower() == s));
            }

            var users = await query
                .OrderBy(u => u.FullName)
                .Take(100)
                .Select(u => new PublicUserDto
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    Title = u.Title,
                    Bio = u.Bio,
                    AvatarUrl = u.AvatarUrl,
                    LookingFor = u.LookingFor,
                    Skills = u.Skills.Select(k => k.Name).ToList()
                })
                .ToListAsync();

            return Ok(users);
        }

        // BİR KULLANICININ PROFİLİ (GET: api/users/{id})
        [HttpGet("{id}")]
        public async Task<ActionResult<PublicUserDto>> GetUser(string id)
        {
            var user = await _context.Users
                .Where(u => u.Id == id)
                .Select(u => new PublicUserDto
                {
                    Id = u.Id,
                    FullName = u.FullName,
                    Title = u.Title,
                    Bio = u.Bio,
                    AvatarUrl = u.AvatarUrl,
                    LookingFor = u.LookingFor,
                    Skills = u.Skills.Select(k => k.Name).ToList()
                })
                .FirstOrDefaultAsync();

            if (user == null) return NotFound(new { message = "Kullanıcı bulunamadı." });
            return Ok(user);
        }

        // 2. PROFİL GÜNCELLE (PUT: api/users/me)
        [HttpPut("me")]
        public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = await _context.Users
                .Include(u => u.Skills)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return NotFound(new { message = "Kullanıcı bulunamadı." });

            if (request.AvatarUrl != null && request.AvatarUrl.Length > 0)
            {
                if (!request.AvatarUrl.StartsWith("data:image/") || request.AvatarUrl.Length > MaxAvatarLength)
                    return BadRequest(new { message = "Fotoğraf geçersiz ya da çok büyük (en fazla ~500 KB)." });
            }

            if (request.LookingFor != null && !AllowedLookingFor.Contains(request.LookingFor))
                return BadRequest(new { message = "Geçersiz arama türü." });

            // Gelen verileri güncelle. Gönderilmeyen (null) alanlar olduğu gibi kalır.
            if (!string.IsNullOrWhiteSpace(request.FullName)) user.FullName = request.FullName.Trim();
            if (request.Title != null) user.Title = request.Title;
            if (request.Bio != null) user.Bio = request.Bio;
            if (request.AvatarUrl != null) user.AvatarUrl = request.AvatarUrl.Length == 0 ? null : request.AvatarUrl;
            if (request.LookingFor != null) user.LookingFor = request.LookingFor;

            // Skills güncellemesi
            if (request.Skills != null)
            {
                // Mevcut skill ilişkilerini temizle
                user.Skills.Clear();

                foreach (var skillName in request.Skills
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(20))
                {
                    // Veritabanında bu isimle skill var mı?
                    var skill = await _context.Skills
                        .FirstOrDefaultAsync(s => s.Name.ToLower() == skillName.ToLower());

                    if (skill == null)
                    {
                        // Yoksa yeni skill oluştur
                        skill = new Skill { Name = skillName };
                        _context.Skills.Add(skill);
                    }

                    user.Skills.Add(skill);
                }
            }

            user.ProfileCompleted = !string.IsNullOrWhiteSpace(user.FullName)
                && user.FullName != "**"
                && !string.IsNullOrWhiteSpace(user.Title)
                && user.Skills.Count > 0;

            await _context.SaveChangesAsync();

            return Ok(new { message = "Profil başarıyla güncellendi!", profileCompleted = user.ProfileCompleted });
        }

        // 3. PROFİLİME YETENEK EKLE (POST: api/users/me/skills)
        [HttpPost("me/skills")]
        public async Task<IActionResult> AddSkillToProfile([FromBody] AddUserSkillDto request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var user = await _context.Users
                .Include(u => u.Skills)
                .FirstOrDefaultAsync(u => u.Id == userId);

            if (user == null) return NotFound();

            var skill = await _context.Skills.FindAsync(request.SkillId);
            if (skill == null) return NotFound("Böyle bir yetenek bulunamadı.");

            if (user.Skills.Any(s => s.Id == request.SkillId))
                return BadRequest("Bu yetenek zaten profilinizde ekli.");

            user.Skills.Add(skill);
            await _context.SaveChangesAsync();

            return Ok(new { message = $"{skill.Name} profilinize eklendi." });
        }
    }

    // DTO Sınıfı Controller'ın DIŞINDA ama Namespace'in İÇİNDE olmalı
    public class UpdateProfileDto
    {
        public string? FullName { get; set; }
        public string? Title { get; set; }
        public string? Bio { get; set; }
        public List<string>? Skills { get; set; }
        // "data:image/jpeg;base64,..." ya da silmek için boş metin
        public string? AvatarUrl { get; set; }
        public string? LookingFor { get; set; }
    }

    public class PublicUserDto
    {
        public string Id { get; set; } = "";
        public string FullName { get; set; } = "";
        public string? Title { get; set; }
        public string? Bio { get; set; }
        public string? AvatarUrl { get; set; }
        public string? LookingFor { get; set; }
        public List<string> Skills { get; set; } = new();
    }
}