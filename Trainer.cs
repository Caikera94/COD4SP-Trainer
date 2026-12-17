// Call of Duty 4 (2007) Singleplayer Trainer - iw3sp.exe
// F5 God mode | F6 Municao | F7 Sprint | F8 Sem tranco ao levar tiro | F9 Super pulo | F10 Folego | F11 Melee
// Funciona localizando os dvars do engine na memoria pelo nome (independe de versao/offset fixo).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

static class Native
{
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] public static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool ReadProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out int read);
    [DllImport("kernel32.dll", SetLastError = true)]
    public static extern bool WriteProcessMemory(IntPtr h, IntPtr addr, byte[] buf, int size, out int written);
    [DllImport("kernel32.dll")]
    public static extern int VirtualQueryEx(IntPtr h, IntPtr addr, out MBI mbi, int len);
    [DllImport("user32.dll")] public static extern short GetAsyncKeyState(int vk);

    [StructLayout(LayoutKind.Sequential)]
    public struct MBI
    {
        public IntPtr BaseAddress, AllocationBase;
        public uint AllocationProtect;
        public IntPtr RegionSize;
        public uint State, Protect, Type;
    }
    public const uint MEM_COMMIT = 0x1000, PAGE_GUARD = 0x100, PAGE_NOACCESS = 0x01;
    public const uint RW_MASK = 0x04 | 0x08 | 0x40 | 0x80; // RW, WRITECOPY, EXEC_RW, EXEC_WRITECOPY
}

class Dvar
{
    public string Name;
    public int Addr;        // endereco do dvar_t
    public byte Type;       // 0=bool 1=float 5=int ...
    public int NamePtr;     // ponteiro do nome (para validar se o dvar continua no lugar)
    public int ValueAddr { get { return Addr + 0xC; } } // dvar_t.current (IW3)
}

class Game
{
    public Process Proc;
    public IntPtr H;
    public Dictionary<string, Dvar> Dvars = new Dictionary<string, Dvar>();

    public bool Alive { get { try { return Proc != null && !Proc.HasExited; } catch { return false; } } }

    public byte[] Read(int addr, int size)
    {
        var b = new byte[size]; int r;
        return Native.ReadProcessMemory(H, (IntPtr)addr, b, size, out r) && r == size ? b : null;
    }
    public bool Write(int addr, byte[] data)
    {
        int w; return Native.WriteProcessMemory(H, (IntPtr)addr, data, data.Length, out w);
    }

    const int CHUNK = 4 * 1024 * 1024;

    // Percorre a memoria do processo em blocos de ate 4MB (sem carregar tudo de uma vez).
    void ForEachChunk(int lo, int hi, bool writableOnly, int overlap, Action<int, byte[], int> fn)
    {
        long addr = Math.Max(0x10000, lo);
        Native.MBI m;
        while (addr < hi && Native.VirtualQueryEx(H, (IntPtr)addr, out m, Marshal.SizeOf(typeof(Native.MBI))) != 0)
        {
            long rbase = m.BaseAddress.ToInt64(), size = m.RegionSize.ToInt64();
            if (size <= 0) break;
            if (m.State == Native.MEM_COMMIT && (m.Protect & Native.PAGE_GUARD) == 0 &&
                (m.Protect & Native.PAGE_NOACCESS) == 0 && m.Protect != 0 &&
                (!writableOnly || (m.Protect & Native.RW_MASK) != 0))
            {
                long start = Math.Max(rbase, lo), end = Math.Min(rbase + size, hi);
                var buf = new byte[CHUNK + overlap];
                for (long p = start; p < end; p += CHUNK)
                {
                    int len = (int)Math.Min(CHUNK + overlap, end - p);
                    int r;
                    if (Native.ReadProcessMemory(H, (IntPtr)p, buf, len, out r) && r > 0) fn((int)p, buf, r);
                }
            }
            addr = rbase + size;
        }
    }

    bool ReadableString(int ptr)
    {
        if (ptr < 0x10000) return false;
        var b = Read(ptr, 4);
        if (b == null) return false;
        foreach (var c in b) { if (c == 0) return true; if (c < 0x20 || c > 0x7E) return false; }
        return true;
    }

