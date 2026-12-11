using ESPORTSNews.Models.Esports;

namespace ESPORTSNews.Services.Esports
{
    /// <summary>
    /// Bir arama sonucunun hangi alanla eşleştiğini kullanıcıya anlatan kısa metni üretir
    /// (ör. "Oyuncu adıyla eşleşti: b1t"). Veritabanı sorgusuyla aynı alanlara bakar.
    /// </summary>
    public static class SearchMatch
    {
        private const int MaxNames = 3;

        public static string? ForTeam(Team t, string? query)
        {
            var q = Normalize(query);
            if (q == null) return null;
            if (Has(t.Name, q)) return L.T("Takım adıyla eşleşti");
            if (Has(t.Acronym, q)) return L.T("Kısaltmayla eşleşti: {0}", t.Acronym);
            if (t.Organization != null && Has(t.Organization.Name, q)) return L.T("Organizasyon adıyla eşleşti: {0}", t.Organization.Name);

            var people = t.Roster.Where(r => r.EndDate == null && r.Person != null && Has(r.Person.Nickname, q)).ToList();
            if (people.Count > 0)
            {
                var names = Names(people.Select(r => r.Person.Nickname));
                var label = people.All(r => r.Role is RosterRole.Player or RosterRole.Substitute) ? L.Key("Oyuncu adıyla eşleşti: {0}")
                          : people.All(r => r.Role is RosterRole.Coach or RosterRole.AssistantCoach) ? L.Key("Koç adıyla eşleşti: {0}")
                          : L.Key("Kadrodaki bir isimle eşleşti: {0}");
                return L.T(label, names);
            }

            var alias = Token(t.SearchAliases, q);
            if (alias != null) return L.T("Bilinen adıyla eşleşti: {0}", alias);
            return null;
        }

        public static string? ForTournament(Tournament t, string? query)
        {
            var q = Normalize(query);
            if (q == null) return null;
            if (Has(t.Name, q)) return L.T("Turnuva adıyla eşleşti");
            if (Has(t.LeagueName, q)) return L.T("Lig adıyla eşleşti: {0}", t.LeagueName);
            if (Has(t.SerieName, q)) return L.T("Seri adıyla eşleşti: {0}", t.SerieName);

            var teams = t.Matches.SelectMany(m => m.Opponents).Select(o => o.Team).Where(team => team != null && Has(team.Name, q))
                .Select(team => team.Name);
            var names = Names(teams);
            return names.Length > 0 ? L.T("Takım adıyla eşleşti: {0}", names) : null;
        }

        public static string? ForPerson(Person p, string? query)
        {
            var q = Normalize(query);
            if (q == null) return null;
            if (Has(p.Nickname, q)) return L.T("Takma adıyla eşleşti");
            if (Has(p.FullName, q) || Has(p.FirstName, q) || Has(p.LastName, q)) return L.T("Gerçek adıyla eşleşti: {0}", p.FullName);
            return null;
        }

        private static string? Normalize(string? query)
        {
            var q = string.Join(' ', (query ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries));
            return q.Length == 0 ? null : q;
        }

        private static bool Has(string? value, string q) =>
            !string.IsNullOrEmpty(value) && value.Contains(q, StringComparison.CurrentCultureIgnoreCase);

        private static string? Token(string? value, string q) =>
            value?.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault(w => Has(w, q))
            ?? (Has(value, q) ? value : null);

        private static string Names(IEnumerable<string> names)
        {
            var list = names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            return list.Count <= MaxNames ? string.Join(", ", list) : $"{string.Join(", ", list.Take(MaxNames))} +{list.Count - MaxNames}";
        }
    }
}
