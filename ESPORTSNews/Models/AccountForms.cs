namespace ESPORTSNews.Models
{
    /// <summary>Giriş formu: e-posta, kullanıcı adı ya da telefon + şifre.</summary>
    public class LoginForm
    {
        public string? Identifier { get; set; }
        public string? ReturnUrl { get; set; }
        public string? Error { get; set; }
    }

    /// <summary>Kayıt formu. Şifre alanları hatada geri doldurulmaz.</summary>
    public class RegisterForm
    {
        public string? Username { get; set; }
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public string? Password { get; set; }
        public string? ConfirmPassword { get; set; }
        public bool Consent { get; set; }
        public string? ReturnUrl { get; set; }
        public Dictionary<string, string> Errors { get; set; } = new();
    }
}