    // dvar_t (IW3): name@0, description@4, flags(u16)@8, type@0xA, modified@0xB, current@0xC
    bool TryMatch(int a, string name, out Dvar d)
    {
        d = null;
        var hdr = Read(a, 0x10);
        if (hdr == null || !ReadableString(BitConverter.ToInt32(hdr, 4))) return false; // description
        byte t = hdr[0xA];
        if (t > 10 || hdr[0xB] > 1) return false;
        d = new Dvar { Name = name, Addr = a, Type = t, NamePtr = BitConverter.ToInt32(hdr, 0) };
        return true;
    }

    public bool StillValid(Dvar d)
    {
        var b = Read(d.Addr, 4);
        return b != null && BitConverter.ToInt32(b, 0) == d.NamePtr;
    }

    // Procura os dvars pedidos (somente no modulo, para ser rapido) sem mexer em Dvars. Usado em segundo plano.
    public Dictionary<string, Dvar> FindInModule(ICollection<string> names)
    {
        var tmp = new Game { Proc = Proc, H = H };
        tmp.Resolve(names, false);
        return tmp.Dvars;
    }

    // Localiza os dvars pedidos. Retorna mensagem de erro ou null.
    public string Resolve(ICollection<string> names) { return Resolve(names, true); }
    public string Resolve(ICollection<string> names, bool fullFallback)
    {
        var mod = Proc.MainModule;
        int modBase = mod.BaseAddress.ToInt32();
        int modEnd = modBase + mod.ModuleMemorySize;

        // 1) enderecos das strings "\0nome\0" dentro do executavel
        var needles = new Dictionary<string, byte[]>();
        foreach (var n in names) needles[n] = Encoding.ASCII.GetBytes("\0" + n + "\0");
        var strToName = new Dictionary<int, string>();
        ForEachChunk(modBase, modEnd, false, 64, (baseAddr, buf, len) =>
        {
            for (int i = 0; i < len; i++)
            {
                if (i + 1 >= len) continue; // buf[i] ignorado: nome pode ser sufixo de outra string
                foreach (var kv in needles)
                {
                    var nd = kv.Value;
                    if (i + nd.Length > len || buf[i + 1] != nd[1]) continue;
                    int j = 2;
                    while (j < nd.Length && buf[i + j] == nd[j]) j++;
                    if (j == nd.Length) strToName[baseAddr + i + 1] = kv.Key;
                }
            }
        });

        // 2) ponteiros para essas strings em memoria gravavel => dvar_t.name
        Action<int, int> scanPtrs = (lo, hi) => ForEachChunk(lo, hi, true, 0, (baseAddr, buf, len) =>
        {
            for (int i = 0; i + 4 <= len; i += 4)
            {
                string name;
                if (!strToName.TryGetValue(BitConverter.ToInt32(buf, i), out name) || Dvars.ContainsKey(name)) continue;
                Dvar d;
                if (TryMatch(baseAddr + i, name, out d)) Dvars[name] = d;
            }
        });
        scanPtrs(modBase, modEnd);                                       // dvarPool fica no .data do exe
        if (fullFallback && Dvars.Count < names.Count) scanPtrs(0x10000, 0x7FFF0000); // fallback: memoria inteira

        var missing = new List<string>();
        foreach (var n in names) if (!Dvars.ContainsKey(n)) missing.Add(n);
        if (strToName.Count == 0) return "Strings dos dvars nao encontradas no executavel.";
        return missing.Count == 0 ? null : "Nao encontrados: " + string.Join(", ", missing.ToArray());
    }

    // Codifica o valor conforme o tipo do dvar (0=bool, 1=float, 5=int)
    public byte[] Encode(Dvar d, double v)
    {
        if (d.Type == 0) return new byte[] { (byte)(v != 0 ? 1 : 0) };
        if (d.Type == 5) return BitConverter.GetBytes((int)v);
        return BitConverter.GetBytes((float)v);
    }
    public int Size(Dvar d) { return d.Type == 0 ? 1 : 4; }
}

class Feature
{
    public string Label;
    public int VKey;          // tecla de atalho
    public string KeyName;
    public KeyValuePair<string, double>[] Sets; // dvar => valor forcado
    public CheckBox Box;
    public Dictionary<string, byte[]> Originals = new Dictionary<string, byte[]>();

