using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace CatDanty
{
    static class Native
    {
        [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT pt);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wp, IntPtr lp);
        [DllImport("user32.dll")] public static extern bool ReleaseCapture();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT r);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, IntPtr pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION pblend, int flags);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr obj);

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx; public int cy; public SIZE(int x, int y) { cx = x; cy = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct RECT { public int left, top, right, bottom; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte Op; public byte Flags; public byte Alpha; public byte Format; }

        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WM_LBUTTONDOWN = 0x0201;
        public const int WM_NCLBUTTONDOWN = 0x00A1;
        public const int HTCAPTION = 2;
        public const int ULW_ALPHA = 0x02;
        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOACTIVATE = 0x0010;

        public static bool Down(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }
    }

    static class WinMM
    {
        [StructLayout(LayoutKind.Sequential)]
        public struct WAVEFORMATEX { public ushort wFormatTag; public ushort nChannels; public uint nSamplesPerSec; public uint nAvgBytesPerSec; public ushort nBlockAlign; public ushort wBitsPerSample; public ushort cbSize; }
        [StructLayout(LayoutKind.Sequential)]
        public struct WAVEHDR { public IntPtr lpData; public uint dwBufferLength; public uint dwBytesRecorded; public IntPtr dwUser; public uint dwFlags; public uint dwLoops; public IntPtr lpNext; public IntPtr reserved; }

        [DllImport("winmm.dll")] public static extern int waveInGetNumDevs();
        [DllImport("winmm.dll")] public static extern int waveInOpen(out IntPtr hwi, uint uDeviceID, ref WAVEFORMATEX fmt, IntPtr cb, IntPtr inst, uint flags);
        [DllImport("winmm.dll")] public static extern int waveInClose(IntPtr hwi);
        [DllImport("winmm.dll")] public static extern int waveInPrepareHeader(IntPtr hwi, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] public static extern int waveInUnprepareHeader(IntPtr hwi, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] public static extern int waveInAddBuffer(IntPtr hwi, IntPtr hdr, uint size);
        [DllImport("winmm.dll")] public static extern int waveInStart(IntPtr hwi);
        [DllImport("winmm.dll")] public static extern int waveInStop(IntPtr hwi);
        [DllImport("winmm.dll")] public static extern int waveInReset(IntPtr hwi);

        public const uint WAVE_MAPPER = 0xFFFFFFFF;
        public const uint CALLBACK_NULL = 0;
        public const ushort WAVE_FORMAT_PCM = 1;
        public const uint WHDR_DONE = 1;
    }

    class Mic
    {
        IntPtr hwi = IntPtr.Zero;
        readonly List<IntPtr> headers = new List<IntPtr>();
        int bufBytes;
        short[] scratch;
        readonly int hdrSize = Marshal.SizeOf(typeof(WinMM.WAVEHDR));
        public bool Ativo { get; private set; }

        public bool Start(int device, int sampleRate)
        {
            try
            {
                if (WinMM.waveInGetNumDevs() <= 0) return false;
                WinMM.WAVEFORMATEX fmt = new WinMM.WAVEFORMATEX();
                fmt.wFormatTag = WinMM.WAVE_FORMAT_PCM;
                fmt.nChannels = 1;
                fmt.nSamplesPerSec = (uint)sampleRate;
                fmt.wBitsPerSample = 16;
                fmt.nBlockAlign = (ushort)(fmt.nChannels * fmt.wBitsPerSample / 8);
                fmt.nAvgBytesPerSec = fmt.nSamplesPerSec * fmt.nBlockAlign;
                uint dev = device < 0 ? WinMM.WAVE_MAPPER : (uint)device;
                if (WinMM.waveInOpen(out hwi, dev, ref fmt, IntPtr.Zero, IntPtr.Zero, WinMM.CALLBACK_NULL) != 0) return false;
                bufBytes = sampleRate / 50 * 2;
                scratch = new short[bufBytes / 2];
                for (int i = 0; i < 4; i++)
                {
                    IntPtr data = Marshal.AllocHGlobal(bufBytes);
                    WinMM.WAVEHDR h = new WinMM.WAVEHDR { lpData = data, dwBufferLength = (uint)bufBytes };
                    IntPtr hp = Marshal.AllocHGlobal(hdrSize);
                    Marshal.StructureToPtr(h, hp, false);
                    if (WinMM.waveInPrepareHeader(hwi, hp, (uint)hdrSize) != 0) { Marshal.FreeHGlobal(hp); Marshal.FreeHGlobal(data); continue; }
                    WinMM.waveInAddBuffer(hwi, hp, (uint)hdrSize);
                    headers.Add(hp);
                }
                if (headers.Count == 0) { Stop(); return false; }
                WinMM.waveInStart(hwi);
                Ativo = true;
                return true;
            }
            catch { Stop(); return false; }
        }

        public double ReadRms()
        {
            if (!Ativo) return 0;
            double best = -1;
            foreach (IntPtr hp in headers)
            {
                WinMM.WAVEHDR h = (WinMM.WAVEHDR)Marshal.PtrToStructure(hp, typeof(WinMM.WAVEHDR));
                if ((h.dwFlags & WinMM.WHDR_DONE) == 0) continue;
                int n = (int)h.dwBytesRecorded / 2;
                if (n > 0)
                {
                    if (n > scratch.Length) n = scratch.Length;
                    Marshal.Copy(h.lpData, scratch, 0, n);
                    double sum = 0;
                    for (int i = 0; i < n; i++) { double s = scratch[i] / 32768.0; sum += s * s; }
                    double rms = Math.Sqrt(sum / n);
                    if (rms > best) best = rms;
                }
                h.dwFlags &= ~WinMM.WHDR_DONE;
                Marshal.StructureToPtr(h, hp, false);
                WinMM.waveInAddBuffer(hwi, hp, (uint)hdrSize);
            }
            return best;
        }

        public void Stop()
        {
            Ativo = false;
            try
            {
                if (hwi != IntPtr.Zero)
                {
                    WinMM.waveInStop(hwi);
                    WinMM.waveInReset(hwi);
                    foreach (IntPtr hp in headers)
                    {
                        WinMM.waveInUnprepareHeader(hwi, hp, (uint)hdrSize);
                        WinMM.WAVEHDR h = (WinMM.WAVEHDR)Marshal.PtrToStructure(hp, typeof(WinMM.WAVEHDR));
                        if (h.lpData != IntPtr.Zero) Marshal.FreeHGlobal(h.lpData);
                        Marshal.FreeHGlobal(hp);
                    }
                    headers.Clear();
                    WinMM.waveInClose(hwi);
                    hwi = IntPtr.Zero;
                }
            }
            catch { }
        }
    }

    class Config
    {
        public string Pasta = "assets";
        public int Fps = 24;
        public double Escala = 1.0;
        public bool Topo = true;
        public bool Travado = true;
        public bool JanelaVisivel = false;
        public bool ServidorObs = true;
        public int Porta = 8787;
        public int X = 40;
        public int Y = 40;
        public int MouseSensibilidade = 3;
        public bool MicLigado = true;
        public int MicDispositivo = -1;
        public double MicGanho = 1.4;

        public static Config Load(string path)
        {
            Config c = new Config();
            if (!File.Exists(path)) return c;
            foreach (string raw in File.ReadAllLines(path))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                int eq = line.IndexOf('=');
                if (eq <= 0) continue;
                string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                string v = line.Substring(eq + 1).Trim();
                switch (k)
                {
                    case "pasta": if (v.Length > 0) c.Pasta = v; break;
                    case "fps": c.Fps = ParseInt(v, c.Fps); break;
                    case "escala": c.Escala = ParseDouble(v, c.Escala); break;
                    case "sempre_no_topo": c.Topo = ParseBool(v, c.Topo); break;
                    case "travado": c.Travado = ParseBool(v, c.Travado); break;
                    case "janela_visivel": c.JanelaVisivel = ParseBool(v, c.JanelaVisivel); break;
                    case "servidor_obs": c.ServidorObs = ParseBool(v, c.ServidorObs); break;
                    case "porta": c.Porta = ParseInt(v, c.Porta); break;
                    case "x": c.X = ParseInt(v, c.X); break;
                    case "y": c.Y = ParseInt(v, c.Y); break;
                    case "mouse_sensibilidade": c.MouseSensibilidade = ParseInt(v, c.MouseSensibilidade); break;
                    case "mic_ligado": c.MicLigado = ParseBool(v, c.MicLigado); break;
                    case "mic_dispositivo": c.MicDispositivo = ParseInt(v, c.MicDispositivo); break;
                    case "mic_ganho": c.MicGanho = ParseDouble(v, c.MicGanho); break;
                }
            }
            if (c.Fps < 1) c.Fps = 1;
            if (c.Fps > 60) c.Fps = 60;
            if (c.Escala < 0.2) c.Escala = 0.2;
            if (c.Escala > 4.0) c.Escala = 4.0;
            if (c.Porta < 1024 || c.Porta > 65535) c.Porta = 8787;
            if (c.MouseSensibilidade < 1) c.MouseSensibilidade = 1;
            if (c.MicGanho < 0.1) c.MicGanho = 0.1;
            if (c.MicGanho > 20) c.MicGanho = 20;
            return c;
        }

        static int ParseInt(string v, int def) { int r; return int.TryParse(v.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out r) ? r : def; }
        static double ParseDouble(string v, double def) { double r; return double.TryParse(v.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out r) ? r : def; }
        static bool ParseBool(string v, bool def)
        {
            string s = v.Trim().ToLowerInvariant();
            if (s == "true" || s == "sim" || s == "1") return true;
            if (s == "false" || s == "nao" || s == "não" || s == "0") return false;
            return def;
        }

        public void Save(string path)
        {
            List<string> l = new List<string>();
            l.Add("pasta=" + Pasta);
            l.Add("fps=" + Fps.ToString(CultureInfo.InvariantCulture));
            l.Add("escala=" + Escala.ToString(CultureInfo.InvariantCulture));
            l.Add("sempre_no_topo=" + (Topo ? "true" : "false"));
            l.Add("travado=" + (Travado ? "true" : "false"));
            l.Add("janela_visivel=" + (JanelaVisivel ? "true" : "false"));
            l.Add("servidor_obs=" + (ServidorObs ? "true" : "false"));
            l.Add("porta=" + Porta.ToString(CultureInfo.InvariantCulture));
            l.Add("mouse_sensibilidade=" + MouseSensibilidade.ToString(CultureInfo.InvariantCulture));
            l.Add("mic_ligado=" + (MicLigado ? "true" : "false"));
            l.Add("mic_dispositivo=" + MicDispositivo.ToString(CultureInfo.InvariantCulture));
            l.Add("mic_ganho=" + MicGanho.ToString(CultureInfo.InvariantCulture));
            l.Add("x=" + X.ToString(CultureInfo.InvariantCulture));
            l.Add("y=" + Y.ToString(CultureInfo.InvariantCulture));
            try { File.WriteAllLines(path, l.ToArray()); } catch { }
        }
    }

    class Anim
    {
        public readonly string Name;
        readonly string[] files;
        readonly Bitmap[] cache;
        public Anim(string name, string[] files) { Name = name; this.files = files; cache = new Bitmap[files.Length]; }
        public int Count { get { return files.Length; } }
        public Bitmap Frame(int i)
        {
            if (i < 0 || i >= files.Length) return null;
            if (cache[i] == null) cache[i] = Img.Load(files[i]);
            return cache[i];
        }
    }

    static class Img
    {
        public static Bitmap Load(string path)
        {
            using (FileStream fs = File.OpenRead(path))
            using (Image img = Image.FromStream(fs, false, true))
                return new Bitmap(img);
        }

        public static Bitmap CropToContent(Bitmap src, out int offX, out int offY)
        {
            offX = 0; offY = 0;
            Rectangle r = new Rectangle(0, 0, src.Width, src.Height);
            System.Drawing.Imaging.BitmapData d = src.LockBits(r, System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            int minX = src.Width, minY = src.Height, maxX = -1, maxY = -1;
            try
            {
                int stride = d.Stride;
                byte[] row = new byte[stride];
                for (int y = 0; y < src.Height; y++)
                {
                    Marshal.Copy((IntPtr)(d.Scan0.ToInt64() + (long)y * stride), row, 0, stride);
                    for (int x = 0; x < src.Width; x++)
                        if (row[x * 4 + 3] > 8)
                        {
                            if (x < minX) minX = x; if (x > maxX) maxX = x;
                            if (y < minY) minY = y; if (y > maxY) maxY = y;
                        }
                }
            }
            finally { src.UnlockBits(d); }
            if (maxX < 0) return null;
            offX = minX; offY = minY;
            return src.Clone(new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        }
    }

    class Layer { public Bitmap Bmp; public int X; public int Y; }

    class ObsServer
    {
        class WsClient
        {
            public readonly TcpClient Tcp;
            public readonly NetworkStream Stream;
            public readonly object WriteLock = new object();
            public WsClient(TcpClient tcp, NetworkStream stream) { Tcp = tcp; Stream = stream; }
        }

        readonly List<TcpListener> listeners = new List<TcpListener>();
        readonly List<WsClient> wsClients = new List<WsClient>();
        readonly object wsLock = new object();
        string baseDir;
        string assetsRoot;
        string assetsJson = "{}";
        volatile string stateJson = "{}";
        volatile bool running;
        public bool Active { get; private set; }
        public string LastError { get; private set; }

        public bool Start(int port, string appBaseDir, string assetsDir, string assetsPayload, string initialState)
        {
            baseDir = Path.GetFullPath(appBaseDir);
            assetsRoot = Path.GetFullPath(assetsDir);
            assetsJson = assetsPayload;
            stateJson = initialState;
            running = true;
            LastError = null;

            bool any = TryStartListener(IPAddress.Loopback, port);
            TryStartListener(IPAddress.IPv6Loopback, port);
            Active = any;
            if (!any) running = false;
            return any;
        }

        bool TryStartListener(IPAddress addr, int port)
        {
            try
            {
                TcpListener listener = new TcpListener(addr, port);
                listener.Start();
                listeners.Add(listener);
                Thread t = new Thread(() => AcceptLoop(listener)) { IsBackground = true };
                t.Start();
                return true;
            }
            catch (Exception ex)
            {
                if (LastError == null) LastError = ex.Message;
                return false;
            }
        }

        void AcceptLoop(TcpListener listener)
        {
            while (running)
            {
                try
                {
                    TcpClient client = listener.AcceptTcpClient();
                    ThreadPool.QueueUserWorkItem(_ => HandleClient(client));
                }
                catch
                {
                    if (!running) break;
                }
            }
        }

        public void Broadcast(string json)
        {
            stateJson = json;
            if (!running) return;
            WsClient[] snapshot;
            lock (wsLock)
            {
                if (wsClients.Count == 0) return;
                snapshot = wsClients.ToArray();
            }
            byte[] frame = BuildWsFrame(0x81, Encoding.UTF8.GetBytes(json));
            for (int i = 0; i < snapshot.Length; i++)
            {
                WsClient c = snapshot[i];
                try
                {
                    lock (c.WriteLock)
                    {
                        c.Stream.Write(frame, 0, frame.Length);
                        c.Stream.Flush();
                    }
                }
                catch
                {
                    RemoveWsClient(c);
                }
            }
        }

        void RemoveWsClient(WsClient c)
        {
            lock (wsLock) { wsClients.Remove(c); }
            try { c.Tcp.Close(); } catch { }
        }

        void HandleClient(TcpClient tcp)
        {
            NetworkStream stream = null;
            try
            {
                tcp.ReceiveTimeout = 5000;
                tcp.SendTimeout = 5000;
                stream = tcp.GetStream();

                string headerText = ReadHeaders(stream);
                if (string.IsNullOrEmpty(headerText)) { tcp.Close(); return; }

                string[] lines = headerText.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
                if (lines.Length == 0) { tcp.Close(); return; }
                string[] parts = lines[0].Split(' ');
                if (parts.Length < 2) { tcp.Close(); return; }

                string method = parts[0].ToUpperInvariant();
                string rawUrl = parts[1];
                int qIdx = rawUrl.IndexOf('?');
                string path = qIdx >= 0 ? rawUrl.Substring(0, qIdx) : rawUrl;
                try { path = Uri.UnescapeDataString(path); } catch { }

                string wsKey = null;
                bool isUpgrade = false;
                for (int i = 1; i < lines.Length; i++)
                {
                    int colon = lines[i].IndexOf(':');
                    if (colon <= 0) continue;
                    string hk = lines[i].Substring(0, colon).Trim();
                    string hv = lines[i].Substring(colon + 1).Trim();
                    if (hk.Equals("Upgrade", StringComparison.OrdinalIgnoreCase) && hv.IndexOf("websocket", StringComparison.OrdinalIgnoreCase) >= 0)
                        isUpgrade = true;
                    else if (hk.Equals("Sec-WebSocket-Key", StringComparison.OrdinalIgnoreCase))
                        wsKey = hv;
                }

                if (isUpgrade && !string.IsNullOrEmpty(wsKey) && path == "/ws")
                {
                    HandleWebSocket(tcp, stream, wsKey);
                    return;
                }

                if (method != "GET" && method != "HEAD")
                {
                    SendBytes(stream, "405 Method Not Allowed", "text/plain; charset=utf-8", new byte[0], "no-store", false);
                    tcp.Close();
                    return;
                }

                bool sendBody = method == "GET";
                if (path == "/" || path.Equals("/cat.html", StringComparison.OrdinalIgnoreCase))
                {
                    string htmlPath = Path.Combine(baseDir, "cat.html");
                    if (File.Exists(htmlPath))
                        SendBytes(stream, "200 OK", "text/html; charset=utf-8", File.ReadAllBytes(htmlPath), "no-store", sendBody);
                    else
                        SendBytes(stream, "404 Not Found", "text/plain; charset=utf-8", Encoding.UTF8.GetBytes("cat.html not found"), "no-store", sendBody);
                }
                else if (path == "/api/assets")
                {
                    SendBytes(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(assetsJson), "no-store", sendBody);
                }
                else if (path == "/api/state")
                {
                    SendBytes(stream, "200 OK", "application/json; charset=utf-8", Encoding.UTF8.GetBytes(stateJson), "no-store", sendBody);
                }
                else if (path.StartsWith("/assets/", StringComparison.OrdinalIgnoreCase))
                {
                    string rel = path.Substring("/assets/".Length).Replace('/', Path.DirectorySeparatorChar).TrimStart(Path.DirectorySeparatorChar);
                    string full = Path.GetFullPath(Path.Combine(assetsRoot, rel));
                    string rootPrefix = assetsRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                    if (full.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
                    {
                        string ext = Path.GetExtension(full).ToLowerInvariant();
                        string mime = ext == ".png" ? "image/png"
                            : (ext == ".jpg" || ext == ".jpeg") ? "image/jpeg"
                            : ext == ".webp" ? "image/webp"
                            : ext == ".gif" ? "image/gif"
                            : "application/octet-stream";
                        SendBytes(stream, "200 OK", mime, File.ReadAllBytes(full), "public, max-age=3600", sendBody);
                    }
                    else
                    {
                        SendBytes(stream, "404 Not Found", "text/plain; charset=utf-8", new byte[0], "no-store", sendBody);
                    }
                }
                else
                {
                    SendBytes(stream, "404 Not Found", "text/plain; charset=utf-8", new byte[0], "no-store", sendBody);
                }
                tcp.Close();
            }
            catch
            {
                try { if (stream != null) stream.Close(); } catch { }
                try { tcp.Close(); } catch { }
            }
        }

        void HandleWebSocket(TcpClient tcp, NetworkStream stream, string wsKey)
        {
            tcp.ReceiveTimeout = 0;
            tcp.SendTimeout = 5000;
            byte[] hash;
            using (SHA1 sha1 = SHA1.Create())
                hash = sha1.ComputeHash(Encoding.ASCII.GetBytes(wsKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"));
            string accept = Convert.ToBase64String(hash);
            string resp = "HTTP/1.1 101 Switching Protocols\r\n" +
                          "Upgrade: websocket\r\n" +
                          "Connection: Upgrade\r\n" +
                          "Sec-WebSocket-Accept: " + accept + "\r\n\r\n";
            byte[] respBytes = Encoding.ASCII.GetBytes(resp);
            stream.Write(respBytes, 0, respBytes.Length);
            stream.Flush();

            WsClient client = new WsClient(tcp, stream);
            lock (wsLock) { wsClients.Add(client); }

            try
            {
                byte[] initFrame = BuildWsFrame(0x81, Encoding.UTF8.GetBytes(stateJson));
                lock (client.WriteLock)
                {
                    stream.Write(initFrame, 0, initFrame.Length);
                    stream.Flush();
                }

                byte[] hdr = new byte[2];
                while (running)
                {
                    if (!ReadExact(stream, hdr, 0, 2)) break;
                    int opcode = hdr[0] & 0x0F;
                    bool masked = (hdr[1] & 0x80) != 0;
                    long len = hdr[1] & 0x7F;
                    if (len == 126)
                    {
                        byte[] ext = new byte[2];
                        if (!ReadExact(stream, ext, 0, 2)) break;
                        len = (ext[0] << 8) | ext[1];
                    }
                    else if (len == 127)
                    {
                        byte[] ext = new byte[8];
                        if (!ReadExact(stream, ext, 0, 8)) break;
                        len = 0;
                        for (int i = 0; i < 8; i++) len = (len << 8) | ext[i];
                    }
                    if (len < 0 || len > 1048576) break;

                    byte[] mask = new byte[4];
                    if (masked && !ReadExact(stream, mask, 0, 4)) break;

                    byte[] payload = new byte[len];
                    if (len > 0 && !ReadExact(stream, payload, 0, (int)len)) break;
                    if (masked)
                        for (int i = 0; i < payload.Length; i++) payload[i] ^= mask[i % 4];

                    if (opcode == 0x8)
                    {
                        byte[] closeResp = BuildWsFrame(0x88, new byte[0]);
                        lock (client.WriteLock) { stream.Write(closeResp, 0, closeResp.Length); stream.Flush(); }
                        break;
                    }
                    if (opcode == 0x9)
                    {
                        byte[] pong = BuildWsFrame(0x8A, payload);
                        lock (client.WriteLock) { stream.Write(pong, 0, pong.Length); stream.Flush(); }
                    }
                }
            }
            catch { }
            finally
            {
                RemoveWsClient(client);
            }
        }

        static bool ReadExact(Stream s, byte[] buf, int off, int count)
        {
            int total = 0;
            while (total < count)
            {
                int r = s.Read(buf, off + total, count - total);
                if (r <= 0) return false;
                total += r;
            }
            return true;
        }

        static string ReadHeaders(NetworkStream stream)
        {
            byte[] buf = new byte[16384];
            int total = 0;
            while (total < buf.Length)
            {
                int r = stream.Read(buf, total, buf.Length - total);
                if (r <= 0) break;
                total += r;
                string s = Encoding.UTF8.GetString(buf, 0, total);
                int idx = s.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                if (idx >= 0) return s.Substring(0, idx);
                idx = s.IndexOf("\n\n", StringComparison.Ordinal);
                if (idx >= 0) return s.Substring(0, idx);
            }
            return null;
        }

        static void SendBytes(NetworkStream stream, string status, string contentType, byte[] body, string cacheControl, bool sendBody)
        {
            string hdr = "HTTP/1.1 " + status + "\r\n" +
                         "Content-Type: " + contentType + "\r\n" +
                         "Content-Length: " + body.Length.ToString(CultureInfo.InvariantCulture) + "\r\n" +
                         "Cache-Control: " + cacheControl + "\r\n" +
                         "Access-Control-Allow-Origin: *\r\n" +
                         "Connection: close\r\n\r\n";
            byte[] hb = Encoding.ASCII.GetBytes(hdr);
            stream.Write(hb, 0, hb.Length);
            if (sendBody && body.Length > 0) stream.Write(body, 0, body.Length);
            stream.Flush();
        }

        static byte[] BuildWsFrame(byte firstByte, byte[] payload)
        {
            int len = payload.Length;
            byte[] frame;
            int offset;
            if (len <= 125)
            {
                frame = new byte[2 + len];
                frame[0] = firstByte;
                frame[1] = (byte)len;
                offset = 2;
            }
            else if (len <= 65535)
            {
                frame = new byte[4 + len];
                frame[0] = firstByte;
                frame[1] = 126;
                frame[2] = (byte)((len >> 8) & 0xFF);
                frame[3] = (byte)(len & 0xFF);
                offset = 4;
            }
            else
            {
                frame = new byte[10 + len];
                frame[0] = firstByte;
                frame[1] = 127;
                long l = len;
                for (int i = 0; i < 8; i++) frame[9 - i] = (byte)((l >> (i * 8)) & 0xFF);
                offset = 10;
            }
            Buffer.BlockCopy(payload, 0, frame, offset, len);
            return frame;
        }

        public static string JsonEscape(string s)
        {
            if (s == null) return "\"\"";
            StringBuilder sb = new StringBuilder(s.Length + 4);
            sb.Append('"');
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\r') sb.Append("\\r");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\t') sb.Append("\\t");
                else sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }

        public void Stop()
        {
            running = false;
            Active = false;
            foreach (TcpListener l in listeners)
                try { l.Stop(); } catch { }
            listeners.Clear();
            lock (wsLock)
            {
                foreach (WsClient c in wsClients)
                    try { c.Tcp.Close(); } catch { }
                wsClients.Clear();
            }
        }
    }

    class CatForm : Form
    {
        readonly string cfgPath;
        readonly Config cfg;
        readonly string root;
        readonly Dictionary<string, Anim> anims = new Dictionary<string, Anim>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, string> keyFiles = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Layer> keyCache = new Dictionary<string, Layer>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, Layer> mouthCache = new Dictionary<string, Layer>(StringComparer.OrdinalIgnoreCase);
        readonly Dictionary<string, int[]> keyMap = BuildKeyMap();
        readonly List<string> pressed = new List<string>();
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly Random rnd = new Random();
        readonly Mic mic = new Mic();
        readonly ObsServer obsServer = new ObsServer();
        NotifyIcon tray;

        int canvasW = 800, canvasH = 400;
        Bitmap surface;
        string curName = "idle";
        int frame;
        Anim oneShot;
        int oneShotFrame;
        int blinkIn, twitchIn;
        Native.POINT lastCursor;
        string moveDir = "right";
        int moveTicks;
        double micLevel;
        string mouthState = "closed";
        bool micOn;
        bool topo, travado;
        bool janelaVisivel, allowShow;
        string lastStateSig = "";

        static readonly double[] MouthTh = { 0.015, 0.045, 0.10, 0.20 };
        static readonly string[] MouthSt = { "closed", "small", "medium", "wide" };

        public CatForm(string cfgPath, Config cfg)
        {
            this.cfgPath = cfgPath;
            this.cfg = cfg;
            topo = cfg.Topo;
            travado = cfg.Travado;
            janelaVisivel = cfg.JanelaVisivel;
            allowShow = janelaVisivel;
            string b = cfg.Pasta;
            if (!Path.IsPathRooted(b)) b = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, b);
            root = Path.GetFullPath(b);

            LoadAssets();

            Text = "Cat Danty";
            FormBorderStyle = FormBorderStyle.FixedToolWindow;
            ShowInTaskbar = true;
            StartPosition = FormStartPosition.Manual;
            int w = (int)Math.Round(canvasW * cfg.Escala);
            int h = (int)Math.Round(canvasH * cfg.Escala);
            ClientSize = new Size(w, h);
            if (janelaVisivel) EnsureOnScreen();
            Bounds = new Rectangle(cfg.X, cfg.Y, w, h);
            surface = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppArgb);

            Native.GetCursorPos(out lastCursor);
            ResetFlourishTimers();
            ToggleMic(cfg.MicLigado);

            if (cfg.ServidorObs)
                obsServer.Start(cfg.Porta, AppDomain.CurrentDomain.BaseDirectory, root, BuildAssetsJson(), BuildStateJson("idle", false));

            BuildTray();

            timer.Interval = Math.Max(10, 1000 / cfg.Fps);
            timer.Tick += Tick;
            timer.Start();
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override void SetVisibleCore(bool value)
        {
            if (!allowShow)
            {
                if (!IsHandleCreated) CreateHandle();
                value = false;
            }
            base.SetVisibleCore(value);
        }

        void EnsureOnScreen()
        {
            Rectangle vs = SystemInformation.VirtualScreen;
            if (cfg.X + Width < vs.Left + 20 || cfg.X > vs.Right - 20 || cfg.Y + Height < vs.Top + 20 || cfg.Y > vs.Bottom - 20)
            {
                cfg.X = 40;
                cfg.Y = 40;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED;
                // Removido WS_EX_TOOLWINDOW e WS_EX_NOACTIVATE para OBS detectar
                // if (travado) cp.ExStyle |= Native.WS_EX_TRANSPARENT;
                if (topo) cp.ExStyle |= Native.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (janelaVisivel) Render();
        }

        void BuildTray()
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem miMic = new ToolStripMenuItem("Boca pelo microfone") { CheckOnClick = true, Checked = cfg.MicLigado };
            miMic.Click += delegate { ToggleMic(miMic.Checked); miMic.Checked = cfg.MicLigado && micOn; };
            ToolStripMenuItem miJanela = new ToolStripMenuItem("Mostrar janela na tela") { CheckOnClick = true, Checked = janelaVisivel };
            ToolStripMenuItem miTopo = new ToolStripMenuItem("Sempre no topo") { CheckOnClick = true, Checked = topo };
            miTopo.Click += delegate { topo = miTopo.Checked; cfg.Topo = topo; ApplyStyle(); };
            ToolStripMenuItem miTrava = new ToolStripMenuItem("Travar (clique atravessa)") { CheckOnClick = true, Checked = travado };
            miTrava.Click += delegate { travado = miTrava.Checked; cfg.Travado = travado; ApplyStyle(); };
            miJanela.Click += delegate
            {
                janelaVisivel = miJanela.Checked;
                cfg.JanelaVisivel = janelaVisivel;
                allowShow = janelaVisivel;
                if (janelaVisivel)
                {
                    EnsureOnScreen();
                    Location = new Point(cfg.X, cfg.Y);
                    Show();
                    ApplyStyle();
                    Render();
                }
                else
                {
                    Hide();
                }
            };

            string obsUrl = "http://localhost:" + cfg.Porta.ToString(CultureInfo.InvariantCulture) + "/";
            ToolStripMenuItem miUrl = new ToolStripMenuItem(obsServer.Active
                ? "Copiar URL do OBS (" + obsUrl + ")"
                : "Servidor OBS inativo (porta " + cfg.Porta + ")");
            miUrl.Enabled = obsServer.Active;
            miUrl.Click += delegate { try { Clipboard.SetText(obsUrl); } catch { } };

            ToolStripMenuItem miPasta = new ToolStripMenuItem("Abrir pasta do projeto");
            miPasta.Click += delegate { try { Process.Start("explorer.exe", AppDomain.CurrentDomain.BaseDirectory); } catch { } };

            ToolStripMenuItem miFechar = new ToolStripMenuItem("Fechar");
            miFechar.Click += delegate { Close(); };

            menu.Items.Add(miMic);
            menu.Items.Add(miJanela);
            menu.Items.Add(miTopo);
            menu.Items.Add(miTrava);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miUrl);
            menu.Items.Add(miPasta);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(miFechar);

            tray = new NotifyIcon();
            tray.Icon = SystemIcons.Application;
            tray.Text = obsServer.Active ? "Cat Danty (OBS: " + obsUrl + ")" : "Cat Danty";
            tray.Visible = true;
            tray.ContextMenuStrip = menu;
        }

        void ApplyStyle()
        {
            int ex = Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
            if (travado) ex |= Native.WS_EX_TRANSPARENT;
            if (topo) ex |= Native.WS_EX_TOPMOST;
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, ex);
            Native.SetWindowPos(Handle, topo ? Native.HWND_TOPMOST : Native.HWND_NOTOPMOST, 0, 0, 0, 0,
                Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        void ToggleMic(bool want)
        {
            cfg.MicLigado = want;
            if (want && !micOn) micOn = mic.Start(cfg.MicDispositivo, 16000);
            else if (!want && micOn) { mic.Stop(); micOn = false; micLevel = 0; mouthState = "closed"; }
        }

        void LoadAssets()
        {
            string framesDir = Path.Combine(root, "frames");
            if (!Directory.Exists(framesDir))
                throw new DirectoryNotFoundException("Pasta de frames nao encontrada:\n" + framesDir);
            foreach (string dir in Directory.GetDirectories(framesDir))
            {
                string[] files = Directory.GetFiles(dir, "*.png");
                if (files.Length == 0) continue;
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                anims[Path.GetFileName(dir)] = new Anim(Path.GetFileName(dir), files);
            }
            if (!anims.ContainsKey("idle"))
                throw new FileNotFoundException("Animacao idle nao encontrada em " + framesDir);
            using (Bitmap first = Img.Load(FirstPath("idle"))) { canvasW = first.Width; canvasH = first.Height; }
            string keysDir = Path.Combine(Path.Combine(root, "teclas"), "camadas");
            if (Directory.Exists(keysDir))
                foreach (string f in Directory.GetFiles(keysDir, "key_*.png"))
                    keyFiles[Path.GetFileNameWithoutExtension(f).Substring(4)] = f;
        }

        string FirstPath(string anim)
        {
            string dir = Path.Combine(Path.Combine(root, "frames"), anim);
            string[] files = Directory.GetFiles(dir, "*.png");
            Array.Sort(files, StringComparer.OrdinalIgnoreCase);
            return files[0];
        }

        void ResetFlourishTimers()
        {
            blinkIn = cfg.Fps * (2 + rnd.Next(5));
            twitchIn = cfg.Fps * (7 + rnd.Next(12));
        }

        void Tick(object sender, EventArgs e)
        {
            if (micOn)
            {
                double rms = mic.ReadRms();
                if (rms >= 0)
                {
                    rms *= cfg.MicGanho;
                    double tau = rms > micLevel ? 0.035 : 0.120;
                    double dt = timer.Interval / 1000.0;
                    micLevel += (rms - micLevel) * (1 - Math.Exp(-dt / tau));
                }
                mouthState = MouthSt[0];
                for (int i = MouthTh.Length - 1; i >= 0; i--)
                    if (micLevel >= MouthTh[i]) { mouthState = MouthSt[Math.Min(i + 1, MouthSt.Length - 1)]; break; }
            }

            bool lb = Native.Down(0x01), rb = Native.Down(0x02);

            pressed.Clear();
            foreach (KeyValuePair<string, string> kv in keyFiles)
            {
                int[] vks;
                if (!keyMap.TryGetValue(kv.Key, out vks)) continue;
                for (int i = 0; i < vks.Length; i++)
                    if (Native.Down(vks[i])) { pressed.Add(kv.Key); break; }
            }

            Native.POINT p;
            Native.GetCursorPos(out p);
            int dx = p.X - lastCursor.X, dy = p.Y - lastCursor.Y;
            lastCursor = p;
            if (Math.Abs(dx) >= cfg.MouseSensibilidade || Math.Abs(dy) >= cfg.MouseSensibilidade)
            {
                moveDir = Math.Abs(dx) >= Math.Abs(dy) ? (dx > 0 ? "right" : "left") : (dy > 0 ? "down" : "up");
                moveTicks = Math.Max(3, cfg.Fps / 5);
            }
            else if (moveTicks > 0) moveTicks--;

            string want; bool hold = false;
            if (lb && anims.ContainsKey("click_left")) { want = "click_left"; hold = true; }
            else if (rb && anims.ContainsKey("click_right")) { want = "click_right"; hold = true; }
            else if (pressed.Count > 0 && anims.ContainsKey("key_press")) { want = "key_press"; hold = true; }
            else if (moveTicks > 0 && anims.ContainsKey("mouse_move_" + moveDir)) want = "mouse_move_" + moveDir;
            else want = "idle";

            if (want != curName) { curName = want; frame = 0; if (want != "idle") { oneShot = null; oneShotFrame = 0; } }
            else frame++;

            Anim cur = anims[curName];
            if (hold) { if (frame >= cur.Count) frame = cur.Count - 1; }
            else { if (frame >= cur.Count) frame = 0; }

            if (janelaVisivel)
            {
                if (curName == "idle")
                {
                    if (oneShot != null)
                    {
                        oneShotFrame++;
                        if (oneShotFrame >= oneShot.Count) { oneShot = null; oneShotFrame = 0; }
                    }
                    else
                    {
                        if (blinkIn > 0) blinkIn--;
                        if (twitchIn > 0) twitchIn--;
                        if (twitchIn == 0 && anims.ContainsKey("ear_twitch")) { oneShot = anims["ear_twitch"]; oneShotFrame = 0; twitchIn = cfg.Fps * (7 + rnd.Next(12)); }
                        else if (blinkIn == 0 && anims.ContainsKey("blink")) { oneShot = anims["blink"]; oneShotFrame = 0; blinkIn = cfg.Fps * (2 + rnd.Next(5)); }
                    }
                }
                Render();
            }

            if (obsServer.Active)
            {
                string sig = want + "|" + (hold ? "1" : "0") + "|" + (micOn ? "1" : "0") + "|" + mouthState + "|" + string.Join(",", pressed.ToArray());
                if (sig != lastStateSig)
                {
                    lastStateSig = sig;
                    obsServer.Broadcast(BuildStateJson(want, hold));
                }
            }
        }

        string BuildStateJson(string animName, bool hold)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"anim\":").Append(ObsServer.JsonEscape(animName));
            sb.Append(",\"hold\":").Append(hold ? "true" : "false");
            sb.Append(",\"micOn\":").Append(micOn ? "true" : "false");
            sb.Append(",\"mouth\":").Append(ObsServer.JsonEscape(mouthState));
            sb.Append(",\"pressed\":[");
            for (int i = 0; i < pressed.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(ObsServer.JsonEscape(pressed[i]));
            }
            sb.Append("]}");
            return sb.ToString();
        }

        string BuildAssetsJson()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("{\"width\":").Append(canvasW.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"height\":").Append(canvasH.ToString(CultureInfo.InvariantCulture));
            sb.Append(",\"fps\":").Append(cfg.Fps.ToString(CultureInfo.InvariantCulture));

            sb.Append(",\"anims\":{");
            string framesDir = Path.Combine(root, "frames");
            bool firstAnim = true;
            foreach (string dir in Directory.GetDirectories(framesDir))
            {
                string name = Path.GetFileName(dir);
                string[] files = Directory.GetFiles(dir, "*.png");
                if (files.Length == 0) continue;
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                if (!firstAnim) sb.Append(',');
                firstAnim = false;
                sb.Append(ObsServer.JsonEscape(name)).Append(":[");
                for (int i = 0; i < files.Length; i++)
                {
                    if (i > 0) sb.Append(',');
                    sb.Append(ObsServer.JsonEscape("assets/frames/" + name + "/" + Path.GetFileName(files[i])));
                }
                sb.Append(']');
            }
            sb.Append('}');

            sb.Append(",\"keys\":{");
            bool firstKey = true;
            foreach (KeyValuePair<string, string> kv in keyFiles)
            {
                if (!firstKey) sb.Append(',');
                firstKey = false;
                sb.Append(ObsServer.JsonEscape(kv.Key)).Append(':')
                  .Append(ObsServer.JsonEscape("assets/teclas/camadas/" + Path.GetFileName(kv.Value)));
            }
            sb.Append('}');

            sb.Append(",\"mouths\":{");
            string mouthDir = Path.Combine(Path.Combine(root, "recortes"), "boca");
            bool firstMouth = true;
            if (Directory.Exists(mouthDir))
            {
                string[] mf = Directory.GetFiles(mouthDir, "mouth_*.png");
                Array.Sort(mf, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < mf.Length; i++)
                {
                    string st = Path.GetFileNameWithoutExtension(mf[i]).Substring(6);
                    if (!firstMouth) sb.Append(',');
                    firstMouth = false;
                    sb.Append(ObsServer.JsonEscape(st)).Append(':')
                      .Append(ObsServer.JsonEscape("assets/recortes/boca/" + Path.GetFileName(mf[i])));
                }
            }
            sb.Append("}}");
            return sb.ToString();
        }

        Layer GetMouth(string state)
        {
            Layer m;
            if (mouthCache.TryGetValue(state, out m)) return m;
            m = null;
            string path = Path.Combine(Path.Combine(Path.Combine(root, "recortes"), "boca"), "mouth_" + state + ".png");
            try
            {
                if (File.Exists(path))
                    using (Bitmap full = Img.Load(path))
                    {
                        int ox, oy;
                        Bitmap crop = Img.CropToContent(full, out ox, out oy);
                        if (crop != null) m = new Layer { Bmp = crop, X = ox, Y = oy };
                    }
            }
            catch { m = null; }
            mouthCache[state] = m;
            return m;
        }

        Layer GetKey(string name)
        {
            Layer kl;
            if (keyCache.TryGetValue(name, out kl)) return kl;
            kl = null;
            try
            {
                using (Bitmap full = Img.Load(keyFiles[name]))
                {
                    int ox, oy;
                    Bitmap crop = Img.CropToContent(full, out ox, out oy);
                    if (crop != null) kl = new Layer { Bmp = crop, X = ox, Y = oy };
                }
            }
            catch { kl = null; }
            keyCache[name] = kl;
            return kl;
        }

        void Render()
        {
            float sx = (float)surface.Width / canvasW;
            float sy = (float)surface.Height / canvasH;
            using (Graphics g = Graphics.FromImage(surface))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.Half;

                Bitmap bmp = oneShot != null && curName == "idle" ? oneShot.Frame(oneShotFrame) : anims[curName].Frame(frame);
                if (bmp != null) g.DrawImage(bmp, 0, 0, surface.Width, surface.Height);

                if (micOn)
                {
                    Layer m = GetMouth(mouthState);
                    if (m != null) g.DrawImage(m.Bmp, m.X * sx, m.Y * sy, m.Bmp.Width * sx, m.Bmp.Height * sy);
                }

                for (int i = 0; i < pressed.Count; i++)
                {
                    Layer kl = GetKey(pressed[i]);
                    if (kl != null) g.DrawImage(kl.Bmp, kl.X * sx, kl.Y * sy, kl.Bmp.Width * sx, kl.Bmp.Height * sy);
                }
            }
            Push(surface);
        }

        void Push(Bitmap bmp)
        {
            if (!IsHandleCreated) return;
            IntPtr screen = Native.GetDC(IntPtr.Zero);
            IntPtr mem = Native.CreateCompatibleDC(screen);
            IntPtr hBmp = IntPtr.Zero, old = IntPtr.Zero;
            try
            {
                hBmp = bmp.GetHbitmap(Color.FromArgb(0));
                old = Native.SelectObject(mem, hBmp);
                Native.SIZE size = new Native.SIZE(bmp.Width, bmp.Height);
                Native.POINT src = new Native.POINT(0, 0);
                Native.BLENDFUNCTION blend = new Native.BLENDFUNCTION { Op = Native.AC_SRC_OVER, Flags = 0, Alpha = 255, Format = Native.AC_SRC_ALPHA };
                Native.UpdateLayeredWindow(Handle, IntPtr.Zero, IntPtr.Zero, ref size, mem, ref src, 0, ref blend, Native.ULW_ALPHA);
            }
            finally
            {
                if (old != IntPtr.Zero) Native.SelectObject(mem, old);
                if (hBmp != IntPtr.Zero) Native.DeleteObject(hBmp);
                Native.DeleteDC(mem);
                Native.ReleaseDC(IntPtr.Zero, screen);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_LBUTTONDOWN && !travado)
            {
                Native.ReleaseCapture();
                Native.SendMessage(Handle, Native.WM_NCLBUTTONDOWN, (IntPtr)Native.HTCAPTION, IntPtr.Zero);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            timer.Stop();
            mic.Stop();
            obsServer.Stop();
            if (janelaVisivel && Visible)
            {
                Native.RECT r;
                if (Native.GetWindowRect(Handle, out r)) { cfg.X = r.left; cfg.Y = r.top; }
            }
            cfg.Save(cfgPath);
            if (tray != null) { tray.Visible = false; tray.Dispose(); }
            base.OnFormClosing(e);
        }

        static Dictionary<string, int[]> BuildKeyMap()
        {
            Dictionary<string, int[]> d = new Dictionary<string, int[]>(StringComparer.OrdinalIgnoreCase);
            for (char c = 'A'; c <= 'Z'; c++) d[c.ToString()] = new int[] { (int)c };
            for (char c = '0'; c <= '9'; c++) d[c.ToString()] = new int[] { (int)c };
            d["ESC"] = new int[] { 0x1B };
            d["-"] = new int[] { 0xBD };
            d["="] = new int[] { 0xBB };
            d["BACKSPACE"] = new int[] { 0x08 };
            d["TAB"] = new int[] { 0x09 };
            d["ACUTE"] = new int[] { 0xDB };
            d["LBRACKET"] = new int[] { 0xDD };
            d["RBRACKET"] = new int[] { 0xDC };
            d["TILDE"] = new int[] { 0xC0 };
            d["CEDILLA"] = new int[] { 0xBA };
            d["ENTER"] = new int[] { 0x0D };
            d["ENTER2"] = new int[] { 0x0D };
            d["CAPS"] = new int[] { 0x14 };
            d["SHIFT_L"] = new int[] { 0xA0 };
            d["SHIFT_R"] = new int[] { 0xA1 };
            d["BACKSLASH"] = new int[] { 0xE2 };
            d["COMMA"] = new int[] { 0xBC };
            d["DOT"] = new int[] { 0xBE };
            d["SEMICOLON"] = new int[] { 0xBF };
            d["SLASH"] = new int[] { 0xC1 };
            d["CTRL_L"] = new int[] { 0xA2 };
            d["CTRL_R"] = new int[] { 0xA3 };
            d["ALT_L"] = new int[] { 0xA4 };
            d["ALT_R"] = new int[] { 0xA5 };
            d["WIN"] = new int[] { 0x5B, 0x5C };
            d["MENU"] = new int[] { 0x5D };
            d["SPACE"] = new int[] { 0x20 };
            return d;
        }

        [STAThread]
        static void Main()
        {
            bool createdNew;
            using (Mutex mutex = new Mutex(true, "CatDanty_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                string cfgPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "config.txt");
                Config cfg = Config.Load(cfgPath);
                try { Application.Run(new CatForm(cfgPath, cfg)); }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Cat Danty", MessageBoxButtons.OK, MessageBoxIcon.Error); }
            }
        }
    }
}
