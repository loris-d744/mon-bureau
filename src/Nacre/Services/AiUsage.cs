using System.Globalization;
using System.Net.Http;
using System.Text;
using System.Text.Json;

namespace Nacre.Services;

/// <summary>Tokens d'une journée.</summary>
public struct TokenDay
{
    public long Input, Output, CacheWrite, CacheRead;
    public readonly long Total => Input + Output + CacheWrite + CacheRead;
    public void Add(TokenDay o) { Input += o.Input; Output += o.Output; CacheWrite += o.CacheWrite; CacheRead += o.CacheRead; }
}

/// <summary>Ce que le widget « Consommation IA » affiche.</summary>
public sealed class UsageReport
{
    public Dictionary<DateTime, TokenDay> Days { get; } = new();
    public Dictionary<string, long> Models { get; } = new();
    /// <summary>Dépenses en dollars, quand le service les donne.</summary>
    public double? CostToday, CostMonth, Limit;
    public bool TokensKnown = true;
    public string? Error;

    public TokenDay Day(DateTime d) => Days.TryGetValue(d.Date, out var t) ? t : default;
    public TokenDay Range(int days)
    {
        var sum = new TokenDay();
        for (int i = 0; i < days; i++) sum.Add(Day(DateTime.Today.AddDays(-i)));
        return sum;
    }
}

/// <summary>
/// Lit la consommation de tokens des IA compatibles :
/// - Claude Code et Codex : directement dans leurs journaux sur ce PC (aucune clé, rien n'est envoyé) ;
/// - API Anthropic et API OpenAI : rapports d'usage de l'organisation (clé « admin ») ;
/// - OpenRouter : crédits dépensés (clé normale).
/// Les clés restent dans settings.json (%APPDATA%), elles ne partent que vers le service concerné.
/// </summary>
public static class AiUsage
{
    public static readonly (string id, string name, bool needsKey, string keyHint)[] Sources =
    {
        ("claude-code", "Claude Code (sur ce PC)", false, ""),
        ("codex", "Codex (sur ce PC)", false, ""),
        ("anthropic", "API Anthropic", true, "Clé admin (sk-ant-admin…) — Console Claude > Paramètres > Clés admin"),
        ("openai", "API OpenAI", true, "Clé admin (sk-admin-…) — platform.openai.com > Paramètres > Clés admin"),
        ("openrouter", "OpenRouter", true, "Clé API OpenRouter (sk-or-…)"),
    };