    public Feature(string label, int vkey, string keyName, params object[] pairs)
    {
        Label = label; VKey = vkey; KeyName = keyName;
        Sets = new KeyValuePair<string, double>[pairs.Length / 2];
        for (int i = 0; i < Sets.Length; i++)
            Sets[i] = new KeyValuePair<string, double>((string)pairs[2 * i], Convert.ToDouble(pairs[2 * i + 1]));
    }
}

class TrainerForm : Form
{
    // Cada recurso: dvars forcados enquanto ativo (reescritos a cada 100ms, restaurados ao desativar).
    static readonly Feature[] Features =
    {
        new Feature("Vida infinita (God mode)", 0x74, "F5",
            "player_damageMultiplier", 0, "player_radiusDamageMultiplier", 0, "player_meleeDamageMultiplier", 0,
            "player_deathInvulnerableToMelee", 1, "player_deathInvulnerableToProjectile", 1,
            "bg_fallDamageMinHeight", 100000, "bg_fallDamageMaxHeight", 100000),
        new Feature("Municao infinita", 0x75, "F6",
            "player_sustainAmmo", 1),
        new Feature("Sprint infinito", 0x76, "F7",
            "player_sprintTime", 100000, "player_sprintRechargePause", 0),
        new Feature("Sem tranco ao levar tiro", 0x77, "F8",
            "bg_viewKickScale", 0, "bg_viewKickMin", 0, "bg_viewKickMax", 0, "bg_viewKickRandom", 0),
        new Feature("Super pulo", 0x78, "F9",
            "jump_height", 140, "jump_slowdownEnable", 0),
        new Feature("Folego infinito (sniper)", 0x79, "F10",
            "player_breath_hold_time", 100000),
        new Feature("Corpo a corpo com alcance maior", 0x7A, "F11",
            "player_meleeRange", 200),
    };

    Label lblStatus = new Label();
    Timer timer = new Timer();
    Game game;
    bool[] prevKeys = new bool[Features.Length];
    int retryTick;

    public TrainerForm()
    {
        Text = "CoD4 SP Trainer";
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { } // usa o icone embutido no exe
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        TopMost = true;

        int y = 12;
        foreach (var f in Features)
        {
            var feat = f;
            f.Box = new CheckBox { Text = "[" + f.KeyName + "] " + f.Label };
            f.Box.SetBounds(15, y, 290, 24);
            f.Box.CheckedChanged += (s, e) => Toggle(feat);
            Controls.Add(f.Box);
            y += 28;
        }
        lblStatus.SetBounds(15, y + 6, 290, 50); lblStatus.Text = "Aguardando iw3sp.exe...";
        Controls.Add(lblStatus);
        ClientSize = new Size(320, y + 62);

        timer.Interval = 100;
        timer.Tick += Tick;
        timer.Start();
    }

    void Tick(object s, EventArgs e)
    {
        for (int i = 0; i < Features.Length; i++)
        {
            bool down = (Native.GetAsyncKeyState(Features[i].VKey) & 0x8000) != 0;
            if (down && !prevKeys[i]) Features[i].Box.Checked = !Features[i].Box.Checked;
            prevKeys[i] = down;
        }

        if (game == null || !game.Alive)
        {
            if (game != null) { Native.CloseHandle(game.H); game = null; lblStatus.Text = "Jogo fechado. Aguardando iw3sp.exe..."; }
            if (++retryTick % 20 != 0) return; // tenta a cada ~2s
            Attach();
            return;
        }
        Maintain();
        Apply();
    }

    void Attach()
    {
        var ps = Process.GetProcessesByName("iw3sp");
        if (ps.Length == 0) return;
        var p = ps[0];
        if ((DateTime.Now - p.StartTime).TotalSeconds < 8) { lblStatus.Text = "Jogo iniciando..."; return; }
        var h = Native.OpenProcess(0x0010 | 0x0020 | 0x0008 | 0x0400, false, p.Id);
        if (h == IntPtr.Zero) { lblStatus.Text = "Falha ao abrir processo. Execute como administrador."; return; }
        var g = new Game { Proc = p, H = h };
        lblStatus.Text = "Procurando enderecos..."; Refresh();
        var names = new HashSet<string>();
        foreach (var f in Features) foreach (var kv in f.Sets) names.Add(kv.Key);
        string err;
        try { err = g.Resolve(names); }
        catch (Exception ex) { err = ex.Message; }
        game = g; allNames = names;
        UpdateStatus();
        foreach (var f in Features) if (f.Box.Checked) SaveOriginals(f);
    }

