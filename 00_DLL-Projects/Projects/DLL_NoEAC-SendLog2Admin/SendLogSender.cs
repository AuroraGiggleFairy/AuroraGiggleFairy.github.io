using System;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;

public static class SendLogSender
{
    public const string StatusIdle = "xuiAGFSendLogStatusIdle";
    public const string StatusSending = "xuiAGFSendLogStatusSending";
    public const string StatusOk = "xuiAGFSendLogStatusOk";
    public const string StatusFail = "xuiAGFSendLogStatusFail";
    public const string StatusNoRelay = "xuiAGFSendLogStatusNoRelay";
    public const string StatusNoLog = "xuiAGFSendLogStatusNoLog";

    const int DiscordMaxBytes = 8 * 1024 * 1024;
    static readonly Regex UsersWin = new Regex(@"([A-Za-z]:)[\\/]+Users[\\/]+[^\\/]+", RegexOptions.IgnoreCase);
    static readonly object Gate = new object();
    static int sending;

    public static bool IsSending
    {
        get { return sending != 0; }
    }

    public static string ReadRelayUrl()
    {
        string path = SendLog2Admin.RelayUrlPath();
        if (string.IsNullOrEmpty(path) || !File.Exists(path))
        {
            return "";
        }

        string url = File.ReadAllText(path).Trim();
        if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
            || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            if (url.IndexOf("discord.com/api/webhooks", StringComparison.OrdinalIgnoreCase) >= 0
                || url.IndexOf("discordapp.com/api/webhooks", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return "";
            }

            return url;
        }

        return "";
    }

    public static string PlayerName()
    {
        try
        {
            string name = GamePrefs.GetString(EnumGamePrefs.PlayerName);
            if (!string.IsNullOrEmpty(name))
            {
                return name.Trim();
            }
        }
        catch
        {
        }

        try
        {
            if (GameManager.Instance != null && GameManager.Instance.World != null)
            {
                EntityPlayerLocal local = GameManager.Instance.World.GetPrimaryPlayer();
                if (local != null && !string.IsNullOrEmpty(local.EntityName))
                {
                    return local.EntityName.Trim();
                }
            }
        }
        catch
        {
        }

        return "Player";
    }

    public static string FindLogPath()
    {
        try
        {
            string userDir = GameIO.GetUserGameDataDir();
            if (!string.IsNullOrEmpty(userDir))
            {
                string logs = Path.Combine(userDir, "logs");
                if (Directory.Exists(logs))
                {
                    string newest = null;
                    DateTime newestUtc = DateTime.MinValue;
                    string[] files = Directory.GetFiles(logs, "*.txt");
                    for (int i = 0; i < files.Length; i++)
                    {
                        string name = Path.GetFileName(files[i]);
                        if (name.IndexOf("output_log", StringComparison.OrdinalIgnoreCase) < 0)
                        {
                            continue;
                        }

                        DateTime stamp = File.GetLastWriteTimeUtc(files[i]);
                        if (newest == null || stamp > newestUtc)
                        {
                            newest = files[i];
                            newestUtc = stamp;
                        }
                    }

                    if (newest != null)
                    {
                        return newest;
                    }
                }
            }
        }
        catch
        {
        }

        try
        {
            string console = Application.consoleLogPath;
            if (!string.IsNullOrEmpty(console) && File.Exists(console))
            {
                return console;
            }
        }
        catch
        {
        }

        try
        {
            string playerLog = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                "AppData",
                "LocalLow",
                "The Fun Pimps",
                "7 Days To Die",
                "Player.log");
            if (File.Exists(playerLog))
            {
                return playerLog;
            }
        }
        catch
        {
        }

