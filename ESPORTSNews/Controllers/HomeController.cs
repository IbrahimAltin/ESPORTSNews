using System.Diagnostics;
using ESPORTSNews.Data;
using ESPORTSNews.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Mvc;

namespace ESPORTSNews.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly AppDbContext _db;

        public HomeController(ILogger<HomeController> logger, AppDbContext db)
        {
            _logger = logger;
            _db = db;
        }

        public async Task<IActionResult> Index(CancellationToken ct)
        {
            // Ana sayfanın en üstündeki kaydırmalı haber şeridi
            ViewBag.News = await _db.NewsArticles.AsNoTracking().Include(n => n.Game).Where(n => !n.IsHidden)
                .OrderByDescending(n => n.PublishedAt).Take(12).ToListAsync(ct);
            // Öne çıkan etkinlikler (Faz 11a-5): yöneticinin seçtikleri; hiçbiri yoksa bölüm görünmez.
            ViewBag.Featured = await HttpContext.RequestServices.GetRequiredService<ESPORTSNews.Services.Community.EventsService>().FeaturedAsync(ct);
            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
