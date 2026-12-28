// DiscordDPI: Discord'u sadece kendisini etkileyen yerel bir DPI asim proxy'siyle acar.
// - Surucu, hizmet, yonetici izni, DLL yok.
// - Klasik Discord'da Windows ayarina dokunmaz. Rust surumu (Phoenix) proxy'yi sadece Windows ayarindan
//   okudugu icin, o acikken "yalniz Discord adresleri" kurali eklenir ve kapaninca geri alinir (WinProxy).
// - Sadece 127.0.0.1 dinler. Sifreyi COZMEZ: TLS verisi oldugu gibi gecer, sertifikayi Discord dogrular.
// - Yaptigi tek sey: ilk paketi (ClientHello) sunucu adinin ortasindan bolmek ve DNS'i sifreli sormak.
// - Discord kapaninca kendisi de kapanir.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Management;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Security.Authentication;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Program
{
    static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Discord");
    static readonly object LogLock = new object();
    static string logPath;
    static int port;
    static volatile int goodStrategy = 0;   // bu internette ise yarayan yontem (Order icindeki sira)
    // Denenecek yontemler, tercih sirasiyla. Aciklamalari SplitHello'da.
    static readonly char[] Order = { 'R', 'D', 'X', 'B', 'S', 'M', 'Y', 'T', 'O' };

    [STAThread]
    static int Main(string[] args)
    {
        logPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "son-oturum.log");
        ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        ServicePointManager.DefaultConnectionLimit = 20;

        // Test icin: DiscordDPI.exe --sadece-proxy 18080
        bool proxyOnly = args.Length == 2 && args[0] == "--sadece-proxy";

        // KUR, KALDIR ve Windows acilisi kullanir: yarim kalmis proxy kuralini geri alir.
        if (args.Length == 1 && args[0] == "--temizle")
        {
            bool alone;
            using (new Mutex(true, "DiscordDPI", out alone)) if (alone) WinProxy.Restore();
            return 0;
        }

        // KUR.cmd kullanir: DiscordDPI.exe --discord-indir <dosya>  (resmi kurulum dosyasini indirir)
        if (args.Length == 2 && args[0] == "--discord-indir") return DownloadSetup(args[1]);

        bool first;
        using (var show = new EventWaitHandle(false, EventResetMode.AutoReset, "DiscordDPI-goster"))
        using (var mutex = new Mutex(true, proxyOnly ? "DiscordDPI-test" : "DiscordDPI", out first))
        {
            if (!first)
            {
                // Zaten calisiyor: calisan kopyaya "Discord'u one getir" de.
                show.Set();
                return 0;
            }
            try { File.WriteAllText(logPath, ""); } catch { }
            if (!proxyOnly) WinProxy.Restore();   // onceki oturum yarim kaldiysa

            var listener = new TcpListener(IPAddress.Loopback, proxyOnly ? int.Parse(args[1]) : 0);
            listener.Start();
            port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Log("proxy 127.0.0.1:" + port);
            var t = new Thread(() => AcceptLoop(listener));
            t.IsBackground = true;
            t.Start();

            bool ok = Calibrate();
            if (proxyOnly) { Thread.Sleep(Timeout.Infinite); return 0; }

            if (!Directory.Exists(Root) || (!HasClassic() && PhoenixExe() == null))
            {
                MessageBox.Show("Discord bulunamadi:\n" + Root, "DiscordDPI");
                return 1;
            }
            if (!ok && MessageBox.Show(
                "Discord'a bu internetten ulasilamadi.\n\n" +
                "Once internetin calistigina bak. Calisiyorsa bu agdaki engel bu programla asilamiyor.\n" +
                "Ayrinti: " + logPath + "\n\nYine de Discord acilsin mi?",
                "DiscordDPI", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return 1;
            try { Supervise(show); }
            finally { WinProxy.Restore(); }
            Log("Discord kapandi, cikiliyor");
            return 0;
        }
    }

    // ---------- Discord kurulu degilse resmi kurulum dosyasini indir ----------

    [DllImport("kernel32.dll")] static extern bool AttachConsole(int pid);

    // discord.com da engelli oldugu icin indirme kendi proxy'mizden gecer. Imzayi KUR.cmd kontrol eder.
    static int DownloadSetup(string file)
    {
        AttachConsole(-1);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        port = ((IPEndPoint)listener.LocalEndpoint).Port;
        var t = new Thread(() => AcceptLoop(listener));
        t.IsBackground = true;
        t.Start();
        if (!Calibrate()) return 2;

        string url = "https://discord.com/api/downloads/distributions/app/installers/latest?channel=stable&platform=win&arch="
            + (Environment.Is64BitOperatingSystem ? "x64" : "x86");
        for (int attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                var rq = (HttpWebRequest)WebRequest.Create(url);
                rq.Proxy = new WebProxy("127.0.0.1", port);
                rq.Timeout = 30000; rq.ReadWriteTimeout = 30000;
                using (var rs = rq.GetResponse())
                using (var input = rs.GetResponseStream())
                using (var output = File.Create(file))
                {
                    long total = rs.ContentLength, done = 0; int shown = -1, n;
                    var buf = new byte[81920];
                    while ((n = input.Read(buf, 0, buf.Length)) > 0)
                    {
                        output.Write(buf, 0, n); done += n;
                        int pct = total > 0 ? (int)(done * 100 / total) : 0;
                        if (pct != shown) { shown = pct; Console.Write("\r  %" + pct + "   "); }
                    }
                    if (total > 0 && done != total) throw new IOException("indirme yarim kaldi");
                }
                Console.WriteLine();
                Log("Discord kurulumu indirildi");
                return 0;
            }
            catch (Exception e) { Log("indirme " + attempt + ": " + e.Message); Thread.Sleep(1500); }
        }
        return 3;
    }

    // ---------- Discord'u baslat / izle ----------

    static string ProxyArg { get { return "--proxy-server=http://127.0.0.1:" + port; } }

    // Hangi surum acilacak: once su an acik olan, yoksa son kullanilan (surum.txt), yoksa klasik.
    static bool phoenix;
    static string PrefFile { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "surum.txt"); } }

    static bool HasClassic()
    {
        foreach (string d in Directory.GetDirectories(Root, "app-*"))
            if (File.Exists(Path.Combine(d, "Discord.exe"))) return true;
        return false;
    }

    static string PhoenixExe()
    {
        try
        {
            // Discord'un kendi kaydi: hangi Phoenix surumu kullanilacak
            var m = Regex.Match(File.ReadAllText(Path.Combine(Root, "install-state\\phoenix.toml")), "next\\s*=\\s*\"([0-9.]+)\"");
            string e = Path.Combine(Root, "phoenix-" + m.Groups[1].Value + "\\Discord.exe");
            if (m.Success && File.Exists(e)) return e;
        }
        catch { }
        string best = null; Version bestV = new Version(0, 0);
        foreach (string d in Directory.GetDirectories(Root, "phoenix-*"))
        {
            Version v;
            string e = Path.Combine(d, "Discord.exe");
            if (Version.TryParse(Path.GetFileName(d).Substring(8), out v) && v > bestV && File.Exists(e)) { best = e; bestV = v; }
        }
        return best;
    }

    // 1 = Phoenix, 0 = klasik, -1 = hicbiri ya da ikisi birden (gecis ani)
    static int RunningKind(List<Proc> ps)
    {
        bool p = ps.Exists(x => x.Phoenix && x.Main), c = ps.Exists(x => !x.Phoenix && x.Main);
        return p == c ? -1 : p ? 1 : 0;
    }

    static bool ChoosePhoenix(List<Proc> ps)
    {
        if (PhoenixExe() == null) return false;
        if (!HasClassic()) return true;
        int k = RunningKind(ps);
        if (k >= 0) return k == 1;
        try { return File.ReadAllText(PrefFile).Trim() == "rust"; } catch { return false; }
    }

    static void SetKind(bool p)
    {
        phoenix = p;
        try { File.WriteAllText(PrefFile, p ? "rust" : "klasik"); } catch { }
        Log("Discord surumu: " + (p ? "Rust (Phoenix)" : "klasik"));
        if (p) WinProxy.Apply(port); else WinProxy.Restore();
    }

    static void StartDiscord()
    {
        ProcessStartInfo psi;
        if (phoenix) psi = new ProcessStartInfo(PhoenixExe());
        else
        {
            psi = new ProcessStartInfo(Path.Combine(Root, "Update.exe"));
            psi.Arguments = "--processStart Discord.exe --process-start-args \"" + ProxyArg + "\"";
        }
        psi.UseShellExecute = false;
        psi.WorkingDirectory = Path.GetDirectoryName(psi.FileName);
        // Discord'un guncelleyicisi proxy'yi buradan okur; sadece bu surece ve cocuklarina gecer.
        // (Klasik surum ALL_PROXY'yi okuyor, HTTPS_PROXY'yi yok sayiyor.)
        foreach (string v in new[] { "ALL_PROXY", "HTTPS_PROXY", "HTTP_PROXY" })
            psi.EnvironmentVariables[v] = "http://127.0.0.1:" + port;
        Process.Start(psi);
    }

    class Proc { public int Id; public string Cmd; public DateTime Started; public bool Phoenix, Main; }

    static List<Proc> DiscordProcs()
    {
        var list = new List<Proc>();
        using (var s = new ManagementObjectSearcher(
            "SELECT ProcessId,CommandLine,ExecutablePath,CreationDate FROM Win32_Process WHERE Name LIKE 'Discord%' OR Name='Update.exe' OR ExecutablePath LIKE '%\\\\Discord\\\\phoenix-%'"))
        foreach (ManagementObject o in s.Get())
        {
            string path = o["ExecutablePath"] as string;
            if (path == null || !path.StartsWith(Root + "\\", StringComparison.OrdinalIgnoreCase)) continue;
            string cmd = (o["CommandLine"] as string) ?? "";
            bool ph = path.StartsWith(Root + "\\phoenix-", StringComparison.OrdinalIgnoreCase);
            list.Add(new Proc {
                Id = Convert.ToInt32(o["ProcessId"]),
                Phoenix = ph,
                Main = path.EndsWith("\\Discord.exe", StringComparison.OrdinalIgnoreCase) && cmd.IndexOf("--type=") < 0
                    && (ph || path.StartsWith(Root + "\\app-", StringComparison.OrdinalIgnoreCase)),
                Cmd = cmd,
                Started = ManagementDateTimeConverter.ToDateTime((string)o["CreationDate"]) });
        }
        return list;
    }

    // Asil Discord sureci bizim proxy olmadan mi acilmis? (Windows acilisi veya guncelleme sonrasi)
    static bool RunningWithoutProxy(List<Proc> ps, double minAge)
    {
        foreach (var p in ps)
            if (p.Cmd.IndexOf("Update.exe", StringComparison.OrdinalIgnoreCase) >= 0) return false;
        foreach (var p in ps)
            if (!p.Phoenix && p.Cmd.IndexOf("--type=") < 0 && p.Cmd.IndexOf(ProxyArg) < 0
                && (DateTime.Now - p.Started).TotalSeconds >= minAge) return true;
        return false;
    }

    static void KillDiscord(List<Proc> ps)
    {
        foreach (var p in ps) try { Process.GetProcessById(p.Id).Kill(); } catch { }
        Thread.Sleep(1500);
    }

    static void Supervise(EventWaitHandle show)
    {
        var ps = DiscordProcs();
        SetKind(ChoosePhoenix(ps));
        if (ps.Count > 0) { Log("Discord proxy'siz acikti, yeniden baslatiliyor"); KillDiscord(ps); }
        StartDiscord();
        int empty = 0, restarts = 0, changed = 0;
        DateTime lastRestart = DateTime.MinValue;
        while (empty < 8)               // ~40 sn hic Discord sureci yoksa cik
        {
            bool asked = show.WaitOne(5000);
            try
            {
                if (asked) { StartDiscord(); empty = 0; Thread.Sleep(3000); }
                if ((DateTime.Now - lastRestart).TotalMinutes > 10) restarts = 0;
                ps = DiscordProcs();
                empty = ps.Count == 0 ? empty + 1 : 0;
                // Discord ayarlarindan surum degistirildiyse uy (iki kontrol ust uste gorulunce)
                int kind = RunningKind(ps);
                changed = kind >= 0 && (kind == 1) != phoenix ? changed + 1 : 0;
                if (changed >= 2) { SetKind(kind == 1); changed = 0; }
                if (restarts < 3 && RunningWithoutProxy(ps, 10))
                {
                    restarts++; lastRestart = DateTime.Now;
                    Log("Discord proxy'siz yeniden acilmis, duzeltiliyor");
                    KillDiscord(ps);
                    StartDiscord();
                }
            }
            catch (Exception e) { Log("izleme: " + e.Message); }
        }
    }

    // ---------- Proxy ----------

    static void AcceptLoop(TcpListener l)
    {
        while (true)
        {
            TcpClient c;
            try { c = l.AcceptTcpClient(); } catch { Thread.Sleep(100); continue; }
            var t = new Thread(() => { try { Handle(c); } catch { } finally { c.Close(); } }, 256 * 1024);
            t.IsBackground = true;
            t.Start();
        }
    }

    static void Handle(TcpClient client)
    {
        client.NoDelay = true;
        var cs = client.GetStream();
        cs.ReadTimeout = 30000;
        string head = ReadHead(cs);
        if (head == null) return;
        if (head.StartsWith("GET " + WinProxy.PacPath + " "))
        {
            string pac = WinProxy.Pac(port);
            Send(cs, "HTTP/1.1 200 OK\r\nContent-Type: application/x-ns-proxy-autoconfig\r\nContent-Length: "
                + pac.Length + "\r\nConnection: close\r\n\r\n" + pac);
            return;
        }
        var m = Regex.Match(head, @"^CONNECT ([A-Za-z0-9.\-]+):(\d+) HTTP/1\.[01]\r\n");
        if (!m.Success) { Send(cs, "HTTP/1.1 405 Method Not Allowed\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"); return; }
        string host = m.Groups[1].Value.ToLowerInvariant();
        int rport = int.Parse(m.Groups[2].Value);

        List<IPAddress> ips = Resolve(host);
        if (ips.Count == 0)
        {
            Log("DNS bulunamadi: " + host);
            Send(cs, "HTTP/1.1 502 Bad Gateway\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");
            return;
        }
        Send(cs, "HTTP/1.1 200 Connection Established\r\n\r\n");

        byte[] hello = ReadTlsRecord(cs);
        if (hello == null) return;
        bool tls = hello.Length > 5 && hello[0] == 0x16;

        // Sunucudan ilk cevap gelene kadar yontemleri sirayla dene; gelen bayt yoksa tekrar denemek guvenli.
        int start = goodStrategy;
        for (int i = 0; i < Order.Length; i++)
        {
            int strat = (start + i) % Order.Length;
            TcpClient server = null;
            try
            {
                server = Connect(ips[i % ips.Count], rport);
                var ss = server.GetStream();
                if (tls) SendHello(server, hello, host, Order[strat]); else ss.Write(hello, 0, hello.Length);
                var buf = new byte[32768];
                ss.ReadTimeout = tls ? 5000 : 30000;
                int n = ss.Read(buf, 0, buf.Length);
                if (n <= 0 || (tls && buf[0] != 0x16)) throw new IOException("gecersiz cevap");
                ss.ReadTimeout = Timeout.Infinite;
                cs.ReadTimeout = Timeout.Infinite;
                if (tls && goodStrategy != strat) goodStrategy = strat;
                Log("tamam  " + host + "  yontem " + Order[strat]);
                cs.Write(buf, 0, n);
                Relay(client, server);
                return;
            }
            catch (Exception e)
            {
                if (server != null) server.Close();
                if (!client.Connected) return;
                Log("olmadi " + host + "  yontem " + Order[strat] + ": " + e.Message);
                if (!tls) return;
            }
        }
    }

    static TcpClient Connect(IPAddress ip, int p)
    {
        var c = new TcpClient(AddressFamily.InterNetwork);
        c.NoDelay = true;
        var r = c.BeginConnect(ip, p, null, null);
        if (!r.AsyncWaitHandle.WaitOne(6000)) { c.Close(); throw new IOException("baglanti zaman asimi"); }
        c.EndConnect(r);
        return c;
    }

    static void SendHello(TcpClient c, byte[] data, string host, char how)
    {
        // Sadece ilk kaydi bol; arkasindan gelen veri (TLS 1.3 early data) aynen eklenir.
        int end = Math.Min(data.Length, 5 + ((data[3] << 8) | data[4]));
        var h = new byte[end];
        Buffer.BlockCopy(data, 0, h, 0, end);
        SplitHello(c, h, host, how);
        var s = c.GetStream();
        if (data.Length > end) s.Write(data, end, data.Length - end);
    }

    // Yontemler (ByeDPI/zapret'in kullanici seviyesinde yapilabilen teknikleri):
    // R: TLS kaydini sunucu adinin ortasindan ikiye bol, tek pakette yolla
    // D: 2. bayttan bol, ilk parca yolda dussun (TTL=1), Windows sonra tekrar yollasin -> ters sira
    //    (Turk Telekom, Superonline, Kablonet, Turkcell icin bilinen yontemin karsiligi)
    // X: D gibi ama sunucu adinin ortasindan     Y: D + R
    // B: TLS kaydi + TCP bolme    S: B + bekleme    M: adin icinden cok parcali TLS kaydi
    // T: sadece TCP bolme         O: araya bant disi (OOB) bayt
    static void SplitHello(TcpClient c, byte[] h, string host, char how)
    {
        var s = c.GetStream();
        int at = IndexOf(h, Encoding.ASCII.GetBytes(host));
        int cut = at > 5 ? at + host.Length / 2 : Math.Min(h.Length - 1, 6);
        byte[] a = Record(h, 5, cut - 5), b = Record(h, cut, h.Length - cut), ab = Join(a, b);
        switch (how)
        {
            case 'R': s.Write(ab, 0, ab.Length); break;
            case 'D': Disorder(c, h, 2); break;
            case 'X': Disorder(c, h, cut); break;
            case 'Y': Disorder(c, ab, 2); break;
            case 'B': s.Write(a, 0, a.Length); s.Write(b, 0, b.Length); break;
            case 'S':
                s.Write(a, 0, 1); Thread.Sleep(60);
                s.Write(a, 1, a.Length - 1); Thread.Sleep(120);
                s.Write(b, 0, b.Length); break;
            case 'M':
                byte[] all = Record(h, 5, 1);
                int pos = 6, stop = at > 5 ? at + host.Length : cut;
                if (at > 6) { all = Join(all, Record(h, 6, at - 6)); pos = at; }
                while (pos < stop) { int n = Math.Min(3, stop - pos); all = Join(all, Record(h, pos, n)); pos += n; }
                all = Join(all, Record(h, pos, h.Length - pos));
                s.Write(all, 0, all.Length); break;
            case 'O':
                s.Write(h, 0, cut);
                c.Client.Send(new byte[] { (byte)'a' }, SocketFlags.OutOfBand);
                s.Write(h, cut, h.Length - cut); break;
            default: s.Write(h, 0, cut); s.Write(h, cut, h.Length - cut); break;
        }
    }

    static void Disorder(TcpClient c, byte[] d, int cut)
    {
        short ttl = c.Client.Ttl;
        c.Client.Ttl = 1;
        try { c.Client.Send(d, 0, cut, SocketFlags.None); }
        finally { c.Client.Ttl = ttl; }
        c.Client.Send(d, cut, d.Length - cut, SocketFlags.None);
    }

    static byte[] Join(byte[] a, byte[] b)
    {
        var r = new byte[a.Length + b.Length];
        a.CopyTo(r, 0); b.CopyTo(r, a.Length);
        return r;
    }

    // ---------- Bu internette hangi yontem calisiyor? ----------

    // Hepsini ayni anda dene; sertifikasi dogrulanan gercek Discord cevabi alan ilk yontemi sec.
    static bool Calibrate()
    {
        const string host = "discord.com";
        var ips = Resolve(host);
        var ok = new bool[Order.Length];
        var threads = new Thread[Order.Length];
        for (int i = 0; i < Order.Length; i++)
        {
            int k = i;
            threads[k] = new Thread(() => ok[k] = Probe(ips[k % ips.Count], host, Order[k]));
            threads[k].IsBackground = true;
            threads[k].Start();
        }
        var until = DateTime.UtcNow.AddSeconds(8);
        int best = -1;
        for (int i = 0; i < Order.Length; i++)      // tercih sirasiyla bekle, ilk calisan yeter
        {
            var left = until - DateTime.UtcNow;
            threads[i].Join(left > TimeSpan.Zero ? left : TimeSpan.Zero);
            if (ok[i]) { best = i; break; }
        }
        if (best < 0) { Log("deneme: hicbir yontem calismadi"); return false; }
        goodStrategy = best;
        Log("deneme: secilen yontem " + Order[best]);
        return true;
    }

    static bool Probe(IPAddress ip, string host, char how)
    {
        TcpClient c = null;
        try
        {
            c = Connect(ip, 443);
            c.GetStream().ReadTimeout = 7000;
            using (var ssl = new SslStream(new FirstWrite(c, host, how), false))
            {
                ssl.AuthenticateAsClient(host, null, SslProtocols.Tls12, false);
                Log("deneme: yontem " + how + " calisiyor");
                return true;
            }
        }
        catch (Exception e) { Log("deneme: yontem " + how + " olmadi: " + e.Message); return false; }
        finally { if (c != null) c.Close(); }
    }

    // Ilk yazmayi (ClientHello) secilen yontemle gonderen basit sarmalayici.
    class FirstWrite : Stream
    {
        readonly TcpClient c; readonly string host; readonly char how; bool sent;
        public FirstWrite(TcpClient c, string host, char how) { this.c = c; this.host = host; this.how = how; }
        public override void Write(byte[] b, int o, int n)
        {
            if (sent) { c.GetStream().Write(b, o, n); return; }
            sent = true;
            var d = new byte[n]; Buffer.BlockCopy(b, o, d, 0, n);
            SendHello(c, d, host, how);
        }
        public override int Read(byte[] b, int o, int n) { return c.GetStream().Read(b, o, n); }
        public override void Flush() { }
        public override bool CanRead { get { return true; } }
        public override bool CanWrite { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override long Seek(long a, SeekOrigin b) { throw new NotSupportedException(); }
        public override void SetLength(long v) { throw new NotSupportedException(); }
    }

    static byte[] Record(byte[] h, int off, int len)
    {
        var r = new byte[5 + len];
        r[0] = h[0]; r[1] = h[1]; r[2] = h[2];
        r[3] = (byte)(len >> 8); r[4] = (byte)len;
        Buffer.BlockCopy(h, off, r, 5, len);
        return r;
    }

    static int IndexOf(byte[] a, byte[] b)
    {
        for (int i = 0; i <= a.Length - b.Length; i++)
        {
            int j = 0;
            while (j < b.Length && a[i + j] == b[j]) j++;
            if (j == b.Length) return i;
        }
        return -1;
    }

    static void Relay(TcpClient a, TcpClient b)
    {
        var t = new Thread(() => Pump(a, b), 256 * 1024);
        t.IsBackground = true;
        t.Start();
        Pump(b, a);
        t.Join(60000);
        b.Close();
    }

    static void Pump(TcpClient from, TcpClient to)
    {
        var buf = new byte[32768];
        try
        {
            var f = from.GetStream(); var t = to.GetStream();
            int n;
            while ((n = f.Read(buf, 0, buf.Length)) > 0) t.Write(buf, 0, n);
            to.Client.Shutdown(SocketShutdown.Send);
        }
        catch { from.Close(); to.Close(); }
    }

    static string ReadHead(NetworkStream s)
    {
        var sb = new StringBuilder();
        while (sb.Length < 16384)
        {
            int b = s.ReadByte();
            if (b < 0) return null;
            sb.Append((char)b);
            if (b == '\n' && sb.Length >= 4 && sb.ToString(sb.Length - 4, 4) == "\r\n\r\n") return sb.ToString();
        }
        return null;
    }

    // Ilk TLS kaydini butunuyle oku (TLS degilse geleni oldugu gibi dondur).
    static byte[] ReadTlsRecord(NetworkStream s)
    {
        var buf = new byte[5 + 65535];
        int n = 0;
        while (true)
        {
            int r = s.Read(buf, n, buf.Length - n);
            if (r <= 0) return null;
            n += r;
            if (buf[0] != 0x16) break;
            if (n >= 5 && n >= 5 + ((buf[3] << 8) | buf[4])) break;
        }
        Array.Resize(ref buf, n);
        return buf;
    }

    static void Send(NetworkStream s, string t) { var b = Encoding.ASCII.GetBytes(t); s.Write(b, 0, b.Length); }

    // ---------- Sifreli DNS (Cloudflare, olmazsa Google) ----------

    class Entry { public List<IPAddress> Ips; public DateTime Until; }
    static readonly Dictionary<string, Entry> Cache = new Dictionary<string, Entry>();

    static List<IPAddress> Resolve(string host)
    {
        IPAddress lit;
        if (IPAddress.TryParse(host, out lit)) return new List<IPAddress> { lit };
        lock (Cache) { Entry e; if (Cache.TryGetValue(host, out e) && e.Until > DateTime.UtcNow) return e.Ips; }
        foreach (string url in new[] { "https://1.1.1.1/dns-query", "https://1.0.0.1/dns-query", "https://8.8.8.8/resolve", "https://9.9.9.9:5053/dns-query" })
        {
            try
            {
                var rq = (HttpWebRequest)WebRequest.Create(url + "?type=A&name=" + host);
                rq.Proxy = null; rq.Timeout = 3000; rq.Accept = "application/dns-json";
                string body;
                using (var rs = rq.GetResponse())
                using (var rd = new StreamReader(rs.GetResponseStream())) body = rd.ReadToEnd();
                var ips = new List<IPAddress>();
                foreach (Match m in Regex.Matches(body, "\"data\":\\s*\"(\\d+\\.\\d+\\.\\d+\\.\\d+)\""))
                    ips.Add(IPAddress.Parse(m.Groups[1].Value));
                if (ips.Count == 0) break;      // sunucu "boyle bir ad yok" dedi
                lock (Cache) Cache[host] = new Entry { Ips = ips, Until = DateTime.UtcNow.AddMinutes(5) };
                return ips;
            }
            catch (Exception e) { Log("DNS " + url + ": " + e.Message); }
        }
        // Sifreli DNS tamamen kapaliysa: Discord'un bilinen (Cloudflare) adresleri.
        if (Regex.IsMatch(host, @"(^|\.)(discord\.com|discord\.gg|discordapp\.com|discordapp\.net)$"))
        {
            var known = new List<IPAddress>();
            foreach (string a in new[] { "162.159.128.233", "162.159.135.232", "162.159.136.232", "162.159.137.232", "162.159.138.232" })
                known.Add(IPAddress.Parse(a));
            return known;
        }
        return new List<IPAddress>();
    }

    internal static void Log(string s)
    {
        lock (LogLock)
            try
            {
                var fi = new FileInfo(logPath);
                if (fi.Exists && fi.Length > 1000000) File.WriteAllText(logPath, "");
                File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss ") + s + "\r\n");
            }
            catch { }
    }
}

