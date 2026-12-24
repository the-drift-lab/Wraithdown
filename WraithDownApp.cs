using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace WraithDownApp
{
    static class Program
    {
        public static string StartupFile = "";

        [STAThread]
        static void Main(string[] args)
        {
            foreach (string arg in args)
            {
                try
                {
                    if (!string.IsNullOrWhiteSpace(arg) && File.Exists(arg.Trim('"')))
                    {
                        StartupFile = arg.Trim('"');
                        break;
                    }
                }
                catch { }
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                EnsureWebView2Loader();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to load WebView2 loader: " + ex.Message);
                return;
            }

            // Bring up the bundled Ghostwriter inference server in the background.
            ThreadPool.QueueUserWorkItem(_ => GhostwriterServer.EnsureRunning());

            try { Application.Run(new MainForm()); }
            catch (Exception ex) { Log("startup error: " + ex); MessageBox.Show("Startup error: " + ex.Message); }
        }

        static readonly string StartupLog = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug.log");

        internal static void Log(string msg)
        {
            try { File.AppendAllText(StartupLog, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + Environment.NewLine); } catch { }
        }

        static void EnsureWebView2Loader()
        {
            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string loaderPath = Path.Combine(exeDir, "WebView2Loader.dll");
            if (File.Exists(loaderPath)) Environment.SetEnvironmentVariable("WEBVIEW2_LOADER_PATH", loaderPath);

            // Ensure WebView2 user data folder exists and is accessible.
            string userDataFolder = Program.AppDataDir;
            Directory.CreateDirectory(userDataFolder);
        }

        public static string AppDataDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WraithDown"); } }
    }

    static class GhostwriterServer
    {
        private static System.Diagnostics.Process _server;
        internal static int Port = 0;
        // llama-server (LM Studio's backend) requires an API key for /v1/chat/completions.
        internal static readonly string ApiKey = System.Guid.NewGuid().ToString("N");
        internal const string ModelName = "qwen3-4b";
        internal const string UiModelId = "__local__";
        internal const string ModelFileName = "ghostwriter-qwen3-4b.gguf";
        internal const string ModelDownloadUrl = "https://huggingface.co/unsloth/Qwen3-4B-Instruct-2507-GGUF/resolve/main/Qwen3-4B-Instruct-2507-Q4_K_S.gguf";
        internal static volatile string Status = "initializing";
        internal static long DownloadedBytes = 0;
        internal static long TotalBytes = 0;

        // Ensures the Ghostwriter GGUF is available (cached, embedded overlay, or one-time
        // Hugging Face download on first run) and starts a managed llama-server child process.
        internal static void EnsureRunning()
        {
            // Clean up stale llama-server processes from previous runs (crashes, forced kills).
            try
            {
                int selfPid = System.Diagnostics.Process.GetCurrentProcess().Id;
                foreach (var proc in System.Diagnostics.Process.GetProcessesByName("llama-server"))
                    if (proc.Id != selfPid) try { proc.Kill(); } catch { }
            }
            catch { }

            string modelPath = EnsureModelAvailable();
            if (string.IsNullOrEmpty(modelPath)) return;

            if (_server != null && !_server.HasExited) return;

            int port = FindFreePort(8947);
            if (port <= 0) return;

            string serverExe = FindLlamaServer();
            if (string.IsNullOrEmpty(serverExe)) { Status = "no-backend"; Log("no llama-server binary found"); return; }

            try
            {
                Status = "starting";
                var psi = new System.Diagnostics.ProcessStartInfo();
                psi.FileName = serverExe;
                psi.Arguments = "--model \"" + modelPath + "\" --host 127.0.0.1 --port " + port + " --ctx-size 8192 -ngl 99 --api-key " + ApiKey;
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                _server = System.Diagnostics.Process.Start(psi);
                Port = port;

                // Wait up to ~60s for the server to become healthy.
                for (int i = 0; i < 120 && !IsHealthy(port); i++) Thread.Sleep(500);
                if (Port > 0) Status = "ready";
            }
            catch (Exception ex) { Status = "error"; Log("ghostwriter server start error: " + ex.Message); Port = 0; }
        }

        internal static void Stop()
        {
            try { if (_server != null && !_server.HasExited) _server.Kill(); } catch { }
        }

        private static bool IsHealthy(int port)
        {
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://127.0.0.1:" + port + "/health");
                req.Timeout = 2000;
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    Log("health check ok on port " + port);
                    Port = port;
                    return true;
                }
            }
            catch { return false; }
        }

        private static int FindFreePort(int preferred)
        {
            try
            {
                TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                listener.Stop();
                if (port != 0) return port;
            }
            catch { }
            return preferred;
        }

        private static long ReadOverlayModelSize(Stream self)
        {
            try
            {
                self.Seek(self.Length - 16, SeekOrigin.Begin); // trailer: "PDMODEL\0" + 8-byte LE size
                if (self.ReadByte() != 'P') return 0;
                byte[] magic = new byte[7] { (byte)'D', (byte)'M', (byte)'O', (byte)'D', (byte)'E', (byte)'L', 0 };
                for (int i = 0; i < 7; i++) if (self.ReadByte() != magic[i]) return 0;
                long size = 0;
                for (int shift = 0; shift < 64; shift += 8) { int v = self.ReadByte(); size |= ((long)v) << shift; }
                return size;
            }
            catch { return 0; }
        }

        private static void CopyLargeStream(Stream src, Stream dst, long count)
        {
            byte[] buffer = new byte[16 * 1024 * 1024];
            long remaining = count;
            while (remaining > 0)
            {
                int read = src.Read(buffer, 0, (int)Math.Min((long)buffer.Length, remaining));
                if (read <= 0) break;
                dst.Write(buffer, 0, read);
                remaining -= read;
            }
        }

        private static string EnsureModelAvailable()
        {
            string modelsDir = Path.Combine(Program.AppDataDir, "models");
            Directory.CreateDirectory(modelsDir);
            string modelPath = Path.Combine(modelsDir, ModelFileName);

            // 1. Already cached locally.
            if (File.Exists(modelPath) && new FileInfo(modelPath).Length > 0) return modelPath;

            // 2. Reuse existing model from previous PhantomDraft install if present.
            try
            {
                string legacyPath = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "PhantomDraft", "models", ModelFileName);
                if (File.Exists(legacyPath) && new FileInfo(legacyPath).Length > 0)
                {
                    Log("migrating cached Ghostwriter model from legacy folder...");
                    File.Copy(legacyPath, modelPath, true);
                    return modelPath;
                }
            }
            catch (Exception ex) { Log("legacy model migration skipped: " + ex.Message); }

            // 3. Extract from PE overlay if built with --bundle-model.
            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                using (FileStream self = new FileStream(exePath, FileMode.Open, FileAccess.Read))
                {
                    long modelSize = ReadOverlayModelSize(self);
                    if (modelSize > 0)
                    {
                        Status = "extracting";
                        Log("extracting embedded Ghostwriter model...");
                        self.Seek(self.Length - modelSize - 16, SeekOrigin.Begin);
                        using (FileStream fs = new FileStream(modelPath + ".part", FileMode.Create, FileAccess.Write))
                            CopyLargeStream(self, fs, modelSize);
                        File.Delete(modelPath);
                        File.Move(modelPath + ".part", modelPath);
                        Log("model extracted: " + modelPath);
                        return modelPath;
                    }
                }
            }
            catch (Exception ex) { Log("model extraction error: " + ex.Message); }

            // 4. Lightweight release build: download once from Hugging Face, then run 100% offline.
            return DownloadModelFromHuggingFace(modelPath);
        }

        private static string DownloadModelFromHuggingFace(string modelPath)
        {
            string partPath = modelPath + ".part";
            try
            {
                Status = "downloading";
                DownloadedBytes = 0;
                TotalBytes = 0;
                Log("downloading Ghostwriter model from Hugging Face: " + ModelDownloadUrl);

                // Ensure TLS 1.2 is enabled on .NET Framework 4.x.
                ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;

                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(ModelDownloadUrl);
                req.Method = "GET";
                req.AllowAutoRedirect = true;
                req.UserAgent = "WraithDown/1.0";
                req.Timeout = 30000;
                req.ReadWriteTimeout = 60000;

                using (HttpWebResponse resp = (HttpWebResponse)req.GetResponse())
                {
                    if ((int)resp.StatusCode < 200 || (int)resp.StatusCode >= 300)
                    {
                        Status = "download-failed";
                        Log("model download HTTP error: " + resp.StatusCode);
                        return "";
                    }

                    TotalBytes = resp.ContentLength > 0 ? resp.ContentLength : 0;
                    using (Stream src = resp.GetResponseStream())
                    using (FileStream dst = new FileStream(partPath, FileMode.Create, FileAccess.Write))
                    {
                        byte[] buffer = new byte[1024 * 1024];
                        int read;
                        while ((read = src.Read(buffer, 0, buffer.Length)) > 0)
                        {
                            dst.Write(buffer, 0, read);
                            DownloadedBytes += read;
                        }
                    }
                }

                if (File.Exists(modelPath)) File.Delete(modelPath);
                File.Move(partPath, modelPath);
                Log("model downloaded successfully: " + modelPath + " (" + DownloadedBytes + " bytes)");
                return modelPath;
            }
            catch (Exception ex)
            {
                Status = "offline";
                Log("model download failed (app remains usable offline): " + ex.Message);
                try { if (File.Exists(partPath)) File.Delete(partPath); } catch { }
                return "";
            }
        }

        private static string FindLlamaServer()
        {
            // Prefer the llama.cpp backend LM Studio has already installed on this machine.
            try
            {
                string extensions = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".lmstudio", "extensions", "backends");
                if (Directory.Exists(extensions))
                {
                    string best = "";
                    foreach (string dir in Directory.GetDirectories(extensions))
                    {
                        string exe = Path.Combine(dir, "llama-server.exe");
                        if (!File.Exists(exe)) continue;
                        if (best.Length == 0 || new FileInfo(dir).LastWriteTime > new FileInfo(Path.GetDirectoryName(best)).LastWriteTime)
                            best = exe;
                    }
                    if (best.Length > 0) return best;
                }
            }
            catch { }

            // Fall back to a llama-server on PATH.
            try
            {
                var psi = new System.Diagnostics.ProcessStartInfo();
                psi.FileName = "llama-server";
                psi.Arguments = "--version";
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                using (var proc = System.Diagnostics.Process.Start(psi))
                    if (proc.WaitForExit(5000) && proc.ExitCode == 0) return "llama-server";
            }
            catch { }

            return "";
        }

        private static void Log(string msg) { Program.Log(msg); }
    }

    class MainForm : Form
    {
        private Microsoft.Web.WebView2.WinForms.WebView2 webView;
        private LocalHttpBridge httpServer;
        private int serverPort = 0;

        public MainForm()
        {
            Text = "WraithDown — Markdown Studio with Ghostwriter";
            Width = 1400; Height = 950;
            StartPosition = FormStartPosition.CenterScreen;
            try { var ico = typeof(MainForm).Assembly.GetManifestResourceStream("wraithdown.ico"); if (ico != null) Icon = new Icon(ico); else Icon = new Icon(typeof(MainForm), "wraithdown.ico"); } catch { Icon = SystemIcons.Application; }

            webView = new Microsoft.Web.WebView2.WinForms.WebView2 { Dock = DockStyle.Fill };
            Controls.Add(webView);

            httpServer = new LocalHttpBridge();
            serverPort = httpServer.Start();

            string url = "http://127.0.0.1:" + serverPort + "/wraithdown.html";

            FormClosed += delegate { GhostwriterServer.Stop(); };

            webView.Source = new Uri(url);
        }
    }

    class LocalHttpBridge
    {
        internal static readonly JavaScriptSerializer _json = new JavaScriptSerializer();

        private void WriteHttpResponse(NetworkStream stream, string statusCode, string contentType, byte[] body)
        {
            try
            {
                StringBuilder headers = new StringBuilder();
                headers.Append("HTTP/1.1 ").Append(statusCode).Append("\r\n");
                if (!string.IsNullOrEmpty(contentType)) headers.Append("Content-Type: ").Append(contentType).Append("\r\n");
                headers.Append("Content-Length: ").Append(body == null ? 0 : body.Length).Append("\r\n");
                headers.Append("Cache-Control: no-cache\r\n");
                headers.Append("Connection: close\r\n\r\n");

                byte[] headerBytes = Encoding.ASCII.GetBytes(headers.ToString());
                stream.Write(headerBytes, 0, headerBytes.Length);
                if (body != null && body.Length > 0) stream.Write(body, 0, body.Length);
            }
            catch { }
        }

        public int Start()
        {
            TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                while (true)
                {
                    try
                    {
                        TcpClient client = listener.AcceptTcpClient();
                        object state = client;
                        WaitCallback cb = delegate(object st) { HandleClient((TcpClient)st); };
                        ThreadPool.QueueUserWorkItem(cb, state);
                    }
                    catch { break; }
                }
            });

            return port;
        }

        static readonly string DebugLog = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "debug.log");

        internal static void Log(string msg)
        {
            try { File.AppendAllText(DebugLog, DateTime.Now.ToString("HH:mm:ss.fff") + " " + msg + Environment.NewLine); } catch { }
        }

        static string ReadRawLine(NetworkStream stream)
        {
            var line = new List<byte>();
            int b;
            while ((b = stream.ReadByte()) != -1)
            {
                if (b == '\n') break;
                if (b != '\r') line.Add((byte)b);
            }
            if (line.Count == 0 && b == -1) return null;
            return Encoding.UTF8.GetString(line.ToArray());
        }

        private void HandleClient(TcpClient client)
        {
            Log("HandleClient enter");
            try
            {
                using (client)
                {
                    NetworkStream stream = client.GetStream();
                    string requestLine = ReadRawLine(stream);
                    if (requestLine == null) return;

                    var parts = requestLine.Split(' ');
                    if (parts.Length < 2) return;
                    string method = parts[0];
                    string path = parts[1].Split('?')[0];

                    int contentLength = 0;
                    while (true)
                    {
                        string header = ReadRawLine(stream);
                        if (header == null || header.Trim().Length == 0) break;
                        if (header.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                            contentLength = int.Parse(header.Substring(15).Trim());
                    }

                    byte[] bodyBytes = new byte[contentLength];
                    int read = 0;
                    while (read < contentLength)
                    {
                        int n = stream.Read(bodyBytes, read, contentLength - read);
                        if (n <= 0) break;
                        read += n;
                    }

                    RouteRequest(stream, method, path, bodyBytes);
                }
            }
            catch (Exception ex) { Log("HandleClient error: " + ex.Message); }
        }

        private void RouteRequest(NetworkStream stream, string method, string path, byte[] bodyBytes)
        {
            Log("RouteRequest " + method + " " + path);
            try
            {
                if (path == "/api/native/ollama-generate" || path == "/api/native/generate")
                {
                    HandleOllamaGenerate(stream, bodyBytes);
                    return;
                }

                if (path == "/api/native/models")
                {
                    List<string> models = DiscoverLocalModels();
                    string providerName = DetectProviderName();
                    WriteHttpResponse(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes(_json.Serialize(new Dictionary<string, object> { { "models", models }, { "provider", providerName } })));
                    return;
                }

                if (path == "/api/native/ghostwriter-status")
                {
                    WriteHttpResponse(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes(_json.Serialize(new Dictionary<string, object> {
                        { "status", GhostwriterServer.Status },
                        { "port", GhostwriterServer.Port },
                        { "downloadedBytes", GhostwriterServer.DownloadedBytes },
                        { "totalBytes", GhostwriterServer.TotalBytes }
                    })));
                    return;
                }

                if (path.StartsWith("/wraithdown.html") || path == "/")
                {
                    ServeEmbeddedResource(stream, "wraithdown.html", "text/html; charset=utf-8");
                    return;
                }

                if (path.StartsWith("/vendor/"))
                {
                    ServeVendorResource(stream, path);
                    return;
                }

                if (path == "/api/native/library")
                {
                    HandleLibraryList(stream);
                    return;
                }

                if (path == "/api/native/readfile" || path == "/api/native/importfile")
                {
                    HandleFileIO(stream, method, bodyBytes);
                    return;
                }

                if (path.StartsWith("/api/native/export-"))
                {
                    HandleExport(stream, bodyBytes, path.Substring("/api/native/export-".Length));
                    return;
                }

                if (path == "/api/native/startup-file")
                {
                    string sf = Program.StartupFile;
                    Program.StartupFile = "";
                    WriteHttpResponse(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes(_json.Serialize(new Dictionary<string, object> { { "path", sf } })));
                    return;
                }

                WriteHttpResponse(stream, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("Not found"));
            }
            catch { }
        }

        static readonly string LibraryDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "WraithDown Library");

        private static string ContentTypeFor(string ext)
        {
            switch ((ext ?? "").ToLowerInvariant())
            {
                case ".css": return "text/css; charset=utf-8";
                case ".js": return "application/javascript; charset=utf-8";
                case ".woff2": return "font/woff2";
                case ".html": return "text/html; charset=utf-8";
                default: return "application/octet-stream";
            }
        }

        private void ServeVendorResource(NetworkStream stream, string path)
        {
            string resourceName = path.Substring(1); // strip leading slash -> vendor/...
            byte[] content = null;
            try
            {
                using (Stream rs = typeof(LocalHttpBridge).Assembly.GetManifestResourceStream(resourceName))
                {
                    if (rs != null)
                    {
                        MemoryStream ms = new MemoryStream();
                        rs.CopyTo(ms);
                        content = ms.ToArray();
                    }
                }
            }
            catch { }

            if (content == null) WriteHttpResponse(stream, "404 Not Found", "text/plain", Encoding.UTF8.GetBytes("Not found"));
            else WriteHttpResponse(stream, "200 OK", ContentTypeFor(Path.GetExtension(path)), content);
        }

        private void HandleLibraryList(NetworkStream stream)
        {
            var files = new List<Dictionary<string, object>>();
            try
            {
                Directory.CreateDirectory(LibraryDir);
                foreach (string file in Directory.GetFiles(LibraryDir))
                {
                    string ext = Path.GetExtension(file).ToLowerInvariant();
                    if (ext != ".md" && ext != ".markdown" && ext != ".txt") continue;
                    var info = new FileInfo(file);
                    files.Add(new Dictionary<string, object> {
                        { "name", Path.GetFileNameWithoutExtension(file) },
                        { "filename", info.Name },
                        { "path", file },
                        { "size", info.Length },
                        { "modified", info.LastWriteTimeUtc.ToString("yyyy-MM-ddTHH:mm:ssZ") }
                    });
                }
            }
            catch (Exception ex) { Log("library list error: " + ex.Message); }

            files.Sort(delegate(Dictionary<string, object> a, Dictionary<string, object> b)
            { return string.Compare(Convert.ToString(b["modified"]), Convert.ToString(a["modified"]), StringComparison.Ordinal); });

            WriteHttpResponse(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes(_json.Serialize(new Dictionary<string, object> { { "files", files }, { "libraryDir", LibraryDir } })));
        }

        private void HandleFileIO(NetworkStream stream, string method, byte[] bodyBytes)
        {
            try
            {
                Directory.CreateDirectory(LibraryDir);
                Dictionary<string, object> req = _json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bodyBytes));
                if (req != null && req.ContainsKey("name") && req.ContainsKey("content"))
                {
                    // import: save a new document into the library folder
                    string safeName = Path.GetFileName(Convert.ToString(req["name"]));
                    if (string.IsNullOrWhiteSpace(safeName)) safeName = "untitled.md";
                    string target = Path.Combine(LibraryDir, safeName);
                    File.WriteAllText(target, Convert.ToString(req["content"]), new UTF8Encoding(false));
                    WriteHttpResponse(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes(_json.Serialize(new Dictionary<string, object> { { "ok", true }, { "name", safeName } })));
                }
                else if (req != null && req.ContainsKey("path"))
                {
                    // read: load an existing file's text content
                    string p = Convert.ToString(req["path"]);
                    string content = File.Exists(p) ? File.ReadAllText(p, Encoding.UTF8) : "";
                    WriteHttpResponse(stream, "200 OK", "application/json", Encoding.UTF8.GetBytes(_json.Serialize(new Dictionary<string, object> { { "content", content } })));
                }
                else
                {
                    WriteHttpResponse(stream, "400 Bad Request", "text/plain", Encoding.UTF8.GetBytes("Bad request"));
                }
            }
            catch (Exception ex)
            {
                Log("file IO error: " + ex.Message);
                WriteHttpResponse(stream, "500 Error", "text/plain", Encoding.UTF8.GetBytes(ex.Message));
            }
        }

        private static readonly string ExportScript = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "export_doc.py");

        static string FindPython()
        {
            foreach (string candidate in new[] { "python", "python3" })
            {
                try
                {
                    var psi = new System.Diagnostics.ProcessStartInfo();
                    psi.FileName = candidate;
                    psi.Arguments = "--version";
                    psi.UseShellExecute = false;
                    psi.RedirectStandardOutput = true;
                    psi.CreateNoWindow = true;
                    using (var proc = System.Diagnostics.Process.Start(psi))
                    {
                        proc.WaitForExit(5000);
                        if (proc.ExitCode == 0) return candidate;
                    }
                }
                catch { }
            }
            string local = Path.Combine(Environment.ExpandEnvironmentVariables("%LOCALAPPDATA%"), "Programs", "Python");
            try
            {
                foreach (string dir in Directory.GetDirectories(local))
                {
                    string exe = Path.Combine(dir, "python.exe");
                    if (File.Exists(exe)) return exe;
                }
            }
            catch { }
            return "";
        }

        private void HandleExport(NetworkStream stream, byte[] bodyBytes, string format)
        {
            try
            {
                Dictionary<string, object> req = _json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bodyBytes));
                if (req == null || !req.ContainsKey("markdown"))
                {
                    WriteHttpResponse(stream, "400 Bad Request", "text/plain", Encoding.UTF8.GetBytes("Bad request"));
                    return;
                }

                string markdown = Convert.ToString(req["markdown"]);
                string title = req.ContainsKey("title") ? Convert.ToString(req["title"]) : "document";
                if (string.IsNullOrWhiteSpace(title)) title = "document";
                foreach (char c in Path.GetInvalidFileNameChars()) title = title.Replace(c, '_');

                string workDir = Path.Combine(Path.GetTempPath(), "wraithdown_export");
                Directory.CreateDirectory(workDir);
                string mdFile = Path.Combine(workDir, title + ".md");
                string outFile = Path.Combine(workDir, title + "." + format);
                if (File.Exists(outFile)) File.Delete(outFile);

                File.WriteAllText(mdFile, markdown, new UTF8Encoding(false));

                string pythonExe = FindPython();
                if (string.IsNullOrEmpty(pythonExe))
                {
                    WriteHttpResponse(stream, "503 Unavailable", "text/plain", Encoding.UTF8.GetBytes("Python is required for this export format but was not found."));
                    return;
                }

                var psi = new System.Diagnostics.ProcessStartInfo();
                psi.FileName = pythonExe;
                psi.Arguments = string.Format("\"{0}\" --format {1} --input \"{2}\" --output \"{3}\"", ExportScript, format, mdFile, outFile);
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.CreateNoWindow = true;

                using (var proc = System.Diagnostics.Process.Start(psi))
                {
                    string stderr = proc.StandardError.ReadToEnd();
                    if (!proc.WaitForExit(60000))
                    {
                        try { proc.Kill(); } catch { }
                        WriteHttpResponse(stream, "504 Timeout", "text/plain", Encoding.UTF8.GetBytes("Export timed out."));
                        return;
                    }
                }

                if (!File.Exists(outFile))
                {
                    WriteHttpResponse(stream, "500 ExportFailed", "text/plain", Encoding.UTF8.GetBytes("Exporter failed: see debug.log"));
                    Log("export failed for format " + format);
                    return;
                }

                byte[] fileBytes = File.ReadAllBytes(outFile);
                string contentType = format == "docx"
                    ? "application/vnd.openxmlformats-officedocument.wordprocessingml.document"
                    : "application/pdf";
                WriteHttpResponse(stream, "200 OK", contentType, fileBytes);
            }
            catch (Exception ex)
            {
                Log("export error: " + ex);
                WriteHttpResponse(stream, "500 Error", "text/plain", Encoding.UTF8.GetBytes(ex.Message));
            }
        }

        private void ServeEmbeddedResource(NetworkStream stream, string resourceName, string contentType)
        {
            try
            {
                using (Stream rs = typeof(LocalHttpBridge).Assembly.GetManifestResourceStream(resourceName))
                {
                    if (rs == null) throw new FileNotFoundException("resource");
                    MemoryStream ms = new MemoryStream();
                    rs.CopyTo(ms);
                    WriteHttpResponse(stream, "200 OK", contentType, ms.ToArray());
                }
            }
            catch
            {
                WriteHttpResponse(stream, "500 Error", "text/plain", Encoding.UTF8.GetBytes("Error loading file"));
            }
        }

        private void HandleOllamaGenerate(NetworkStream stream, byte[] bodyBytes)
        {
            Dictionary<string, object> reqObj = _json.Deserialize<Dictionary<string, object>>(Encoding.UTF8.GetString(bodyBytes));
            string model = reqObj != null && reqObj.ContainsKey("model") ? Convert.ToString(reqObj["model"] ?? "") : "";
            string prompt = reqObj != null && reqObj.ContainsKey("prompt") ? Convert.ToString(reqObj["prompt"]) : "";
            Log("ollama-generate bodyLen=" + (bodyBytes == null ? -1 : bodyBytes.Length) + " model='" + model + "' promptLen=" + prompt.Length + " promptHead='" + (prompt.Length > 40 ? prompt.Substring(0, 40) : prompt) + "'");
            Log("before isLocal check: GhostwriterServer.Port=" + GhostwriterServer.Port);

            if (string.IsNullOrWhiteSpace(model))
            {
                List<string> discovered = DiscoverLocalModels();
                if (discovered.Count > 0) model = discovered[0];
            }

            // Route the bundled Ghostwriter model to the managed llama-server child process.
            bool isLocal = string.IsNullOrEmpty(model) || model == "__local__" || model == GhostwriterServer.ModelName;
            if (isLocal && GhostwriterServer.Port > 0)
            {
                model = GhostwriterServer.UiModelId;
            }

            string openaiBase = DetectOpenAiBase();
            HttpWebResponse resp = null;
            try
            {
                string baseForRequest = isLocal ? "http://127.0.0.1:" + GhostwriterServer.Port : openaiBase;
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(baseForRequest + "/v1/chat/completions");
                req.Method = "POST";
                req.ContentType = "application/json";
                if (isLocal) req.Headers["Authorization"] = "Bearer " + GhostwriterServer.ApiKey;
                req.Timeout = 300000;
                req.ReadWriteTimeout = 600000;

                string jsonPayload = _json.Serialize(new Dictionary<string, object> {
                    { "model", model },
                    { "messages", new List<Dictionary<string, object>> { new Dictionary<string, object> { { "role", "user" }, { "content", prompt } } } },
                    { "stream", true }
                });
                byte[] payloadBytes = Encoding.UTF8.GetBytes(jsonPayload);
                req.ContentLength = payloadBytes.Length;
                Log("forwarding to baseForRequest=" + baseForRequest);

                using (Stream stream2 = req.GetRequestStream())
                {
                    stream2.Write(payloadBytes, 0, payloadBytes.Length);
                }

                resp = (HttpWebResponse)req.GetResponse();
            }
            catch (Exception ex)
            {
                WriteHttpResponse(stream, "502 Bad Gateway", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("Error: " + ex.Message));
                return;
            }

            try
            {
                using (resp)
                {
                string header = "HTTP/1.1 200 OK\r\nContent-Type: application/x-ndjson; charset=utf-8\r\nCache-Control: no-cache\r\nConnection: close\r\n\r\n";
                byte[] headerBytes = Encoding.ASCII.GetBytes(header);
                stream.Write(headerBytes, 0, headerBytes.Length);

                using (Stream respStream = resp.GetResponseStream())
                using (StreamReader sr = new StreamReader(respStream, Encoding.UTF8))
                {
                    string line;
                    while ((line = sr.ReadLine()) != null)
                    {
                        if (!line.StartsWith("data:")) continue;
                        string data = line.Substring(5).Trim();
                        if (data.Length == 0 || data == "[DONE]") break;

                        string content = ExtractOpenAiDeltaContent(data);
                        if (content == null) { if (data == "[DONE]") break; continue; }

                        byte[] outBytes = Encoding.UTF8.GetBytes(_json.Serialize(new Dictionary<string, object> { { "response", content } }) + "\n");
                        stream.Write(outBytes, 0, outBytes.Length);
                        stream.Flush();
                    }
                }
                }
            }
            catch { }
        }

        private string ExtractOpenAiDeltaContent(string chunkJson)
        {
            try
            {
                Dictionary<string, object> obj = _json.Deserialize<Dictionary<string, object>>(chunkJson);
                if (obj == null || !obj.ContainsKey("choices")) return null;

                System.Collections.IEnumerable choicesEnum = obj["choices"] as System.Collections.IEnumerable;
                if (choicesEnum == null) return null;

                Dictionary<string, object> choice = null;
                foreach (object ch in choicesEnum)
                {
                    choice = ch as Dictionary<string, object>;
                    break;
                }
                if (choice == null) return null;

                Dictionary<string, object> part = null;
                if (choice.ContainsKey("delta")) part = choice["delta"] as Dictionary<string, object>;
                else if (choice.ContainsKey("message")) part = choice["message"] as Dictionary<string, object>;

                if (part != null && part.ContainsKey("content")) return Convert.ToString(part["content"]);
            }
            catch { }
            return null;
        }

        private List<string> DiscoverLocalModels()
        {
            var list = QueryOpenAiModels(LmStudioBase);
            
            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create("http://localhost:11434/api/tags");
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    Dictionary<string, object> obj = _json.Deserialize<Dictionary<string, object>>(json);
                    if (obj != null && obj.ContainsKey("models"))
                    {
                        var en = obj["models"] as System.Collections.IEnumerable;
                        foreach (object item in en)
                        {
                            var dict = item as Dictionary<string, object>;
                            string name = Convert.ToString(dict["name"]);
                            if (!list.Contains(name)) list.Add(name);
                        }
                    }
                }
            }
            catch { }

            return list;
        }

        private const string LmStudioBase = "http://localhost:1234";

        private string DetectOpenAiBase()
        {
            foreach (string baseUrl in new[] { LmStudioBase, "http://localhost:11434" })
                if (QueryOpenAiModels(baseUrl).Count > 0) return baseUrl;
            return "";
        }

        private string DetectProviderName()
        {
            foreach (var kv in new[] { new[] { "lmstudio", LmStudioBase }, new[] { "ollama", "http://localhost:11434" } })
                if (QueryOpenAiModels(kv[1]).Count > 0) return kv[0];
            return "";
        }

        private List<string> QueryOpenAiModels(string baseUrl)
        {
            List<string> list = new List<string>();

            try
            {
                HttpWebRequest req = (HttpWebRequest)WebRequest.Create(baseUrl.TrimEnd('/') + "/v1/models");
                req.Timeout = 5000;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (StreamReader sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string json = sr.ReadToEnd();
                    Dictionary<string, object> obj = _json.Deserialize<Dictionary<string, object>>(json);
                    if (obj != null && obj.ContainsKey("data"))
                    {
                        var en = obj["data"] as System.Collections.IEnumerable;
                        foreach (object item in en)
                        {
                            var dict = item as Dictionary<string, object>;
                            string id = Convert.ToString(dict["id"]);
                            if (!string.IsNullOrEmpty(id) && !IsEmbeddingModel(id)) list.Add(id);
                        }
                    }
                }
            }
            catch { }

            return list;
        }

        private static bool IsEmbeddingModel(string id)
        {
            string lower = id.ToLowerInvariant();
            return lower.Contains("embed") || lower.Contains("bge-") || lower.Contains("nomic-embed");
        }
    }

    // Shim for old C# 5 compiler — remove when moving to modern toolchain.
    internal class JavaScriptSerializer : System.Web.Script.Serialization.JavaScriptSerializer { }

    internal static class WebRequestExtensions
    {
        public static void SetReferrer(this HttpWebRequest req, string referrer) { }
    }
}