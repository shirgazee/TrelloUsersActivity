using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Tasks;

partial class Program
{
    static async Task Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;

            // --- Environment variables ---
            var apiKey = Environment.GetEnvironmentVariable("TRELLO_KEY");
            var apiToken = Environment.GetEnvironmentVariable("TRELLO_TOKEN");
            var telegramBotToken = Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN");
            var telegramChatId = Environment.GetEnvironmentVariable("TELEGRAM_CHAT_ID");
            var workspaceId = Environment.GetEnvironmentVariable("TRELLO_WORKSPACE_ID") ?? "cbackenddev";

            if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(apiToken))
            {
                Console.Error.WriteLine("ERROR: TRELLO_KEY and TRELLO_TOKEN environment variables must be set.");
                Environment.Exit(1);
            }

            if (string.IsNullOrWhiteSpace(telegramBotToken) || string.IsNullOrWhiteSpace(telegramChatId))
            {
                Console.Error.WriteLine("ERROR: TELEGRAM_BOT_TOKEN and TELEGRAM_CHAT_ID environment variables must be set.");
                Environment.Exit(1);
            }

            var http = new HttpClient
            {
                BaseAddress = new Uri("https://api.trello.com/1/")
            };

            var jsonContext = AppJsonContext.Default;

            var report = new StringBuilder();
            report.AppendLine($"<b>Trello Workspace Activity Report</b>");
            report.AppendLine($"<b>Workspace:</b> {EscapeHtml(workspaceId)}");
            report.AppendLine($"<b>Date:</b> {DateTimeOffset.UtcNow:yyyy-MM-dd HH:mm} UTC");
            report.AppendLine();

            // 1. Boards
            var boards = await GetWorkspaceBoardsAsync(http, apiKey, apiToken, workspaceId, jsonContext);
            Console.WriteLine($"Boards in workspace {workspaceId}: {boards.Count}");
            report.AppendLine($"<b>Boards:</b> {boards.Count}");

            // 2. Members (including guests)
            var membersById = new Dictionary<string, TrelloMember>();

            foreach (var board in boards)
            {
                var boardMembers = await GetBoardMembersAsync(http, apiKey, apiToken, board.Id, jsonContext);
                Console.WriteLine($"Board '{board.Name}' ({board.Id}) members: {boardMembers.Count}");

                foreach (var m in boardMembers)
                {
                    if (!membersById.ContainsKey(m.Id))
                        membersById[m.Id] = m;
                }
            }

            Console.WriteLine($"Total unique members (including guests): {membersById.Count}");

            // 3. Activity per member
            var memberActivities = new List<(TrelloMember Member, DateTimeOffset? LastAction)>();

            foreach (var kvp in membersById)
            {
                var member = kvp.Value;
                var lastActionDate = await GetMemberLastActionDateAsync(http, apiKey, apiToken, member.Id, jsonContext);
                memberActivities.Add((member, lastActionDate));
            }

            // 4. All members report
            Console.WriteLine();
            Console.WriteLine("=== Все участники и гости ===");
            report.AppendLine($"<b>Все участники и гости ({memberActivities.Count}):</b>");

            foreach (var (member, lastAction) in memberActivities)
            {
                var activityStr = lastAction?.ToString("u") ?? "нет активности";
                Console.WriteLine($"  {member.FullName} (@{member.Username}) — последняя активность: {activityStr}");
                report.AppendLine($"  {EscapeHtml(member.FullName)} (@{EscapeHtml(member.Username)}) — {activityStr}");
            }

            // 5. Inactive members (7+ days)
            var threshold = DateTimeOffset.UtcNow.AddDays(-7);
            var inactive = memberActivities
                .Where(x => x.LastAction == null || x.LastAction.Value < threshold)
                .ToList();

            Console.WriteLine();
            Console.WriteLine($"=== Неактивны более 7 дней ({inactive.Count}) ===");
            report.AppendLine();
            report.AppendLine($"<b>Неактивны более 7 дней ({inactive.Count}):</b>");

            if (inactive.Count == 0)
            {
                Console.WriteLine("  (нет таких участников)");
                report.AppendLine("  (нет таких участников)");
            }
            else
            {
                foreach (var (member, lastAction) in inactive)
                {
                    var activityStr = lastAction?.ToString("u") ?? "нет активности";
                    Console.WriteLine($"  {member.FullName} (@{member.Username}) — последняя активность: {activityStr}");
                    report.AppendLine($"  {EscapeHtml(member.FullName)} (@{EscapeHtml(member.Username)}) — {activityStr}");
                }
            }

            // 6. Send to Telegram
            Console.WriteLine();
            Console.WriteLine("Sending report to Telegram...");

            try
            {
                using var telegramHttp = new HttpClient();
                await SendTelegramReportAsync(telegramHttp, telegramBotToken!, telegramChatId!, report.ToString());
                Console.WriteLine("Report sent to Telegram successfully.");
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"Failed to send Telegram report: {ex.Message}");
                Environment.Exit(2);
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Fatal error: {ex}");
            Environment.Exit(3);
        }
    }

    // --- DTOs ---

    public record TrelloBoard(
        string Id,
        string Name
    );

    public record TrelloMember(
        string Id,
        string Username,
        string FullName
    );

    public record TrelloAction(
        string Id,
        DateTimeOffset Date
    );

    public record TelegramSendMessage(
        [property: JsonPropertyName("chat_id")] string ChatId,
        [property: JsonPropertyName("text")] string Text,
        [property: JsonPropertyName("parse_mode")] string ParseMode
    );

    // --- JSON Source Generator (for PublishTrimmed compatibility) ---

    [JsonSerializable(typeof(List<TrelloBoard>))]
    [JsonSerializable(typeof(List<TrelloMember>))]
    [JsonSerializable(typeof(List<TrelloAction>))]
    [JsonSerializable(typeof(TelegramSendMessage))]
    [JsonSourceGenerationOptions(PropertyNameCaseInsensitive = true)]
    internal partial class AppJsonContext : JsonSerializerContext { }

    // --- Trello API helpers ---

    static async Task<List<TrelloBoard>> GetWorkspaceBoardsAsync(
        HttpClient http,
        string key,
        string token,
        string workspaceId,
        AppJsonContext jsonContext)
    {
        var url = $"organizations/{workspaceId}/boards?key={key}&token={token}&fields=id,name";

        using var resp = await http.GetAsync(url);
        resp.EnsureSuccessStatusCode();

        var boards = await resp.Content.ReadFromJsonAsync(jsonContext.ListTrelloBoard);
        return boards ?? new List<TrelloBoard>();
    }

    static async Task<List<TrelloMember>> GetBoardMembersAsync(
        HttpClient http,
        string key,
        string token,
        string boardId,
        AppJsonContext jsonContext)
    {
        var url = $"boards/{boardId}/members?key={key}&token={token}&fields=id,username,fullName";

        using var resp = await http.GetAsync(url);
        resp.EnsureSuccessStatusCode();

        var members = await resp.Content.ReadFromJsonAsync(jsonContext.ListTrelloMember);
        return members ?? new List<TrelloMember>();
    }

    static async Task<DateTimeOffset?> GetMemberLastActionDateAsync(
        HttpClient http,
        string key,
        string token,
        string memberId,
        AppJsonContext jsonContext)
    {
        var limit = 1000;
        string? before = null;
        DateTimeOffset? latest = null;

        while (true)
        {
            var url = $"members/{memberId}/actions?key={key}&token={token}&limit={limit}&filter=all";

            if (!string.IsNullOrEmpty(before))
                url += $"&before={Uri.EscapeDataString(before)}";

            using var resp = await http.GetAsync(url);
            resp.EnsureSuccessStatusCode();

            var actions = await resp.Content.ReadFromJsonAsync(jsonContext.ListTrelloAction);
            if (actions == null || actions.Count == 0)
                break;

            foreach (var a in actions)
            {
                if (latest == null || a.Date > latest.Value)
                    latest = a.Date;
            }

            var last = actions[^1];
            before = last.Id;

            if (actions.Count < limit)
                break;
        }

        return latest;
    }

    // --- Telegram helpers ---

    static string EscapeHtml(string text)
    {
        return text
            .Replace("&", "&amp;")
            .Replace("<", "&lt;")
            .Replace(">", "&gt;");
    }

    static async Task<bool> SendTelegramMessageAsync(
        HttpClient http,
        string botToken,
        string chatId,
        string text,
        string parseMode = "HTML")
    {
        var url = $"https://api.telegram.org/bot{botToken}/sendMessage";
        var payload = new TelegramSendMessage(chatId, text, parseMode);

        var json = JsonSerializer.Serialize(payload, AppJsonContext.Default.TelegramSendMessage);
        var content = new StringContent(json, Encoding.UTF8, "application/json");

        using var resp = await http.PostAsync(url, content);
        if (!resp.IsSuccessStatusCode)
        {
            var body = await resp.Content.ReadAsStringAsync();
            Console.Error.WriteLine($"Telegram API error {resp.StatusCode}: {body}");
            return false;
        }
        return true;
    }

    static async Task SendTelegramReportAsync(
        HttpClient http,
        string botToken,
        string chatId,
        string fullReport)
    {
        const int maxLength = 4096;

        if (fullReport.Length <= maxLength)
        {
            await SendTelegramMessageAsync(http, botToken, chatId, fullReport);
            return;
        }

        // Split by lines, accumulate chunks up to maxLength
        var lines = fullReport.Split('\n');
        var chunk = new StringBuilder();

        foreach (var line in lines)
        {
            if (chunk.Length + line.Length + 1 > maxLength)
            {
                if (chunk.Length > 0)
                {
                    await SendTelegramMessageAsync(http, botToken, chatId, chunk.ToString());
                    await Task.Delay(1000); // Telegram rate limit safety
                    chunk.Clear();
                }
            }
            chunk.AppendLine(line);
        }

        if (chunk.Length > 0)
        {
            await SendTelegramMessageAsync(http, botToken, chatId, chunk.ToString());
        }
    }
}