// Phoenix icin gecici Windows proxy kurali. Kural sadece Discord adreslerini bu programa yollar, gerisi dogrudan gider.
// Eski ayar proxy-yedek.txt'de durur; bilgisayar aniden kapanirsa sonraki Windows acilisinda geri alinir (RunOnce).
static class WinProxy
{
    public const string PacPath = "/discord-dpi.pac";
    const string RunOnce = @"Software\Microsoft\Windows\CurrentVersion\RunOnce";
    const int Manual = 2, AutoUrl = 4;

    [StructLayout(LayoutKind.Explicit)]
    struct Val { [FieldOffset(0)] public int I; [FieldOffset(0)] public IntPtr P; [FieldOffset(0)] public System.Runtime.InteropServices.ComTypes.FILETIME T; }
    [StructLayout(LayoutKind.Sequential)] struct Opt { public int Id; public Val V; }
    [StructLayout(LayoutKind.Sequential)] struct OptList { public int Size; public IntPtr Conn; public int Count, Err; public IntPtr Opts; }
    [DllImport("wininet.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool InternetSetOptionW(IntPtr h, int option, IntPtr buf, int len);
    [DllImport("wininet.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool InternetQueryOptionW(IntPtr h, int option, IntPtr buf, ref int len);

    static string Backup { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "proxy-yedek.txt"); } }
    static bool Ours(string url) { return url.StartsWith("http://127.0.0.1:") && url.EndsWith(PacPath); }

    public static string Pac(int port)
    {
        return "function FindProxyForURL(u,h){h=h.toLowerCase();"
            + "if(u.substring(0,5)!='http:'&&/(^|\\.)(discord\\.com|discord\\.gg|discordapp\\.com|discordapp\\.net|discord\\.media)$/.test(h))"
            + "return 'PROXY 127.0.0.1:" + port + "; DIRECT';return 'DIRECT';}";
    }

    public static void Apply(int port)
    {
        try
        {
            int flags; string url;
            Read(out flags, out url);
            if (!Ours(url))
            {
                if ((flags & Manual) != 0 || ((flags & AutoUrl) != 0 && url != ""))
                {
                    Program.Log("Windows'ta baska bir proxy ayari var, dokunulmadi; Rust surumu baglanamayabilir");
                    return;
                }
                File.WriteAllText(Backup, flags + "\n" + url);
            }
            else flags &= ~AutoUrl;
            using (var k = Registry.CurrentUser.CreateSubKey(RunOnce))
                k.SetValue("DiscordDPI", "\"" + Application.ExecutablePath + "\" --temizle");
            Write(flags | AutoUrl, "http://127.0.0.1:" + port + PacPath);
            Program.Log("proxy kurali eklendi (sadece Discord adresleri)");
        }
        catch (Exception e) { Program.Log("proxy kurali eklenemedi: " + e.Message); }
    }

    public static void Restore()
    {
        try
        {
            int flags; string url;
            Read(out flags, out url);
            if (Ours(url))      // baska biri degistirdiyse dokunma
            {
                int oldFlags = flags & ~AutoUrl; string oldUrl = "";
                if (File.Exists(Backup))
                {
                    string[] b = File.ReadAllText(Backup).Split('\n');
                    int f;
                    if (int.TryParse(b[0], out f)) { oldFlags = f; oldUrl = b.Length > 1 ? b[1] : ""; }
                }
                Write(oldFlags, oldUrl);
                Program.Log("proxy kurali geri alindi");
            }
            File.Delete(Backup);
            using (var k = Registry.CurrentUser.OpenSubKey(RunOnce, true))
                if (k != null) k.DeleteValue("DiscordDPI", false);
        }
        catch (Exception e) { Program.Log("proxy kurali geri alinamadi: " + e.Message); }
    }

    static OptList Make(int flags, string url, out IntPtr opts)
    {
        int size = Marshal.SizeOf(typeof(Opt));
        opts = Marshal.AllocHGlobal(size * 2);
        var a = new Opt(); a.Id = 1; a.V.I = flags;                          // INTERNET_PER_CONN_FLAGS
        var b = new Opt(); b.Id = 4;                                         // INTERNET_PER_CONN_AUTOCONFIG_URL
        if (!string.IsNullOrEmpty(url)) b.V.P = Marshal.StringToHGlobalUni(url);
        Marshal.StructureToPtr(a, opts, false);
        Marshal.StructureToPtr(b, new IntPtr(opts.ToInt64() + size), false);
        var l = new OptList(); l.Size = Marshal.SizeOf(typeof(OptList)); l.Count = 2; l.Opts = opts;
        return l;
    }

    static void Read(out int flags, out string url)
    {
        IntPtr opts;
        var l = Make(0, null, out opts);
        IntPtr buf = Marshal.AllocHGlobal(l.Size);
        Marshal.StructureToPtr(l, buf, false);
        int len = l.Size;
        if (!InternetQueryOptionW(IntPtr.Zero, 75, buf, ref len)) throw new System.ComponentModel.Win32Exception();
        var a = (Opt)Marshal.PtrToStructure(opts, typeof(Opt));
        var b = (Opt)Marshal.PtrToStructure(new IntPtr(opts.ToInt64() + Marshal.SizeOf(typeof(Opt))), typeof(Opt));
        flags = a.V.I;
        url = b.V.P == IntPtr.Zero ? "" : Marshal.PtrToStringUni(b.V.P);
    }

    static void Write(int flags, string url)
    {
        IntPtr opts;
        var l = Make(flags, url, out opts);
        IntPtr buf = Marshal.AllocHGlobal(l.Size);
        Marshal.StructureToPtr(l, buf, false);
        if (!InternetSetOptionW(IntPtr.Zero, 75, buf, l.Size)) throw new System.ComponentModel.Win32Exception();
        InternetSetOptionW(IntPtr.Zero, 39, IntPtr.Zero, 0);                 // ayar degisti
        InternetSetOptionW(IntPtr.Zero, 37, IntPtr.Zero, 0);                 // yenile
    }
}
