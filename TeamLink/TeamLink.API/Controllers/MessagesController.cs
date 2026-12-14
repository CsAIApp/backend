using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using TeamLink.Core.Entities;
using TeamLink.Data;

namespace TeamLink.API.Controllers
{
    // Birebir mesajlaşma. Uygulama yeni mesajları birkaç saniyede bir sorarak alır.
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class MessagesController : ControllerBase
    {
        private const int MaxContentLength = 2000;
        private readonly AppDbContext _context;

        public MessagesController(AppDbContext context)
        {
            _context = context;
        }

        // KONUŞMALARIM (GET: api/messages/conversations)
        // Mesajlaştığım her kişi için son mesaj ve okunmamış sayısı.
        [HttpGet("conversations")]
        public async Task<ActionResult<IEnumerable<ConversationDto>>> GetConversations()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var mine = await _context.Messages
                .Where(m => m.SenderId == userId || m.ReceiverId == userId)
                .OrderByDescending(m => m.SentAt)
                .Select(m => new
                {
                    OtherId = m.SenderId == userId ? m.ReceiverId : m.SenderId,
                    m.Content,
                    m.SentAt,
                    Unread = m.ReceiverId == userId && !m.IsRead
                })
                .Take(1000)
                .ToListAsync();

            var grouped = mine
                .GroupBy(m => m.OtherId)
                .Select(g => new
                {
                    OtherId = g.Key,
                    Last = g.First(),
                    Unread = g.Count(x => x.Unread)
                })
                .ToList();

            var ids = grouped.Select(g => g.OtherId).ToList();
            var people = await _context.Users
                .Where(u => ids.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.AvatarUrl })
                .ToDictionaryAsync(u => u.Id);

            var result = grouped
                .Where(g => people.ContainsKey(g.OtherId))
                .Select(g => new ConversationDto
                {
                    UserId = g.OtherId,
                    FullName = people[g.OtherId].FullName,
                    AvatarUrl = people[g.OtherId].AvatarUrl,
                    LastMessage = g.Last.Content,
                    LastAt = g.Last.SentAt,
                    Unread = g.Unread
                })
                .ToList();

            return Ok(result);
        }

        // BİR KİŞİYLE MESAJLAR (GET: api/messages/{userId}?after=2026-12-15T10:00:00Z)
        // Açıldığında o kişiden gelen mesajlar okundu sayılır.
        [HttpGet("{otherUserId}")]
        public async Task<ActionResult<IEnumerable<MessageDto>>> GetThread(string otherUserId, [FromQuery] DateTime? after)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var query = _context.Messages.Where(m =>
                (m.SenderId == userId && m.ReceiverId == otherUserId) ||
                (m.SenderId == otherUserId && m.ReceiverId == userId));

            if (after.HasValue)
            {
                var afterUtc = DateTime.SpecifyKind(after.Value.ToUniversalTime(), DateTimeKind.Utc);
                query = query.Where(m => m.SentAt > afterUtc);
            }

            var messages = await query
                .OrderBy(m => m.SentAt)
                .Take(500)
                .Select(m => new MessageDto
                {
                    Id = m.Id,
                    SenderId = m.SenderId,
                    ReceiverId = m.ReceiverId,
                    Content = m.Content,
                    SentAt = m.SentAt,
                    IsRead = m.IsRead
                })
                .ToListAsync();

            var unread = await _context.Messages
                .Where(m => m.SenderId == otherUserId && m.ReceiverId == userId && !m.IsRead)
                .ToListAsync();
            if (unread.Count > 0)
            {
                foreach (var m in unread) m.IsRead = true;
                await _context.SaveChangesAsync();
            }

            return Ok(messages);
        }

        // MESAJ GÖNDER (POST: api/messages)
        [HttpPost]
        public async Task<ActionResult<MessageDto>> Send([FromBody] SendMessageDto request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var content = request.Content?.Trim();
            if (string.IsNullOrEmpty(content))
                return BadRequest(new { message = "Mesaj boş olamaz." });
            if (content.Length > MaxContentLength)
                return BadRequest(new { message = $"Mesaj en fazla {MaxContentLength} karakter olabilir." });
            if (request.ReceiverId == userId)
                return BadRequest(new { message = "Kendinize mesaj gönderemezsiniz." });

            var receiverExists = await _context.Users.AnyAsync(u => u.Id == request.ReceiverId);
            if (!receiverExists) return NotFound(new { message = "Alıcı bulunamadı." });

            var message = new Message
            {
                SenderId = userId,
                ReceiverId = request.ReceiverId,
                Content = content,
                SentAt = DateTime.UtcNow
            };
            _context.Messages.Add(message);
            await _context.SaveChangesAsync();

            return Ok(new MessageDto
            {
                Id = message.Id,
                SenderId = message.SenderId,
                ReceiverId = message.ReceiverId,
                Content = message.Content,
                SentAt = message.SentAt,
                IsRead = false
            });
        }
    }

    public class SendMessageDto
    {
        public string ReceiverId { get; set; } = "";
        public string? Content { get; set; }
    }

    public class MessageDto
    {
        public int Id { get; set; }
        public string SenderId { get; set; } = "";
        public string ReceiverId { get; set; } = "";
        public string Content { get; set; } = "";
        public DateTime SentAt { get; set; }
        public bool IsRead { get; set; }
    }

    public class ConversationDto
    {
        public string UserId { get; set; } = "";
        public string FullName { get; set; } = "";
        public string? AvatarUrl { get; set; }
        public string LastMessage { get; set; } = "";
        public DateTime LastAt { get; set; }
        public int Unread { get; set; }
    }
}