        return "";
    }

    public static bool TryBeginSend(out string statusKey)
    {
        return TryBeginSend(out statusKey, "");
    }

    public static bool TryBeginSend(out string statusKey, string playerNote)
    {
        if (Interlocked.CompareExchange(ref sending, 1, 0) != 0)
        {
            statusKey = StatusSending;
            LogStatus(statusKey);
            return false;
        }

        string relayUrl = ReadRelayUrl();
        if (string.IsNullOrEmpty(relayUrl))
        {
            Interlocked.Exchange(ref sending, 0);
            statusKey = StatusNoRelay;
            LogStatus(statusKey);
            return false;
        }

        string logPath = FindLogPath();
        if (string.IsNullOrEmpty(logPath))
        {
            Interlocked.Exchange(ref sending, 0);
            statusKey = StatusNoLog;
            LogStatus(statusKey);
            return false;
        }

        statusKey = StatusSending;
        LogStatus(statusKey);
        string player = PlayerName();
        string note = SanitizeNote(playerNote);
        ThreadPool.QueueUserWorkItem(_ => RunSend(relayUrl, logPath, player, note));
        return true;
    }

    public static string TakeFinishedStatus()
    {
        lock (Gate)
        {
            string key = finishedStatus;
            finishedStatus = null;
            return key;
        }
    }

    static string finishedStatus;

    static void Finish(string statusKey)
    {
        lock (Gate)
        {
            finishedStatus = statusKey;
        }

        Interlocked.Exchange(ref sending, 0);
        LogStatus(statusKey);
    }

    static void LogStatus(string statusKey)
    {
        if (statusKey == StatusOk)
        {
            Log.Out("[SendLog2Admin] Sent to admin Discord.");
            return;
        }

        if (statusKey == StatusSending)
        {
            Log.Out("[SendLog2Admin] Sending...");
            return;
        }

        if (statusKey == StatusNoRelay)
        {
            UnityEngine.Debug.LogError("[SendLog2Admin] Relay URL is missing.");
            return;
        }

        if (statusKey == StatusNoLog)
        {
            UnityEngine.Debug.LogError("[SendLog2Admin] Could not find the game log.");
            return;
        }

        UnityEngine.Debug.LogError("[SendLog2Admin] Could not send the log.");
    }

    static void RunSend(string relayUrl, string logPath, string player, string note)
    {
        string workDir = null;
        try
        {
            DateTime now = DateTime.Now;
            string safePlayer = SafeFilePart(player);
            string stamp = now.ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
            string baseName = safePlayer + "_" + stamp;
            workDir = Path.Combine(Path.GetTempPath(), "AGF-SendLog2Admin-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(workDir);

            string sanitizedPath = Path.Combine(workDir, baseName + ".log");
            WriteSanitizedLog(logPath, sanitizedPath);

            string zipPath = workDir + ".zip";
            if (File.Exists(zipPath))
            {
                File.Delete(zipPath);
            }

            ZipFile.CreateFromDirectory(workDir, zipPath);
            FileInfo zipInfo = new FileInfo(zipPath);
            if (zipInfo.Length > DiscordMaxBytes)
            {
                Log.Warning("[SendLog2Admin] Zip is too large for Discord (" + zipInfo.Length + " bytes).");
                Finish(StatusFail);
                return;
            }

            string message = "**SendLog2Admin**\nPlayer: " + player + "\nWhen: " + now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            if (!string.IsNullOrEmpty(note))
            {
                message += "\nNote: " + note;
            }
            if (PostZip(relayUrl, zipPath, baseName + ".zip", message))
            {
                Log.Out("[SendLog2Admin] Sent " + baseName + ".zip");
                Finish(StatusOk);
                return;
            }

            Finish(StatusFail);
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError("[SendLog2Admin] Send failed: " + ex.Message);
            Finish(StatusFail);
        }
        finally
        {
            try
            {
                if (!string.IsNullOrEmpty(workDir) && Directory.Exists(workDir))
                {
                    Directory.Delete(workDir, true);
                }

                string zipPath = workDir + ".zip";
                if (!string.IsNullOrEmpty(workDir) && File.Exists(zipPath))
                {
                    File.Delete(zipPath);
                }
            }
            catch
            {
            }
        }
    }

    static void WriteSanitizedLog(string sourcePath, string destPath)
    {
        using (FileStream input = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        using (StreamReader reader = new StreamReader(input, Encoding.UTF8, true))
        using (StreamWriter writer = new StreamWriter(destPath, false, new UTF8Encoding(false)))
        {
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                writer.WriteLine(SanitizeLine(line));
            }
        }

        FileInfo info = new FileInfo(destPath);
        if (info.Length <= DiscordMaxBytes)
        {
            return;
        }

        long keep = DiscordMaxBytes - (64 * 1024);
        if (keep < 1024 * 1024)
        {
            keep = 1024 * 1024;
        }

        byte[] tail = new byte[keep];
        using (FileStream fs = new FileStream(destPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            fs.Seek(-keep, SeekOrigin.End);
            int read = fs.Read(tail, 0, tail.Length);
            Array.Resize(ref tail, read);
        }

        File.WriteAllText(destPath, "[SendLog2Admin] Log trimmed to the last part so it fits Discord.\r\n", new UTF8Encoding(false));
        using (FileStream fs = new FileStream(destPath, FileMode.Append, FileAccess.Write, FileShare.Read))
        {
            fs.Write(tail, 0, tail.Length);
        }
    }

    public static string SanitizeNote(string note)
    {
        if (string.IsNullOrEmpty(note))
        {
            return "";
        }

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < note.Length && sb.Length < SendLogNotePrompt.MaxNote; i++)
        {
            char c = note[i];
            if (c == '\r')
            {
                continue;
            }

            if (c == '\t')
            {
                sb.Append(' ');
                continue;
            }

            if (c == '\n')
            {
                sb.Append('\n');
                continue;
            }

            if (c < 32)
            {
                continue;
            }

            sb.Append(c);
        }

        string cleaned = SanitizeLine(sb.ToString().Trim());
        cleaned = cleaned.Replace("@everyone", "everyone").Replace("@here", "here");
        return cleaned;
    }

    public static string SanitizeLine(string line)
    {
        if (string.IsNullOrEmpty(line))
        {
            return line;
        }

        return UsersWin.Replace(line, "$1\\Users\\Player");
    }

    static bool PostZip(string webhook, string zipPath, string fileName, string message)
    {
        ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
        byte[] zipBytes = File.ReadAllBytes(zipPath);
        string json = "{\"content\":\"" + JsonEscape(message) + "\"}";

        using (HttpClient client = new HttpClient())
        using (MultipartFormDataContent form = new MultipartFormDataContent())
        {
            client.Timeout = TimeSpan.FromMinutes(2);
            form.Add(new StringContent(json, Encoding.UTF8, "application/json"), "payload_json");
            ByteArrayContent file = new ByteArrayContent(zipBytes);
            file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip");
            form.Add(file, "files[0]", fileName);
            HttpResponseMessage response = client.PostAsync(webhook, form).GetAwaiter().GetResult();
            if (response.IsSuccessStatusCode)
            {
                return true;
            }

            string body = response.Content.ReadAsStringAsync().GetAwaiter().GetResult();
            UnityEngine.Debug.LogError("[SendLog2Admin] Relay HTTP " + (int)response.StatusCode + " " + body);
            return false;
        }
    }

    static string SafeFilePart(string name)
    {
        if (string.IsNullOrEmpty(name))
        {
            return "Player";
        }

        char[] invalid = Path.GetInvalidFileNameChars();
        StringBuilder sb = new StringBuilder(name.Length);
        for (int i = 0; i < name.Length; i++)
        {
            char c = name[i];
            bool bad = false;
            for (int j = 0; j < invalid.Length; j++)
            {
                if (c == invalid[j])
                {
                    bad = true;
                    break;
                }
            }

            sb.Append(bad ? '_' : c);
        }

        string cleaned = sb.ToString().Trim();
        return string.IsNullOrEmpty(cleaned) ? "Player" : cleaned;
    }

    static string JsonEscape(string text)
    {
        if (text == null)
        {
            return "";
        }

        return text.Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n").Replace("\r", "\\r");
    }
}
