using Microsoft.AspNetCore.Mvc;
using ESPORTSNews.Models;
using ESPORTSNews.Services;
using System.Threading.Tasks;

namespace ESPORTSNews.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserService _userService;

        public AccountController(UserService userService)
        {
            _userService = userService;
        }

        public IActionResult Login()
        {
            return View();
        }

        // Giriş işlemi
        [HttpPost]
        public async Task<IActionResult> Login(string emailOrPhone, string password)
        {
            var authenticatedUser = await _userService.Authenticate(emailOrPhone, password);
            if (authenticatedUser == null)
            {
                ViewBag.ErrorMessage = L.T("E-posta, telefon numarası veya şifre hatalı.");
                return View();
            }

            TempData["SuccessMessage"] = L.T("Başarıyla hesaba giriş yapıldı!");
            HttpContext.Session.SetString("Username", authenticatedUser.Username); // Kullanıcı adını oturuma ekleyin

            return RedirectToAction("Index", "Home"); // Ana sayfaya yönlendir
        }

        // Kayıt sayfasını göster
        public IActionResult Register()
        {
            return View();
        }

        // Kayıt işlemi
        [HttpPost]
        public async Task<IActionResult> Register(string username, string fullName, string email, string phoneNumber, string password, string confirmPassword)
        {
            if (password != confirmPassword)
            {
                ViewBag.ErrorMessage = L.T("Şifreler uyuşmuyor.");
                return View();
            }

            if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password) || string.IsNullOrEmpty(email))
            {
                ViewBag.ErrorMessage = L.T("Kullanıcı adı, e-posta ve şifre boş olamaz.");
                return View();
            }

            var user = new User
            {
                Username = username,
                FullName = fullName,
                Email = email,
                PhoneNumber = phoneNumber,
                EnrollmentDate = DateTime.Now
            };

            var result = await _userService.Register(user, password); // Şifre servis içinde hash'lenir
            if (result != UserService.RegisterSuccess)
            {
                ViewBag.ErrorMessage = result;
                return View();
            }

            return RedirectToAction("Login"); // Giriş sayfasına yönlendir
        }

        // Çıkış işlemi
        public IActionResult Logout()
        {
            HttpContext.Session.Clear(); // Oturumu temizleyin
            return RedirectToAction("Index", "Home"); // Ana sayfaya yönlendir
        }
    }
}
