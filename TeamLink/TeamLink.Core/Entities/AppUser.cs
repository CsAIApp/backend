using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Identity;

namespace TeamLink.Core.Entities
{
    public class AppUser : IdentityUser
    {
        public string FullName { get; set; } = "**";
        public string? Title { get; set; }
        public string? Bio { get; set; }

        // Profil fotoğrafı: küçültülmüş "data:image/jpeg;base64,..." metni
        public string? AvatarUrl { get; set; }

        // Ne arıyor: "project" (projeye katılmak), "teammate" (ekip arkadaşı),
        // "company" (şirket için), "hackathon"
        public string? LookingFor { get; set; }

        // Kayıttan sonraki "Profilini oluştur" adımı tamamlandı mı?
        public bool ProfileCompleted { get; set; }
        public ICollection<Skill> Skills { get; set; } = new List<Skill>();
    }
}
