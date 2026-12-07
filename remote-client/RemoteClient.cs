// 어썸오피스 원격지원 — 거래처용 무설치 프로그램 (단일 .exe, .NET Framework 4.8)
//
//  · 실행하면 6자리 번호가 뜨고, 직원이 웹 콘솔(https://asome.co.kr/remote/)에서 그 번호를 넣으면
//    이 PC 의 주 모니터 화면을 보며 마우스·키보드를 제어할 수 있다.
//  · 설치 없음. Windows 10/11 에 기본 포함된 .NET Framework 로 바로 실행된다.
//  · 서버: https://remote.asome.co.kr (Cloudflare Worker + Durable Objects)
//
// 빌드 (GitHub Actions, windows-latest):
//   csc.exe /target:winexe /out:awesome-remote.exe /reference:System.dll
//           /reference:System.Drawing.dll /reference:System.Windows.Forms.dll RemoteClient.cs

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Net.WebSockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("어썸오피스 원격지원")]
[assembly: System.Reflection.AssemblyDescription("어썸오피스 거래처 A/S용 무설치 원격지원 프로그램")]
[assembly: System.Reflection.AssemblyProduct("어썸오피스")]
[assembly: System.Reflection.AssemblyCompany("어썸오피스")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.0.0.0")]

namespace AsomeRemote
{
    internal static class Program
    {
        private static Mutex _mutex;

        [STAThread]
        private static void Main()
        {
            bool created;
            _mutex = new Mutex(true, "AsomeRemoteSupport_SingleInstance", out created);
            if (!created)
            {
                MessageBox.Show("어썸오피스 원격지원이 이미 실행 중입니다.\n화면에 떠 있는 6자리 번호를 알려 주세요.",
                    "어썸오피스 원격지원", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            try { Native.SetProcessDPIAware(); }
            catch { }

            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                ServicePointManager.Expect100Continue = false;
            }
            catch { }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }

    internal sealed class MainForm : Form
    {
        private const string ServerBase = "wss://remote.asome.co.kr";

        private readonly Label _codeLabel;
        private readonly Label _statusLabel;
        private readonly Label _hintLabel;
        private readonly Button _endButton;
        private readonly Button _copyButton;

        private readonly Session _session;
        private string _code;

        public MainForm()
        {
            Text = "어썸오피스 원격지원";
            ClientSize = new Size(430, 400);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(11, 23, 39);
            ForeColor = Color.White;
            Font = new Font("맑은 고딕", 9.5f);
            AutoScaleMode = AutoScaleMode.Dpi;

            var brand = new Label();
            brand.Text = "어썸오피스";
            brand.Font = new Font("맑은 고딕", 10.5f, FontStyle.Bold);
            brand.ForeColor = Color.FromArgb(147, 178, 216);
            brand.AutoSize = true;
            brand.Location = new Point(30, 24);
            Controls.Add(brand);

            var title = new Label();
            title.Text = "원격지원";
            title.Font = new Font("맑은 고딕", 16f, FontStyle.Bold);
            title.ForeColor = Color.White;
            title.AutoSize = true;
            title.Location = new Point(28, 48);
            Controls.Add(title);

            var caption = new Label();
            caption.Text = "아래 번호를 담당자에게 알려주세요";
            caption.Font = new Font("맑은 고딕", 10f);
            caption.ForeColor = Color.FromArgb(160, 178, 198);
            caption.AutoSize = true;
            caption.Location = new Point(30, 100);
            Controls.Add(caption);

            _codeLabel = new Label();
            _codeLabel.Text = "000 000";
            _codeLabel.Font = new Font("맑은 고딕", 40f, FontStyle.Bold);
            _codeLabel.ForeColor = Color.White;
            _codeLabel.BackColor = Color.FromArgb(21, 38, 60);
            _codeLabel.TextAlign = ContentAlignment.MiddleCenter;
            _codeLabel.Bounds = new Rectangle(30, 130, 370, 96);

            var codePanel = new Panel();
            codePanel.BackColor = Color.FromArgb(21, 38, 60);
            codePanel.Bounds = new Rectangle(30, 130, 370, 96);
            codePanel.Controls.Add(_codeLabel);
            _codeLabel.Bounds = new Rectangle(0, 0, 370, 96);
            Controls.Add(codePanel);

            _statusLabel = new Label();
            _statusLabel.Text = "서버에 연결하는 중…";
            _statusLabel.Font = new Font("맑은 고딕", 11f, FontStyle.Bold);
            _statusLabel.ForeColor = Color.FromArgb(245, 158, 11);
            _statusLabel.AutoSize = true;
            _statusLabel.Location = new Point(30, 242);
            Controls.Add(_statusLabel);

            _hintLabel = new Label();
            _hintLabel.Text = "창을 닫으면 원격지원이 종료됩니다.\n담당자가 연결하면 이 창에 표시됩니다.";
            _hintLabel.Font = new Font("맑은 고딕", 9f);
            _hintLabel.ForeColor = Color.FromArgb(138, 156, 178);
            _hintLabel.AutoSize = true;
            _hintLabel.Location = new Point(30, 270);
            Controls.Add(_hintLabel);

            _copyButton = new Button();
            _copyButton.Text = "번호 복사";
            _copyButton.Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold);
            _copyButton.FlatStyle = FlatStyle.Flat;
            _copyButton.FlatAppearance.BorderColor = Color.FromArgb(46, 66, 92);
            _copyButton.BackColor = Color.FromArgb(21, 38, 60);
            _copyButton.ForeColor = Color.FromArgb(214, 228, 243);
            _copyButton.Bounds = new Rectangle(30, 330, 150, 44);
            _copyButton.Click += OnCopyClick;
            Controls.Add(_copyButton);

            _endButton = new Button();
            _endButton.Text = "연결 끊기";
            _endButton.Font = new Font("맑은 고딕", 9.5f, FontStyle.Bold);
            _endButton.FlatStyle = FlatStyle.Flat;
            _endButton.FlatAppearance.BorderColor = Color.FromArgb(127, 29, 29);
            _endButton.BackColor = Color.FromArgb(127, 29, 29);
            _endButton.ForeColor = Color.White;
            _endButton.Bounds = new Rectangle(250, 330, 150, 44);
            _endButton.Click += OnEndClick;
            Controls.Add(_endButton);

            _code = NewCode();
            _codeLabel.Text = FormatCode(_code);

            _session = new Session(this, ServerBase);
            Shown += delegate { _session.Start(_code); };
            FormClosing += delegate { _session.Stop(); };
        }

        public string Code { get { return _code; } }

        public static string NewCode()
        {
            var rnd = new Random(Guid.NewGuid().GetHashCode());
            return rnd.Next(100000, 1000000).ToString();
        }

        public static string FormatCode(string code)
        {
            if (code == null || code.Length != 6) return code;
            return code.Substring(0, 3) + " " + code.Substring(3);
        }

        private void OnCopyClick(object sender, EventArgs e)
        {
            try
            {
                Clipboard.SetText(_code);
                _copyButton.Text = "복사됨 ✓";
                var timer = new System.Windows.Forms.Timer();
                timer.Interval = 1500;
                timer.Tick += delegate
                {
                    timer.Stop();
                    timer.Dispose();
                    _copyButton.Text = "번호 복사";
                };
                timer.Start();
            }
            catch { }
        }

        private void OnEndClick(object sender, EventArgs e)
        {
            var answer = MessageBox.Show("원격지원 연결을 끊고 새 번호를 만들까요?",
                "연결 끊기", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (answer != DialogResult.Yes) return;
            _code = NewCode();
            _codeLabel.Text = FormatCode(_code);
            _session.Restart(_code);
        }

        public void UpdateCode(string code)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((MethodInvoker)delegate { UpdateCode(code); }); }
                catch { }
                return;
            }
            _codeLabel.Text = FormatCode(code);
        }

        public void SetStatus(string text, Color color)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((MethodInvoker)delegate { SetStatus(text, color); }); }
                catch { }
                return;
            }
            _statusLabel.Text = text;
            _statusLabel.ForeColor = color;
        }

        public void SetClipboard(string text)
        {
            if (InvokeRequired)
            {
                try { BeginInvoke((MethodInvoker)delegate { SetClipboard(text); }); }
                catch { }
                return;
            }
            try
            {
                if (text != null) Clipboard.SetText(text);
            }
            catch { }
        }
    }

    internal sealed class Session
    {
        private static readonly Color Amber = Color.FromArgb(245, 158, 11);
        private static readonly Color Green = Color.FromArgb(34, 197, 94);
        private static readonly Color Red = Color.FromArgb(248, 113, 113);

        private readonly MainForm _form;
        private readonly string _server;
        private readonly object _sendLock = new object();
        private readonly Capture _capture = new Capture();
        private readonly ManualResetEvent _stop = new ManualResetEvent(false);

        private ClientWebSocket _ws;
        private Thread _worker;
        private Thread _captureThread;
        private string _code;
        private volatile bool _viewerPresent;
        private volatile bool _running;
        private volatile bool _forceReconnect;
        private long _lastSentTick;

        public Session(MainForm form, string server)
        {
            _form = form;
            _server = server;
        }

        public void Start(string code)
        {
            _code = code;
            _running = true;
            _stop.Reset();
            _worker = new Thread(WorkerLoop);
            _worker.IsBackground = true;
            _worker.Name = "asome-remote-worker";
            _worker.Start();
            _captureThread = new Thread(CaptureLoop);
            _captureThread.IsBackground = true;
            _captureThread.Name = "asome-remote-capture";
            _captureThread.Start();
        }

        public void Restart(string code)
        {
            _code = code;
            _viewerPresent = false;
            _forceReconnect = true;
            ClientWebSocket ws = _ws;
            if (ws != null)
            {
                try { ws.Abort(); } catch { }
            }
            _form.SetStatus("새 번호로 연결하는 중…", Amber);
        }

        public void Stop()
        {
            _running = false;
            _stop.Set();
            ClientWebSocket ws = _ws;
            if (ws != null)
            {
                try { ws.Abort(); } catch { }
            }
        }

        private void WorkerLoop()
        {
            while (_running)
            {
                _forceReconnect = false;
                ClientWebSocket ws = null;
                try
                {
                    _form.SetStatus("서버에 연결하는 중…", Amber);
                    ws = new ClientWebSocket();
                    ws.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
                    using (var cts = new CancellationTokenSource())
                    {
                        cts.CancelAfter(15000);
                        string url = _server + "/ws/host?code=" + _code;
                        ws.ConnectAsync(new Uri(url), cts.Token).GetAwaiter().GetResult();
                    }
                    _ws = ws;
                    _form.SetStatus("연결 대기 중", Amber);
                    ReceiveLoop(ws);
                }
                catch (Exception ex)
                {
                    if (!_running) break;
                    string message = ex.ToString();
                    if (message.IndexOf("409") >= 0)
                    {
                        // 이미 쓰는 번호 — 새 번호를 만들어 화면에도 바로 보여 준다
                        _code = MainForm.NewCode();
                        _form.UpdateCode(_code);
                        _form.SetStatus("새 번호로 다시 연결하는 중…", Amber);
                        Thread.Sleep(700);
                        continue;
                    }
                    _form.SetStatus("서버 연결 실패 · 다시 시도 중", Red);
                }
                finally
                {
                    _viewerPresent = false;
                    if (ws != null)
                    {
                        try { ws.Dispose(); } catch { }
                    }
                    if (object.ReferenceEquals(_ws, ws)) _ws = null;
                }

                if (!_running) break;
                if (_forceReconnect) continue;
                _stop.WaitOne(3000);
                if (_running) _form.SetStatus("연결 대기 중", Amber);
            }
        }

        private void ReceiveLoop(ClientWebSocket ws)
        {
            var buffer = new byte[8192];
            var ms = new MemoryStream();

            while (_running && ws.State == WebSocketState.Open)
            {
                ms.SetLength(0);
                WebSocketReceiveResult result;
                do
                {
                    result = ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None).GetAwaiter().GetResult();
                    if (result.MessageType == WebSocketMessageType.Close)
                    {
                        return;
                    }
                    ms.Write(buffer, 0, result.Count);
                    if (ms.Length > 1024 * 1024) return;
                }
                while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    HandleText(Encoding.UTF8.GetString(ms.ToArray()));
                }
            }
        }

        private void HandleText(string json)
        {
            string type = Json.Str(json, "t");
            if (type == null) return;

            if (type == "viewer_joined")
            {
                _viewerPresent = true;
                _form.SetStatus("어썸오피스 연결됨", Green);
                SendMeta();
                return;
            }
            if (type == "viewer_left")
            {
                _viewerPresent = false;
                _form.SetStatus("연결 대기 중", Amber);
                return;
            }

            if (!_viewerPresent) _viewerPresent = true;

            switch (type)
            {
                case "m":
                    Native.MoveCursor((int)Json.Num(json, "x", 0), (int)Json.Num(json, "y", 0));
                    break;
                case "md":
                    Native.MoveCursor((int)Json.Num(json, "x", 0), (int)Json.Num(json, "y", 0));
                    Native.MouseButton((int)Json.Num(json, "b", 0), true);
                    break;
                case "mu":
                    Native.MouseButton((int)Json.Num(json, "b", 0), false);
                    break;
                case "cw":
                    Native.Wheel((int)Json.Num(json, "d", 0));
                    break;
                case "k":
                    Native.Key((int)Json.Num(json, "vk", 0), Json.Bool(json, "down"));
                    break;
                case "macro":
                    Native.Macro(Json.Str(json, "name"));
                    break;
                case "clip":
                    _form.SetClipboard(Json.Str(json, "text"));
                    break;
                case "q":
                    ApplyQuality((int)Json.Num(json, "level", 1));
                    SendMeta();
                    break;
            }
        }

        private void ApplyQuality(int level)
        {
            if (level <= 0) _capture.Configure(1280, 42, 6);
            else if (level >= 2) _capture.Configure(1920, 72, 10);
            else _capture.Configure(1600, 55, 8);
        }

        private void SendMeta()
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            SendText("{\"t\":\"meta\",\"w\":" + b.Width + ",\"h\":" + b.Height + ",\"fps\":" + _capture.Fps + "}");
        }

        private void CaptureLoop()
        {
            ApplyQuality(1);
            uint lastHash = 0;
            while (_running)
            {
                if (!_viewerPresent)
                {
                    Thread.Sleep(150);
                    continue;
                }
                ClientWebSocket ws = _ws;
                if (ws == null || ws.State != WebSocketState.Open)
                {
                    Thread.Sleep(150);
                    continue;
                }

                int width, height;
                long started = Stopwatch.GetTimestamp();
                byte[] jpeg;
                try
                {
                    jpeg = _capture.Grab(out width, out height);
                }
                catch
                {
                    Thread.Sleep(400);
                    continue;
                }
                if (jpeg == null || jpeg.Length == 0)
                {
                    Thread.Sleep(120);
                    continue;
                }

                uint hash = Fnv(jpeg);
                long now = Environment.TickCount;
                bool changed = hash != lastHash;
                if (!changed && now - Interlocked.Read(ref _lastSentTick) < 2500)
                {
                    Thread.Sleep(80);
                    continue;
                }

                SendBinary(jpeg);
                lastHash = hash;
                Interlocked.Exchange(ref _lastSentTick, now);

                int targetMs = changed ? 1000 / Math.Max(1, _capture.Fps) : 450;
                long elapsed = (Stopwatch.GetTimestamp() - started) * 1000 / Stopwatch.Frequency;
                int wait = targetMs - (int)elapsed;
                if (wait > 5) Thread.Sleep(wait);
            }
        }

        private static uint Fnv(byte[] data)
        {
            uint hash = 2166136261;
            for (int i = 0; i < data.Length; i += 9)
            {
                hash ^= data[i];
                hash *= 16777619;
            }
            return hash;
        }

        private void SendText(string text)
        {
            ClientWebSocket ws = _ws;
            if (ws == null || ws.State != WebSocketState.Open) return;
            byte[] data = Encoding.UTF8.GetBytes(text);
            lock (_sendLock)
            {
                try
                {
                    ws.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Text, true, CancellationToken.None)
                      .Wait(4000);
                }
                catch { }
            }
        }

        private void SendBinary(byte[] data)
        {
            ClientWebSocket ws = _ws;
            if (ws == null || ws.State != WebSocketState.Open) return;
            lock (_sendLock)
            {
                try
                {
                    ws.SendAsync(new ArraySegment<byte>(data), WebSocketMessageType.Binary, true, CancellationToken.None)
                      .Wait(4000);
                }
                catch { }
            }
        }
    }

    internal sealed class Capture : IDisposable
    {
        private Bitmap _full;
        private Bitmap _scaled;
        private ImageCodecInfo _jpeg;
        private EncoderParameters _params;
        private int _maxWidth = 1600;
        private int _quality = 55;
        private int _fps = 10;

        public int Fps { get { return _fps; } }

        public void Configure(int maxWidth, int quality, int fps)
        {
            _maxWidth = maxWidth;
            _quality = quality;
            _fps = fps;
            if (_params == null) _params = new EncoderParameters(1);
            _params.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, (long)quality);
        }

        public byte[] Grab(out int width, out int height)
        {
            width = 0;
            height = 0;
            Rectangle bounds = Screen.PrimaryScreen.Bounds;
            if (bounds.Width <= 0 || bounds.Height <= 0) return null;

            if (_full == null || _full.Width != bounds.Width || _full.Height != bounds.Height)
            {
                if (_full != null) _full.Dispose();
                _full = new Bitmap(bounds.Width, bounds.Height, PixelFormat.Format24bppRgb);
            }

            using (Graphics g = Graphics.FromImage(_full))
            {
                g.CopyFromScreen(bounds.Left, bounds.Top, 0, 0, bounds.Size, CopyPixelOperation.SourceCopy);
            }

            double scale = Math.Min(1.0, (double)_maxWidth / bounds.Width);
            int w = Math.Max(16, (int)Math.Round(bounds.Width * scale));
            int h = Math.Max(16, (int)Math.Round(bounds.Height * scale));
            if (_scaled == null || _scaled.Width != w || _scaled.Height != h)
            {
                if (_scaled != null) _scaled.Dispose();
                _scaled = new Bitmap(w, h, PixelFormat.Format24bppRgb);
            }

            using (Graphics g2 = Graphics.FromImage(_scaled))
            {
                g2.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                g2.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighSpeed;
                g2.DrawImage(_full, new Rectangle(0, 0, w, h));
            }

            if (_jpeg == null) _jpeg = FindJpegCodec();
            if (_jpeg == null) return null;

            width = w;
            height = h;
            using (var ms = new MemoryStream(160000))
            {
                _scaled.Save(ms, _jpeg, _params);
                return ms.ToArray();
            }
        }

        private static ImageCodecInfo FindJpegCodec()
        {
            foreach (ImageCodecInfo codec in ImageCodecInfo.GetImageEncoders())
            {
                if (codec.FormatID == ImageFormat.Jpeg.Guid) return codec;
            }
            return null;
        }

        public void Dispose()
        {
            if (_full != null) _full.Dispose();
            if (_scaled != null) _scaled.Dispose();
        }
    }

    internal static class Json
    {
        public static string Str(string json, string key)
        {
            int i = ValueStart(json, key);
            if (i < 0 || i >= json.Length || json[i] != '"') return null;
            i++;
            var sb = new StringBuilder();
            while (i < json.Length)
            {
                char c = json[i++];
                if (c == '"') break;
                if (c == '\\' && i < json.Length)
                {
                    char esc = json[i++];
                    switch (esc)
                    {
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'u':
                            if (i + 4 <= json.Length)
                            {
                                int code = Convert.ToInt32(json.Substring(i, 4), 16);
                                sb.Append((char)code);
                                i += 4;
                            }
                            break;
                        default: sb.Append(esc); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        public static double Num(string json, string key, double fallback)
        {
            int i = ValueStart(json, key);
            if (i < 0) return fallback;
            int start = i;
            while (i < json.Length && (char.IsDigit(json[i]) || json[i] == '-' || json[i] == '+' ||
                                       json[i] == '.' || json[i] == 'e' || json[i] == 'E')) i++;
            double value;
            if (double.TryParse(json.Substring(start, i - start), System.Globalization.NumberStyles.Float,
                                System.Globalization.CultureInfo.InvariantCulture, out value)) return value;
            return fallback;
        }

        public static bool Bool(string json, string key)
        {
            int i = ValueStart(json, key);
            if (i < 0) return false;
            return json.Substring(i).StartsWith("true", StringComparison.OrdinalIgnoreCase);
        }

        private static int ValueStart(string json, string key)
        {
            if (json == null) return -1;
            string pattern = "\"" + key + "\"";
            int i = json.IndexOf(pattern, StringComparison.Ordinal);
            if (i < 0) return -1;
            i = json.IndexOf(':', i + pattern.Length);
            if (i < 0) return -1;
            i++;
            while (i < json.Length && (json[i] == ' ' || json[i] == '\t')) i++;
            return i < json.Length ? i : -1;
        }
    }

    internal static class Native
    {
        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetCursorPos(int x, int y);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint count, INPUT[] inputs, int size);

        private const uint INPUT_MOUSE = 0;
        private const uint INPUT_KEYBOARD = 1;

        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;
        private const uint MOUSEEVENTF_RIGHTDOWN = 0x0008;
        private const uint MOUSEEVENTF_RIGHTUP = 0x0010;
        private const uint MOUSEEVENTF_MIDDLEDOWN = 0x0020;
        private const uint MOUSEEVENTF_MIDDLEUP = 0x0040;
        private const uint MOUSEEVENTF_WHEEL = 0x0800;

        private const uint KEYEVENTF_EXTENDEDKEY = 0x0001;
        private const uint KEYEVENTF_KEYUP = 0x0002;

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        public static void MoveCursor(double nx, double ny)
        {
            Rectangle b = Screen.PrimaryScreen.Bounds;
            int x = b.Left + (int)Math.Round(Math.Max(0, Math.Min(1, nx)) * (b.Width - 1));
            int y = b.Top + (int)Math.Round(Math.Max(0, Math.Min(1, ny)) * (b.Height - 1));
            SetCursorPos(x, y);
        }

        public static void MouseButton(int button, bool down)
        {
            uint flag;
            if (button == 2) flag = down ? MOUSEEVENTF_RIGHTDOWN : MOUSEEVENTF_RIGHTUP;
            else if (button == 1) flag = down ? MOUSEEVENTF_MIDDLEDOWN : MOUSEEVENTF_MIDDLEUP;
            else flag = down ? MOUSEEVENTF_LEFTDOWN : MOUSEEVENTF_LEFTUP;

            var inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dwFlags = flag;
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void Wheel(int delta)
        {
            var inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dwFlags = MOUSEEVENTF_WHEEL;
            inputs[0].U.mi.mouseData = unchecked((uint)delta);
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void Key(int vk, bool down)
        {
            if (vk <= 0) return;
            SendKey(vk, down);
        }

        private static void SendKey(int vk, bool down)
        {
            var inputs = new INPUT[1];
            inputs[0].type = INPUT_KEYBOARD;
            inputs[0].U.ki.wVk = (ushort)vk;
            inputs[0].U.ki.wScan = 0;
            inputs[0].U.ki.dwFlags = (down ? 0u : KEYEVENTF_KEYUP) | (IsExtended(vk) ? KEYEVENTF_EXTENDEDKEY : 0u);
            SendInput(1, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static bool IsExtended(int vk)
        {
            switch (vk)
            {
                case 33: case 34: case 35: case 36: case 37: case 38: case 39: case 40:
                case 44: case 45: case 46: case 111: case 144: case 145: case 163: case 165:
                    return true;
                default:
                    return false;
            }
        }

        public static void Macro(string name)
        {
            if (name == null) return;
            switch (name)
            {
                case "winr":
                    SendKey(0x5B, true);
                    SendKey(0x52, true);
                    SendKey(0x52, false);
                    SendKey(0x5B, false);
                    break;
                case "taskmgr":
                    SendKey(0x11, true);
                    SendKey(0x10, true);
                    SendKey(0x1B, true);
                    SendKey(0x1B, false);
                    SendKey(0x10, false);
                    SendKey(0x11, false);
                    break;
                case "alttab":
                    SendKey(0x12, true);
                    SendKey(0x09, true);
                    SendKey(0x09, false);
                    SendKey(0x12, false);
                    break;
                case "paste":
                    SendKey(0x11, true);
                    SendKey(0x56, true);
                    SendKey(0x56, false);
                    SendKey(0x11, false);
                    break;
                case "copy":
                    SendKey(0x11, true);
                    SendKey(0x43, true);
                    SendKey(0x43, false);
                    SendKey(0x11, false);
                    break;
            }
        }
    }
}