    public static string NameOf(string id) => Sources.FirstOrDefault(s => s.id == id).name ?? id;

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(20) };

    public static Task<UsageReport> LoadAsync(string source, string? key) => source switch
    {
        "claude-code" => Task.Run(ReadClaudeCode),
        "codex" => Task.Run(ReadCodex),
        "anthropic" => AnthropicAsync(key ?? ""),
        "openai" => OpenAiAsync(key ?? ""),
        "openrouter" => OpenRouterAsync(key ?? ""),
        _ => Task.FromResult(new UsageReport { Error = "Source inconnue" }),
    };

    // ======================================================== journaux locaux (lecture au fil de l'eau)

    /// <summary>Ce qui a déjà été lu dans chaque journal : on ne relit que la fin ajoutée depuis.</summary>
    private sealed class FileState
    {
        public long Offset;
        public readonly HashSet<string> Seen = new();
        public readonly Dictionary<DateTime, TokenDay> Days = new();
        public readonly Dictionary<string, long> Models = new();
    }

    private static readonly Dictionary<string, FileState> _files = new(StringComparer.OrdinalIgnoreCase);
    private static readonly object _lock = new();
    /// <summary>Le morceau de ligne en attente (réutilisé d'une lecture à l'autre) ; au-delà de MaxLine, la ligne est sautée.</summary>
    private static MemoryStream _pending = new();
    private const int MaxLine = 2 * 1024 * 1024;

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static UsageReport ReadClaudeCode()
    {
        var root = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR") is { Length: > 0 } c ? c : Path.Combine(Home, ".claude");
        return ReadLogs(Path.Combine(root, "projects"), "*.jsonl", ParseClaudeLine, "Aucun journal de Claude Code sur ce PC.");
    }

    private static UsageReport ReadCodex()
    {
        var root = Environment.GetEnvironmentVariable("CODEX_HOME") is { Length: > 0 } c ? c : Path.Combine(Home, ".codex");
        return ReadLogs(Path.Combine(root, "sessions"), "*.jsonl", ParseCodexLine, "Aucun journal de Codex sur ce PC.");
    }

    private static UsageReport ReadLogs(string dir, string pattern, Action<ReadOnlyMemory<byte>, FileState> parse, string missing)
    {
        var report = new UsageReport();
        if (!Directory.Exists(dir)) { report.Error = missing; return report; }
        var since = DateTime.Now.AddDays(-32);
        lock (_lock)
        {
            foreach (var f in Directory.EnumerateFiles(dir, pattern, new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true }))
            {
                try
                {
                    var info = new FileInfo(f);
                    if (info.LastWriteTime < since) continue;
                    if (!_files.TryGetValue(f, out var st)) _files[f] = st = new FileState();
                    if (info.Length < st.Offset) { _files[f] = st = new FileState(); } // fichier réécrit
                    if (info.Length > st.Offset)
                    {
                        // Par petits morceaux réutilisés (rien de gros en mémoire, même pour d'énormes journaux) ;
                        // seulement les lignes complètes : la dernière est peut-être en cours d'écriture.
                        // Les lignes géantes (images, gros fichiers lus) sont sautées : les comptes de tokens sont dans des lignes courtes.
                        using var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1, FileOptions.SequentialScan);
                        fs.Position = st.Offset;
                        var buf = System.Buffers.ArrayPool<byte>.Shared.Rent(64 * 1024);
                        try
                        {
                            _pending.SetLength(0);
                            long lineBytes = 0;
                            bool tooLong = false;
                            int n;
                            while ((n = fs.Read(buf, 0, 64 * 1024)) > 0)
                            {
                                int start = 0;
                                for (int i = 0; i < n; i++)
                                {
                                    if (buf[i] != (byte)'\n') continue;
                                    if (!tooLong)
                                    {
                                        var line = new ReadOnlyMemory<byte>(buf, start, i - start);
                                        if (_pending.Length > 0) { _pending.Write(line.Span); line = new ReadOnlyMemory<byte>(_pending.GetBuffer(), 0, (int)_pending.Length); }
                                        // Lu directement depuis les octets (pas de copie en texte)
                                        if (line.Span.IndexOf("_tokens"u8) >= 0) parse(line, st);
                                    }
                                    st.Offset += lineBytes + (i - start) + 1;
                                    lineBytes = 0; tooLong = false;
                                    _pending.SetLength(0);
                                    start = i + 1;
                                }
                                if (start < n)
                                {
                                    int rest = n - start;
                                    lineBytes += rest;
                                    if (!tooLong && _pending.Length + rest > MaxLine) { tooLong = true; _pending.SetLength(0); }
                                    if (!tooLong) _pending.Write(buf, start, rest);
                                }
                            }
                        }
                        finally { System.Buffers.ArrayPool<byte>.Shared.Return(buf); }
                        // Une ligne en cours d'écriture devenue géante : on ne la garde pas en mémoire
                        if (_pending.Capacity > 2 * MaxLine) _pending = new MemoryStream();
                    }
                    foreach (var (d, t) in st.Days) { var cur = report.Day(d); cur.Add(t); report.Days[d] = cur; }
                    foreach (var (m, n) in st.Models) report.Models[m] = report.Models.GetValueOrDefault(m) + n;
                }
                catch { }
            }
        }
        return report;
    }

    private static long L(JsonElement e, string name) => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;

    private static DateTime? Stamp(JsonElement root) =>
        root.TryGetProperty("timestamp", out var ts) && DateTime.TryParse(ts.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t)
            ? t.ToLocalTime().Date : null;

    /// <summary>Une réponse de Claude dans un journal de Claude Code (comptée une seule fois, même si elle est découpée).</summary>
    private static void ParseClaudeLine(ReadOnlyMemory<byte> line, FileState st)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var r = doc.RootElement;
            if (!r.TryGetProperty("message", out var msg) || msg.ValueKind != JsonValueKind.Object || !msg.TryGetProperty("usage", out var u)) return;
            var model = msg.TryGetProperty("model", out var m) ? m.GetString() ?? "" : "";
            if (model.StartsWith('<')) return; // messages fabriqués par Claude Code, pas facturés
            var id = (msg.TryGetProperty("id", out var mid) ? mid.GetString() : null) + ":" + (r.TryGetProperty("requestId", out var rid) ? rid.GetString() : null);
            if (id.Length > 1 && !st.Seen.Add(id)) return;
            if (Stamp(r) is not DateTime day) return;
            var t = new TokenDay
            {
                Input = L(u, "input_tokens"), Output = L(u, "output_tokens"),
                CacheWrite = L(u, "cache_creation_input_tokens"), CacheRead = L(u, "cache_read_input_tokens"),
            };
            var cur = st.Days.GetValueOrDefault(day);
            cur.Add(t);
            st.Days[day] = cur;
            if (model.Length > 0) st.Models[model] = st.Models.GetValueOrDefault(model) + t.Total;
        }
        catch { }
    }

    /// <summary>Un relevé « token_count » d'un journal de Codex (les tokens du dernier échange).</summary>
    private static void ParseCodexLine(ReadOnlyMemory<byte> line, FileState st)
    {
        try
        {
            using var doc = JsonDocument.Parse(line);
            var r = doc.RootElement;
            if (!r.TryGetProperty("payload", out var p) || p.ValueKind != JsonValueKind.Object) return;
            if (!p.TryGetProperty("type", out var ty) || ty.GetString() != "token_count") return;
            if (!p.TryGetProperty("info", out var info) || info.ValueKind != JsonValueKind.Object || !info.TryGetProperty("last_token_usage", out var u)) return;
            if (Stamp(r) is not DateTime day) return;
            long cached = L(u, "cached_input_tokens");
            var t = new TokenDay { Input = Math.Max(0, L(u, "input_tokens") - cached), CacheRead = cached, Output = L(u, "output_tokens") };
            var cur = st.Days.GetValueOrDefault(day);
            cur.Add(t);
            st.Days[day] = cur;
        }
        catch { }
    }

    // ======================================================== services en ligne

    private static async Task<JsonDocument> GetJsonAsync(string url, Action<HttpRequestMessage> auth)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, url);
        req.Headers.UserAgent.ParseAdd("Nacre");
        auth(req);
        using var resp = await Http.SendAsync(req);
        var body = await resp.Content.ReadAsStringAsync();
        if (!resp.IsSuccessStatusCode)
            throw new HttpRequestException((int)resp.StatusCode switch
            {
                401 or 403 => T("Clé refusée (il faut une clé admin pour ce service)."),
                429 => T("Trop de demandes, nouvel essai plus tard."),
                _ => T("Erreur {0} du service.", (int)resp.StatusCode),
            });
        return JsonDocument.Parse(body);
    }

    private static string Iso(DateTime utc) => utc.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture);

    /// <summary>
    /// Rapport d'usage de l'API Anthropic (Admin API, /v1/organizations/usage_report/messages) :
    /// les 31 derniers jours par jour, puis aujourd'hui heure par heure (environ 30 min de retard).
    /// </summary>
    private static async Task<UsageReport> AnthropicAsync(string key)
    {
        var report = new UsageReport();
        if (key.Length == 0) { report.Error = "Clé manquante"; return report; }
        void Auth(HttpRequestMessage r) { r.Headers.Add("x-api-key", key); r.Headers.Add("anthropic-version", "2023-06-01"); }
        var todayUtc = DateTime.UtcNow.Date;
        try
        {
            await Fill($"https://api.anthropic.com/v1/organizations/usage_report/messages?starting_at={Iso(todayUtc.AddDays(-31))}&ending_at={Iso(todayUtc)}&bucket_width=1d&limit=31");
            await Fill($"https://api.anthropic.com/v1/organizations/usage_report/messages?starting_at={Iso(todayUtc)}&bucket_width=1h&limit=24");
        }
        catch (Exception ex) { report.Error = ex is HttpRequestException ? ex.Message : "Service injoignable (pas de connexion ?)"; }
        return report;

        async Task Fill(string url)
        {
            string? page = null;
            for (int guard = 0; guard < 10; guard++)
            {
                using var doc = await GetJsonAsync(page == null ? url : url + "&page=" + Uri.EscapeDataString(page), Auth);
                var root = doc.RootElement;
                if (root.TryGetProperty("data", out var data))
                    foreach (var bucket in data.EnumerateArray())
                    {
                        if (!bucket.TryGetProperty("starting_at", out var sa) || !DateTime.TryParse(sa.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var start)) continue;
                        var day = start.ToLocalTime().Date;
                        var cur = report.Day(day);
                        if (bucket.TryGetProperty("results", out var results))
                            foreach (var res in results.EnumerateArray())
                            {
                                long write = 0;
                                if (res.TryGetProperty("cache_creation", out var cc)) write = L(cc, "ephemeral_5m_input_tokens") + L(cc, "ephemeral_1h_input_tokens");
                                cur.Add(new TokenDay { Input = L(res, "uncached_input_tokens"), Output = L(res, "output_tokens"), CacheWrite = write, CacheRead = L(res, "cache_read_input_tokens") });
                            }
                        report.Days[day] = cur;
                    }
                if (root.TryGetProperty("has_more", out var more) && more.ValueKind == JsonValueKind.True && root.TryGetProperty("next_page", out var np) && np.GetString() is string next)
                    page = next;
                else break;
            }
        }
    }

    /// <summary>Usage et coûts de l'organisation OpenAI (/v1/organization/usage/completions et /costs).</summary>
    private static async Task<UsageReport> OpenAiAsync(string key)
    {
        var report = new UsageReport();
        if (key.Length == 0) { report.Error = "Clé manquante"; return report; }
        void Auth(HttpRequestMessage r) => r.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key);
        long start = new DateTimeOffset(DateTime.UtcNow.Date.AddDays(-30)).ToUnixTimeSeconds();
        try
        {
            using (var doc = await GetJsonAsync($"https://api.openai.com/v1/organization/usage/completions?start_time={start}&bucket_width=1d&limit=31", Auth))
                foreach (var b in doc.RootElement.GetProperty("data").EnumerateArray())
                {
                    var day = DateTimeOffset.FromUnixTimeSeconds(L(b, "start_time")).LocalDateTime.Date;
                    var cur = report.Day(day);
                    foreach (var res in b.GetProperty("results").EnumerateArray())
                    {
                        long cached = L(res, "input_cached_tokens");
                        cur.Add(new TokenDay { Input = Math.Max(0, L(res, "input_tokens") - cached), CacheRead = cached, Output = L(res, "output_tokens") });
                    }
                    report.Days[day] = cur;
                }
            try
            {
                using var costs = await GetJsonAsync($"https://api.openai.com/v1/organization/costs?start_time={start}&bucket_width=1d&limit=31", Auth);
                double month = 0, today = 0;
                foreach (var b in costs.RootElement.GetProperty("data").EnumerateArray())
                {
                    var day = DateTimeOffset.FromUnixTimeSeconds(L(b, "start_time")).LocalDateTime.Date;
                    foreach (var res in b.GetProperty("results").EnumerateArray())
                        if (res.TryGetProperty("amount", out var a) && a.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number)
                        {
                            if (day.Month == DateTime.Today.Month && day.Year == DateTime.Today.Year) month += v.GetDouble();
                            if (day == DateTime.Today) today += v.GetDouble();
                        }
                }
                report.CostMonth = month;
                report.CostToday = today;
            }
            catch { /* les coûts sont un plus */ }
        }
        catch (Exception ex) { report.Error = ex is HttpRequestException ? ex.Message : "Service injoignable (pas de connexion ?)"; }
        return report;
    }

    /// <summary>Crédits OpenRouter dépensés (/api/v1/key) : OpenRouter ne donne pas les tokens par jour.</summary>
    private static async Task<UsageReport> OpenRouterAsync(string key)
    {
        var report = new UsageReport { TokensKnown = false };
        if (key.Length == 0) { report.Error = "Clé manquante"; return report; }
        try
        {
            using var doc = await GetJsonAsync("https://openrouter.ai/api/v1/key", r => r.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", key));
            var d = doc.RootElement.GetProperty("data");
            double? D(string n) => d.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
            report.CostToday = D("usage_daily");
            report.CostMonth = D("usage_monthly") ?? D("usage");
            report.Limit = D("limit");
        }
        catch (Exception ex) { report.Error = ex is HttpRequestException ? ex.Message : "Service injoignable (pas de connexion ?)"; }
        return report;
    }

    /// <summary>1 234 → « 1,2 k » ; 3 400 000 → « 3,4 M ».</summary>
    public static string Short(long n) => n switch
    {
        >= 1_000_000_000 => (n / 1e9).ToString("0.##", Nacre.Services.L.Culture) + " " + T("Md"),
        >= 1_000_000 => (n / 1e6).ToString("0.#", Nacre.Services.L.Culture) + " M",
        >= 1_000 => (n / 1e3).ToString("0.#", Nacre.Services.L.Culture) + " k",
        _ => n.ToString(),
    };
}