    HashSet<string> allNames = new HashSet<string>();
    volatile bool rescanning;
    Dictionary<string, Dvar> rescanResult;
    int rescanTick;

    void UpdateStatus()
    {
        int found = game.Dvars.Count, total = allNames.Count;
        lblStatus.Text = "Conectado ao iw3sp.exe (" + found + "/" + total + " dvars)." +
            (found < total ? "\nAlguns dvars so aparecem dentro de uma missao; continuo procurando..." : "");
    }

    // A cada ~3s: descarta dvars que sairam do lugar e procura (em segundo plano) os que faltam.
    // Algumas versoes do iw3sp.exe so registram os dvars do jogador ao carregar uma missao.
    void Maintain()
    {
        if (rescanResult != null)
        {
            foreach (var kv in rescanResult) if (!game.Dvars.ContainsKey(kv.Key)) game.Dvars[kv.Key] = kv.Value;
            rescanResult = null;
            UpdateStatus();
        }
        if (++rescanTick % 30 != 0) return;
        var gone = new List<string>();
        foreach (var d in game.Dvars.Values) if (!game.StillValid(d)) gone.Add(d.Name);
        foreach (var n in gone) { game.Dvars.Remove(n); foreach (var f in Features) f.Originals.Remove(n); }
        if (gone.Count > 0) UpdateStatus();
        if (rescanning || game.Dvars.Count >= allNames.Count) return;
        var missing = new List<string>();
        foreach (var n in allNames) if (!game.Dvars.ContainsKey(n)) missing.Add(n);
        var g = game;
        rescanning = true;
        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            try { var r = g.FindInModule(missing); if (r.Count > 0) rescanResult = r; }
            catch { }
            finally { rescanning = false; }
        });
    }

    IEnumerable<KeyValuePair<Dvar, double>> Targets(Feature f)
    {
        foreach (var kv in f.Sets) { Dvar d; if (game.Dvars.TryGetValue(kv.Key, out d)) yield return new KeyValuePair<Dvar, double>(d, kv.Value); }
    }

    void SaveOriginals(Feature f)
    {
        f.Originals.Clear();
        foreach (var t in Targets(f)) f.Originals[t.Key.Name] = game.Read(t.Key.ValueAddr, game.Size(t.Key));
    }

    void Restore(Feature f)
    {
        foreach (var t in Targets(f))
        {
            byte[] o;
            if (f.Originals.TryGetValue(t.Key.Name, out o) && o != null) game.Write(t.Key.ValueAddr, o);
        }
    }

    // Bip agudo subindo = ativado, grave descendo = desativado (em thread separada p/ nao travar)
    static void PlayBeep(bool on)
    {
        System.Threading.ThreadPool.QueueUserWorkItem(_ =>
        {
            try
            {
                if (on) { Console.Beep(900, 70); Console.Beep(1300, 90); }
                else { Console.Beep(700, 70); Console.Beep(450, 90); }
            }
            catch { }
        });
    }

    void Toggle(Feature f)
    {
        PlayBeep(f.Box.Checked);
        if (game == null || !game.Alive) return;
        if (f.Box.Checked) SaveOriginals(f); else Restore(f);
    }

    void Apply()
    {
        // Reescreve a cada 100ms porque scripts do jogo podem reajustar esses valores.
        foreach (var f in Features)
            if (f.Box.Checked)
                foreach (var t in Targets(f))
                {
                    if (!f.Originals.ContainsKey(t.Key.Name)) f.Originals[t.Key.Name] = game.Read(t.Key.ValueAddr, game.Size(t.Key));
                    game.Write(t.Key.ValueAddr, game.Encode(t.Key, t.Value));
                }
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (game != null && game.Alive) foreach (var f in Features) if (f.Box.Checked) Restore(f);
        base.OnFormClosing(e);
    }

    [STAThread]
    static void Main()
    {
        Application.EnableVisualStyles();
        Application.Run(new TrainerForm());
    }
}
