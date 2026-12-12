using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

public static class SendLogServerRelay
{
    const int Port = 8765;
    const int MaxBytes = 8 * 1024 * 1024;
    const int RateSeconds = 300;
    static readonly byte[] ZipMagic = { 0x50, 0x4B, 0x03, 0x04 };
    static readonly object RateGate = new object();
    static readonly Dictionary<string, DateTime> LastHit = new Dictionary<string, DateTime>();
    static string webhookUrl = "";
    static TcpListener listener;

    public static void Start()
    {
        webhookUrl = ReadWebhook();
        if (string.IsNullOrEmpty(webhookUrl))
        {
            UnityEngine.Debug.LogError("[SendLog2Admin] Dedicated relay not started. Put DISCORD-WEBHOOK.txt in SendLogRelay next to Mods, not inside the mod folder.");
            return;
        }

        try
        {
            listener = new TcpListener(IPAddress.Any, Port);
            listener.Start();
            Thread thread = new Thread(AcceptLoop);
            thread.IsBackground = true;
            thread.Name = "SendLog2AdminRelay";
            thread.Start();
            Log.Out("[SendLog2Admin] Dedicated relay listening on port " + Port + ".");
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError("[SendLog2Admin] Dedicated relay failed to bind: " + ex.Message);
        }
    }

    static string ReadWebhook()
    {
        string[] candidates = WebhookCandidates();
        for (int i = 0; i < candidates.Length; i++)
        {
            string path = candidates[i];
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                continue;
            }

            string url = File.ReadAllText(path).Trim();
            if (url.StartsWith("https://discord.com/api/webhooks/", StringComparison.OrdinalIgnoreCase)
                || url.StartsWith("https://discordapp.com/api/webhooks/", StringComparison.OrdinalIgnoreCase))
            {
                Log.Out("[SendLog2Admin] Webhook loaded from outside Mods.");
                return url;
            }
        }

