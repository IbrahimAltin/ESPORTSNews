using ESPORTSNews.Data;
using ESPORTSNews.Models;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;

namespace ESPORTSNews.Services
{
    public class UserService
    {
        private readonly AppDbContext _context;

        public UserService(AppDbContext context)
        {
            _context = context;
        }

        public async Task<User> Authenticate(string emailOrPhone, string password)
        {
            return await _context.Users
                                 .FirstOrDefaultAsync(u => (u.Email == emailOrPhone || u.PhoneNumber == emailOrPhone) && u.Password == password);
        }

        public async Task<string> Register(User user)
        {
            // Kullanıcı adı, e-posta ve telefon numarası benzersizlik kontrolleri
            if (await _context.Users.AnyAsync(u => u.Username == user.Username))
                return "Kullanıcı adı zaten kullanılıyor.";

            if (await _context.Users.AnyAsync(u => u.Email == user.Email))
                return "E-posta zaten kullanılıyor.";

            if (await _context.Users.AnyAsync(u => u.PhoneNumber == user.PhoneNumber))
                return "Telefon numarası zaten kullanılıyor.";

            user.EnrollmentDate = DateTime.Now;
            _context.Users.Add(user);
            await _context.SaveChangesAsync();
            return "Kayıt başarılı!";
        }
    }
}