        return "";
    }

    static string[] WebhookCandidates()
    {
        List<string> list = new List<string>();
        if (!string.IsNullOrEmpty(SendLog2Admin.ModPath))
        {
            DirectoryInfo mods = Directory.GetParent(SendLog2Admin.ModPath);
            if (mods != null && mods.Parent != null)
            {
                list.Add(Path.Combine(mods.Parent.FullName, "SendLogRelay", "DISCORD-WEBHOOK.txt"));
            }
        }

        list.Add(Path.Combine(Directory.GetCurrentDirectory(), "SendLogRelay", "DISCORD-WEBHOOK.txt"));
        return list.ToArray();
    }

    static void AcceptLoop()
    {
        while (listener != null)
        {
            try
            {
                TcpClient client = listener.AcceptTcpClient();
                ThreadPool.QueueUserWorkItem(HandleClient, client);
            }
            catch (Exception ex)
            {
                Log.Warning("[SendLog2Admin] Relay accept: " + ex.Message);
            }
        }
    }

    static void HandleClient(object state)
    {
        TcpClient client = state as TcpClient;
        if (client == null)
        {
            return;
        }

        try
        {
            client.ReceiveTimeout = 30000;
            client.SendTimeout = 30000;
            NetworkStream stream = client.GetStream();
            string ip = ((IPEndPoint)client.Client.RemoteEndPoint).Address.ToString();
            byte[] request = ReadHttpRequest(stream);
            if (request == null || request.Length == 0)
            {
                WriteResponse(stream, 400, "bad request");
                return;
            }

            string head = Encoding.ASCII.GetString(request, 0, Math.Min(request.Length, 2048));
            if (head.StartsWith("GET /health", StringComparison.OrdinalIgnoreCase))
            {
                WriteResponse(stream, 200, "ok\n");
                return;
            }

            if (!head.StartsWith("POST /sendlog", StringComparison.OrdinalIgnoreCase))
            {
                WriteResponse(stream, 404, "not found\n");
                return;
            }

            if (!AllowIp(ip))
            {
                WriteResponse(stream, 429, "rate limited\n");
                return;
            }

            int headerEnd = IndexOf(request, Encoding.ASCII.GetBytes("\r\n\r\n"));
            if (headerEnd < 0)
            {
                WriteResponse(stream, 400, "bad request\n");
                return;
            }

            byte[] body = new byte[request.Length - (headerEnd + 4)];
            Buffer.BlockCopy(request, headerEnd + 4, body, 0, body.Length);
            if (body.Length > MaxBytes)
            {
                WriteResponse(stream, 413, "file too large\n");
                return;
            }

            int zipAt = IndexOf(body, ZipMagic);
            if (zipAt < 0)
            {
                WriteResponse(stream, 400, "zip required\n");
                return;
            }

            string filename = "log.zip";
            string nameHint = ExtractFilename(body);
            if (!string.IsNullOrEmpty(nameHint))
            {
                filename = nameHint;
            }

            if (!filename.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
            {
                filename += ".zip";
            }

            byte[] zip = SliceZip(body, zipAt);
            string message = SanitizeRelayMessage(ExtractContent(body));

            if (PostDiscord(filename, zip, message))
            {
                MarkIp(ip);
                WriteResponse(stream, 204, "");
                Log.Out("[SendLog2Admin] Relayed " + filename + " from " + ip + ".");
                return;
            }

            WriteResponse(stream, 502, "discord failed\n");
        }
        catch (Exception ex)
        {
            Log.Warning("[SendLog2Admin] Relay client: " + ex.Message);
        }
        finally
        {
            try
            {
                client.Close();
            }
            catch
            {
            }
        }
    }

    static byte[] ReadHttpRequest(NetworkStream stream)
    {
        MemoryStream buf = new MemoryStream();
        byte[] tmp = new byte[8192];
        int headerEnd = -1;
        int contentLength = -1;
        DateTime deadline = DateTime.UtcNow.AddSeconds(30);
        while (DateTime.UtcNow < deadline)
        {
            if (!stream.DataAvailable && buf.Length > 0 && contentLength >= 0)
            {
                if (headerEnd >= 0 && buf.Length >= headerEnd + 4 + contentLength)
                {
                    break;
                }
            }

            int read = stream.Read(tmp, 0, tmp.Length);
            if (read <= 0)
            {
                break;
            }

            buf.Write(tmp, 0, read);
            if (buf.Length > MaxBytes + 4096)
            {
                return null;
            }

            byte[] soFar = buf.ToArray();
            if (headerEnd < 0)
            {
                headerEnd = IndexOf(soFar, Encoding.ASCII.GetBytes("\r\n\r\n"));
                if (headerEnd >= 0)
                {
                    string headers = Encoding.ASCII.GetString(soFar, 0, headerEnd);
                    contentLength = ParseContentLength(headers);
                    if (contentLength < 0)
                    {
                        contentLength = 0;
                    }

                    if (contentLength > MaxBytes)
                    {
                        return null;
                    }
                }
            }

            if (headerEnd >= 0 && contentLength >= 0 && soFar.Length >= headerEnd + 4 + contentLength)
            {
                break;
            }
        }

        return buf.ToArray();
    }

    static int ParseContentLength(string headers)
    {
        string[] lines = headers.Split(new[] { "\r\n" }, StringSplitOptions.None);
        for (int i = 0; i < lines.Length; i++)
        {
            if (lines[i].StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
            {
                int n;
                if (int.TryParse(lines[i].Substring(15).Trim(), out n))
                {
                    return n;
                }
            }
        }

        return -1;
    }

    static bool AllowIp(string ip)
    {
        lock (RateGate)
        {
            DateTime last;
            if (LastHit.TryGetValue(ip, out last) && (DateTime.UtcNow - last).TotalSeconds < RateSeconds)
            {
                return false;
            }
        }

        return true;
    }

    static void MarkIp(string ip)
    {
        lock (RateGate)
        {
            LastHit[ip] = DateTime.UtcNow;
        }
    }

    static string ExtractFilename(byte[] body)
    {
        string text = Encoding.ASCII.GetString(body, 0, Math.Min(body.Length, 4096));
        int at = text.IndexOf("filename=\"", StringComparison.OrdinalIgnoreCase);
        if (at < 0)
        {
            return "";
        }

        at += 10;
        int end = text.IndexOf('"', at);
        if (end <= at)
        {
            return "";
        }

        return text.Substring(at, end - at);
    }

    static string ExtractContent(byte[] body)
    {
        string text = Encoding.UTF8.GetString(body, 0, Math.Min(body.Length, 16384));
        int at = text.IndexOf("\"content\":\"", StringComparison.Ordinal);
        if (at < 0)
        {
            return "";
        }

        at += 11;
        StringBuilder sb = new StringBuilder();
        bool escape = false;
        for (int i = at; i < text.Length; i++)
        {
            char c = text[i];
            if (escape)
            {
                if (c == 'n')
                {
                    sb.Append('\n');
                }
                else if (c == 't')
                {
                    sb.Append(' ');
                }
                else if (c != 'r')
                {
                    sb.Append(c);
                }

                escape = false;
                continue;
            }

            if (c == '\\')
            {
                escape = true;
                continue;
            }

            if (c == '"')
            {
                break;
            }

            sb.Append(c);
        }

        return sb.ToString();
    }

    static string SanitizeRelayMessage(string message)
    {
        if (string.IsNullOrEmpty(message))
        {
            return "SendLog2Admin";
        }

        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < message.Length && sb.Length < 600; i++)
        {
            char c = message[i];
            if (c == '\n')
            {
                sb.Append('\n');
                continue;
            }

            if (c == '\r' || c == '\t')
            {
                sb.Append(' ');
                continue;
            }

            if (c < 32)
            {
                continue;
            }

            sb.Append(c);
        }

        string text = sb.ToString().Trim();
        if (string.IsNullOrEmpty(text))
        {
            return "SendLog2Admin";
        }

        return text.Replace("@everyone", "everyone").Replace("@here", "here");
    }

    static byte[] SliceZip(byte[] body, int zipAt)
    {
        int end = body.Length;
        int boundary = LastIndexOf(body, Encoding.ASCII.GetBytes("\r\n--"));
        if (boundary > zipAt)
        {
            end = boundary;
        }

        byte[] zip = new byte[end - zipAt];
        Buffer.BlockCopy(body, zipAt, zip, 0, zip.Length);
        return zip;
    }

    static bool PostDiscord(string fileName, byte[] zipBytes, string message)
    {
        try
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            string boundary = "----AGFSendLogRelay";
            string json = "{\"content\":\"" + JsonEscape(message) + "\"}";
            MemoryStream buf = new MemoryStream();
            StreamWriter w = new StreamWriter(buf, new UTF8Encoding(false), 1024, true);
            w.Write("--" + boundary + "\r\n");
            w.Write("Content-Disposition: form-data; name=\"payload_json\"\r\n");
            w.Write("Content-Type: application/json\r\n\r\n");
            w.Write(json);
            w.Write("\r\n--" + boundary + "\r\n");
            w.Write("Content-Disposition: form-data; name=\"files[0]\"; filename=\"" + fileName.Replace("\"", "_") + "\"\r\n");
            w.Write("Content-Type: application/zip\r\n\r\n");
            w.Flush();
            buf.Write(zipBytes, 0, zipBytes.Length);
            byte[] tail = Encoding.ASCII.GetBytes("\r\n--" + boundary + "--\r\n");
            buf.Write(tail, 0, tail.Length);
            byte[] data = buf.ToArray();

            HttpWebRequest req = (HttpWebRequest)WebRequest.Create(webhookUrl);
            req.Method = "POST";
            req.UserAgent = "AGF-SendLog2Admin/0.0.1";
            req.ContentType = "multipart/form-data; boundary=" + boundary;
            req.ContentLength = data.Length;
            req.Timeout = 60000;
            using (Stream s = req.GetRequestStream())
            {
                s.Write(data, 0, data.Length);
            }

            using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
            {
                return (int)resp.StatusCode >= 200 && (int)resp.StatusCode < 300;
            }
        }
        catch (WebException ex)
        {
            string detail = "";
            if (ex.Response != null)
            {
                using (StreamReader r = new StreamReader(ex.Response.GetResponseStream()))
                {
                    detail = r.ReadToEnd();
                }
            }

            UnityEngine.Debug.LogError("[SendLog2Admin] Discord forward failed: " + ex.Message + " " + detail);
            return false;
        }
        catch (Exception ex)
        {
            UnityEngine.Debug.LogError("[SendLog2Admin] Discord forward failed: " + ex.Message);
            return false;
        }
    }

    static void WriteResponse(NetworkStream stream, int code, string body)
    {
        string reason = code == 200 ? "OK" : code == 204 ? "No Content" : "Error";
        byte[] payload = Encoding.UTF8.GetBytes(body ?? "");
        StringBuilder sb = new StringBuilder();
        sb.Append("HTTP/1.1 ").Append(code).Append(' ').Append(reason).Append("\r\n");
        sb.Append("Content-Type: text/plain\r\n");
        sb.Append("Content-Length: ").Append(payload.Length).Append("\r\n");
        sb.Append("Connection: close\r\n\r\n");
        byte[] head = Encoding.ASCII.GetBytes(sb.ToString());
        stream.Write(head, 0, head.Length);
        if (payload.Length > 0)
        {
            stream.Write(payload, 0, payload.Length);
        }
    }

    static int IndexOf(byte[] data, byte[] needle)
    {
        for (int i = 0; i <= data.Length - needle.Length; i++)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (data[i + j] != needle[j])
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
            {
                return i;
            }
        }

        return -1;
    }

    static int LastIndexOf(byte[] data, byte[] needle)
    {
        for (int i = data.Length - needle.Length; i >= 0; i--)
        {
            bool ok = true;
            for (int j = 0; j < needle.Length; j++)
            {
                if (data[i + j] != needle[j])
                {
                    ok = false;
                    break;
                }
            }

            if (ok)
            {
                return i;
            }
        }

        return -1;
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
