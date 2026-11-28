using System;
using System.IO;
using System.Drawing;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Threading;
using System.Collections.Generic;
using System.Web.Script.Serialization;
using System.Net;
using System.Threading.Tasks;

static class Program {
    public static string Root = AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
    public static readonly Encoding Utf8 = new UTF8Encoding(false);
    public const string Server = "rishiipredel.millida.host";
    static bool newInstallation;
    [StructLayout(LayoutKind.Sequential)] class MemoryStatus {
        public uint length = (uint)Marshal.SizeOf(typeof(MemoryStatus));
        public uint load; public ulong total, available, pageTotal, pageAvailable, virtualTotal, virtualAvailable, extended;
    }
    [DllImport("kernel32.dll", CharSet=CharSet.Auto, SetLastError=true)]
    static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus status);
    public static int TotalRam() {
        var status = new MemoryStatus();
        return GlobalMemoryStatusEx(status) ? (int)Math.Round(status.total / 1073741824.0) : 8;
    }
    public static string Engine { get { return Path.Combine(Root, "engine"); } }
    public static string Instance { get { return Path.Combine(Engine, "instances", "Freakland"); } }
    public static string Uuid(string nick) {
        byte[] bytes;
        using (var md5 = MD5.Create()) bytes = md5.ComputeHash(Encoding.UTF8.GetBytes("OfflinePlayer:" + nick));
        bytes[6] = (byte)((bytes[6] & 15) | 48); bytes[8] = (byte)((bytes[8] & 63) | 128);
        return BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
    }
    public static void Write(string path, string value) {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string tmp = path + ".tmp";
        File.WriteAllText(tmp, value, Utf8);
        if(File.Exists(path)) File.Replace(tmp, path, null); else File.Move(tmp, path);
    }
    public static void Prepare(string nick, int ram, bool join) {
        if (!Regex.IsMatch(nick, "^[A-Za-z0-9_]{3,16}$")) throw new Exception("Ник: 3–16 латинских букв, цифр или символов _. Без пробелов.");
        if (ram < 4 || ram > Math.Min(24, Math.Max(4, TotalRam() - 3))) throw new Exception("Выберите память в пределах шкалы.");
        string java = Path.Combine(Root, "runtime", "jdk-21.0.11+10", "bin", "javaw.exe");
        if(!File.Exists(java) || !File.Exists(Path.Combine(Engine, "elyprismlauncher.exe"))) throw new Exception("Распакуйте весь архив в отдельную папку. Рядом с лаунчером должны быть engine и runtime.");
        string manifest = File.ReadAllText(Path.Combine(Instance, "mmc-pack.json"));
        if(!manifest.Contains("21.1.244") || !manifest.Contains("1.21.1")) throw new Exception("Повреждены настройки версии сборки. Распакуйте исходный архив заново в другую папку.");
        string j = java.Replace('\\', '/');
        newInstallation=!File.Exists(Path.Combine(Root,"settings.ini")) && !File.Exists(Path.Combine(Engine,"accounts.json"));
        Write(Path.Combine(Instance, "instance.cfg"),
            "[General]\nConfigVersion=1.3\nInstanceType=OneSix\nname=Freakland Create 5.0.1\n" +
            "OverrideJavaLocation=true\nOverrideJava=true\nAutomaticJava=false\nJavaPath="+j+"\n"+
            "OverrideMemory=true\nMinMemAlloc=1024\nMaxMemAlloc="+(ram*1024)+"\n"+
            "OverrideJavaArgs=true\nJvmArgs=-Dquickskin.sharedLibrary=false\n"+
            "OverrideConsole=true\nShowConsole=false\nShowConsoleOnError=true\nAutoCloseConsole=true\n"+
            "OverrideElyPatch=true\nElyPatchPreference=3\n");
        Write(Path.Combine(Engine, "elyprismlauncher.cfg"),
            "[General]\nConfigVersion=1.3\nLanguage=ru\nInstanceDir=instances\nSelectedInstance=Freakland\n"+
            "JavaPath="+j+"\nJavaVersion=21.0.11\nJavaArchitecture=64\nJavaRealArchitecture=amd64\n"+
            "AutomaticJavaDownload=false\nAutomaticJavaSwitch=false\nIgnoreJavaWizard=true\n"+
            "MinMemAlloc=1024\nMaxMemAlloc="+(ram*1024)+"\nElyPatchPreference=3\n"+
            "ShowConsole=false\nShowConsoleOnError=true\nAutoCloseConsole=true\nCloseAfterLaunch=true\nQuitAfterGameStop=true\n"+
            "CheckUpdate=false\nNumberOfConcurrentDownloads=6\nUserAskedAboutAutomaticJavaDownload=true\n"+
            "ApplicationTheme=dark\nIconTheme=pe_colored\nPastebinURL=\n");
        foreach(string legacy in new [] {"Prism Launcher", "PolyMC", "MultiMC"})
            Write(Path.Combine(Engine, legacy+"_nomigrate.txt"), "Portable private instance. Do not import other launchers.\n");
        string id = Uuid(nick);
        Write(Path.Combine(Engine, "accounts.json"),
            "{\"formatVersion\":3,\"accounts\":[{\"active\":true,\"type\":\"Offline\",\"profile\":{\"id\":\""+id+
            "\",\"name\":\""+nick+"\",\"skin\":{\"id\":\"\",\"url\":\"\",\"variant\":\"classic\"},\"capes\":[]},"+
            "\"ygg\":{\"token\":\"0\",\"extra\":{\"userName\":\""+nick+"\",\"clientToken\":\""+id+"\"}}}]}");
        Write(Path.Combine(Root, "settings.ini"), "Nickname="+nick+"\nMemoryGB="+ram+"\nJoinServer="+join+"\n");
        // Skin selection belongs to Quick Skin in Minecraft; preserve its current settings.
    }
    public static bool EngineRunning() {
        foreach(var p in Process.GetProcessesByName("elyprismlauncher")) {
            try { if(string.Equals(p.MainModule.FileName, Path.Combine(Engine,"elyprismlauncher.exe"), StringComparison.OrdinalIgnoreCase)) return true; }
            catch { } finally { p.Dispose(); }
        }
        foreach(string name in new [] {"java", "javaw"}) {
            foreach(var p in Process.GetProcessesByName(name)) {
                try { if(p.MainModule.FileName.StartsWith(Path.Combine(Root,"runtime")+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) return true; }
                catch { } finally { p.Dispose(); }
            }
        }
        // Pinecone can close after launching Java; check its instance lock as well.
        string lockPath = Path.Combine(Instance, "instance.lock");
        if(File.Exists(lockPath)) {
            try { using(File.Open(lockPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None)) {} }
            catch(IOException) { return true; }
        }
        return false;
    }
    public static Process Launch(string nick, bool join) {
        var info = new ProcessStartInfo(Path.Combine(Engine,"elyprismlauncher.exe"),
            "--dir . --launch Freakland --profile " + nick + (join ? " --server " + Server : ""));
        info.WorkingDirectory = Engine;
        info.UseShellExecute = false;
        info.EnvironmentVariables["JAVA_HOME"] = Path.Combine(Root,"runtime","jdk-21.0.11+10");
        return Process.Start(info);
    }
    public static void EnsureSkinMod() {
        const string name="Quick Skin - NeoForge - 1.21.1-5.0.2.jar";
        const string expected="c61cde1fdfbfc25e270240d9aa9ad33d2b550393eca137ff1f4fd0ceb5797af53ddee2cd658df55caf7eaf954b65d61f5cbff740639afa42a2e6123276e94856";
        string mods=Path.Combine(Instance,"minecraft","mods"),target=Path.Combine(mods,name);
        Directory.CreateDirectory(mods);
        if(File.Exists(target) && FileHash(target)==expected)return;
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        string temporary=target+".download";
        try {
            using(var web=new DownloadClient()) {
                web.Headers[HttpRequestHeader.UserAgent]="FreaklandFriendsLauncher/2.0";
                web.DownloadFile("https://cdn.modrinth.com/data/zAIE84Ch/versions/Y863HK0w/Quick%20Skin%20-%20NeoForge%20-%201.21.1-5.0.2.jar",temporary);
            }
            if(FileHash(temporary)!=expected)throw new Exception("Скачанный мод скинов не прошёл проверку. Повтори запуск.");
            if(File.Exists(target))File.Replace(temporary,target,target+".previous");else File.Move(temporary,target);
        } catch(WebException ex) { throw new Exception("Не удалось скачать Quick Skin с Modrinth. Проверь интернет и нажми «Играть» ещё раз.\n"+ex.Message,ex); }
        finally {if(File.Exists(temporary))File.Delete(temporary);}
    }
    public static void EnsureGameReady() {
        string game=Path.Combine(Instance,"minecraft");
        string marker=Path.Combine(game,"config","andrey-client-profile-v1.done");
        string dhMarker=Path.Combine(game,"config","andrey-dh-repair-3.2.1.done");
        string headlightsMarker=Path.Combine(game,"config","andrey-headlights-3.2.2.done");
        if(!File.Exists(marker) || !File.Exists(dhMarker) || !File.Exists(headlightsMarker)) {
            string libraries=Path.Combine(Engine,"libraries");
            string[] paths={Path.Combine(game,"mods","andrey-client-1.0.0.jar"),
                Path.Combine(libraries,"com","electronwill","night-config","core","3.8.3","core-3.8.3.jar"),
                Path.Combine(libraries,"com","electronwill","night-config","toml","3.8.3","toml-3.8.3.jar")};
            foreach(string path in paths)if(!File.Exists(path))throw new Exception("Не хватает файла настройки клиента: "+Path.GetFileName(path)+". Установи полный патч 3.2.2.");
            var info=new ProcessStartInfo(Path.Combine(Root,"runtime","jdk-21.0.11+10","bin","javaw.exe"),
                "-Xmx128m -cp \""+string.Join(";",paths)+"\" andrey.client.SettingsSetup \""+game+"\""+(newInstallation?" --new-install":""));
            info.UseShellExecute=false; info.CreateNoWindow=true; info.RedirectStandardOutput=true; info.RedirectStandardError=true;
            using(var process=Process.Start(info)) {
                var output=process.StandardOutput.ReadToEndAsync(); var error=process.StandardError.ReadToEndAsync();
                if(!process.WaitForExit(60000)){process.Kill();throw new Exception("Настройка игры заняла слишком много времени. Попробуй запустить ещё раз.");}
                Program.Write(Path.Combine(Root,"launcher-profile.log"),output.Result+error.Result);
                if(process.ExitCode!=0 || !File.Exists(marker) || !File.Exists(dhMarker) || !File.Exists(headlightsMarker))throw new Exception("Не удалось применить настройки игры. Прежние файлы сохранены; подробности — launcher-profile.log.");
            }
        }
        EnsureSkinMod();
    }
    static string FileHash(string path) {
        using(var stream=File.OpenRead(path)) using(var hash=SHA512.Create())
            return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-","").ToLowerInvariant();
    }
    sealed class DownloadClient : WebClient {
        protected override WebRequest GetWebRequest(Uri uri) { var request=base.GetWebRequest(uri); request.Timeout=30000; var http=request as HttpWebRequest;if(http!=null)http.ReadWriteTimeout=30000;return request; }
    }
    [STAThread] static int Main(string[] args) {
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        try {
            if(args.Length==3 && args[0]=="--apply-update") return Updates.RunHelper(args[1],int.Parse(args[2]));
            if(args.Length > 0 && args[0] == "--prepare-test") { Prepare("FreaklandTest", 4, false); return 0; }
            if(args.Length > 0 && args[0] == "--smoke-test") { if(EngineRunning()) throw new Exception("Test client already running"); Prepare("FreaklandTest", Math.Min(8,Math.Max(4,TotalRam()-3)), false); EnsureGameReady(); Launch("FreaklandTest", false); return 0; }
            if(args.Length > 1 && args[0] == "--render") {
                using(var f = new LauncherForm(false)) { f.Show(); Application.DoEvents(); using(var bmp = new Bitmap(f.Width,f.Height)) { f.DrawToBitmap(bmp, new Rectangle(Point.Empty,f.Size)); bmp.Save(args[1]); } } return 0;
            }
            bool created;
            using(var mutex = new Mutex(true,"Local\\FreaklandMini_"+Uuid(Root),out created)) {
                if(!created) { MessageBox.Show("Мини-лаунчер уже открыт.","Freakland"); return 0; }
                Updates.Recover();
                Application.Run(new LauncherForm());
            }
            return 0;
        } catch(Exception ex) {
            try { File.AppendAllText(Path.Combine(Root,"launcher-error.log"),DateTime.Now+" "+ex+Environment.NewLine); } catch {}
            MessageBox.Show(ex.Message,"Freakland — ошибка",MessageBoxButtons.OK,MessageBoxIcon.Error); return 1;
        }
    }
}

sealed class LauncherForm : Form {
    TextBox nickname;
    TrackBar ram;
    Label amount, hint, status, updateTitle, updateDetail;
    CheckBox join;
    Button play, update;
    bool updating, starting, checking;
    UpdatePlan availableUpdate;
    readonly int total = Program.TotalRam();
    readonly Color muted = Color.FromArgb(159, 171, 185);
    readonly Color accent = Color.FromArgb(245, 191, 111);
    readonly Color surface = Color.FromArgb(29, 37, 48);
    readonly System.Windows.Forms.Timer updateTimer = new System.Windows.Forms.Timer();
    readonly ToolTip tips = new ToolTip();
    readonly Func<UpdatePlan> checkUpdate;
    readonly Action ensureMods;
    readonly Func<string, bool, Process> launchGame;

    Label LabelAt(string text, int x, int y, int w, int h, float size, Color color, FontStyle style) {
        var label = new Label { Text=text, Location=new Point(x,y), Size=new Size(w,h), ForeColor=color,
            BackColor=Color.Transparent, Font=new Font("Segoe UI",size,style) };
        Controls.Add(label); return label;
    }
    Button ButtonAt(string text, int x, int y, int w, int h) {
        var button = new Button { Text=text, Location=new Point(x,y), Size=new Size(w,h), FlatStyle=FlatStyle.Flat,
            BackColor=surface, ForeColor=Color.White, Cursor=Cursors.Hand, UseVisualStyleBackColor=false };
        button.FlatAppearance.BorderSize=0;
        button.FlatAppearance.MouseOverBackColor=Color.FromArgb(53,65,79);
        Controls.Add(button); return button;
    }
    public LauncherForm() : this(true, Updates.Check, Program.EnsureGameReady, Program.Launch) { }
    internal LauncherForm(bool automaticChecks) : this(automaticChecks, Updates.Check, Program.EnsureGameReady, Program.Launch) { }
    internal LauncherForm(bool automaticChecks, Func<UpdatePlan> check, Action ensure, Func<string,bool,Process> launch) {
        checkUpdate=check; ensureMods=ensure; launchGame=launch;
        Text="Сервер Андрея"; ClientSize=new Size(720,690); StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(17,23,31); ForeColor=Color.White; Font=new Font("Segoe UI",10);
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false; AutoScaleMode=AutoScaleMode.Dpi;
        DoubleBuffered=true;
        string icon=Path.Combine(Program.Root,"assets","cat.ico");
        if(File.Exists(icon)) Icon=new Icon(icon);
        string cat=Path.Combine(Program.Root,"assets","cat.jpg");
        if(File.Exists(cat)) {
            var photo=new PictureBox {Location=new Point(596,26),Size=new Size(92,92),SizeMode=PictureBoxSizeMode.Zoom,Image=Image.FromFile(cat)};
            using(var shape=new System.Drawing.Drawing2D.GraphicsPath()) {
                shape.AddEllipse(0,0,91,91); photo.Region=new Region(shape);
            }
            Controls.Add(photo);
            FormClosed+=delegate {photo.Image.Dispose(); photo.Region.Dispose();};
        }
        LabelAt("СЕРВЕР АНДРЕЯ",32,27,540,24,11,accent,FontStyle.Bold);
        LabelAt("Твой мир. Твои друзья.",29,59,555,46,25,Color.White,FontStyle.Bold);
        LabelAt("Create 5.0.1   /   Minecraft 1.21.1   /   NeoForge 21.1.244",33,110,555,24,9,muted,FontStyle.Regular);

        var serverCard=new Panel {Location=new Point(32,150),Size=new Size(656,60),BackColor=surface};
        Controls.Add(serverCard);
        serverCard.Controls.Add(new Label {Text="АДРЕС СЕРВЕРА",Location=new Point(16,10),Size=new Size(160,18),ForeColor=muted,Font=new Font("Segoe UI",8,FontStyle.Bold)});
        serverCard.Controls.Add(new Label {Text=Program.Server,Location=new Point(16,29),Size=new Size(460,24),ForeColor=Color.White,Font=new Font("Segoe UI",11,FontStyle.Bold)});
        var copy=new Button {Text="Копировать",Location=new Point(520,12),Size=new Size(120,36),FlatStyle=FlatStyle.Flat,BackColor=surface,ForeColor=accent,Cursor=Cursors.Hand};
        copy.FlatAppearance.BorderColor=Color.FromArgb(66,76,88); serverCard.Controls.Add(copy);
        copy.Click+=delegate {try {Clipboard.SetText(Program.Server); status.Text="Адрес сервера скопирован.";}catch {status.Text="Не удалось скопировать адрес. Он указан выше.";} };

        LabelAt("ТВОЙ НИК",32,232,500,22,9,muted,FontStyle.Bold);
        nickname=new TextBox {Location=new Point(33,261),Size=new Size(654,36),Font=new Font("Segoe UI",16),BackColor=surface,ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,MaxLength=16};
        Controls.Add(nickname);
        tips.SetToolTip(nickname,"Постоянный ник: 3–16 латинских букв, цифр или _. Смена ника создаёт другого игрока на сервере.");
        LabelAt("ПАМЯТЬ ДЛЯ ИГРЫ",32,319,400,24,9,muted,FontStyle.Bold);
        amount=LabelAt("",560,307,127,38,21,accent,FontStyle.Bold); amount.TextAlign=ContentAlignment.MiddleRight;
        ram=new TrackBar {Location=new Point(26,352),Size=new Size(668,36),Minimum=4,Maximum=Math.Min(24,Math.Max(4,total-3)),TickStyle=TickStyle.None,LargeChange=2};
        ram.Value=Math.Min(ram.Maximum,total>=16?8:total>=12?6:4); Controls.Add(ram);
        hint=LabelAt("",33,390,654,23,9,muted,FontStyle.Regular);
        join=new CheckBox {Text="Сразу подключаться к серверу",Location=new Point(33,422),Size=new Size(654,25),Checked=true}; Controls.Add(join);
        play=ButtonAt("ИГРАТЬ",32,462,656,54); play.BackColor=accent; play.ForeColor=Color.FromArgb(38,30,19);
        play.FlatAppearance.MouseOverBackColor=Color.FromArgb(255,210,144);
        play.Font=new Font("Segoe UI",14,FontStyle.Bold);
        status=LabelAt("После запуска игры лаунчер закроется. Скины меняются в Minecraft.",33,528,654,23,9,muted,FontStyle.Regular);

        var updateCard=new Panel {Location=new Point(32,566),Size=new Size(656,71),BackColor=surface};
        Controls.Add(updateCard);
        updateTitle=new Label {Text="Обновления клиента",Location=new Point(16,12),Size=new Size(390,25),ForeColor=Color.White,Font=new Font("Segoe UI",11,FontStyle.Bold)};
        updateDetail=new Label {Text="Проверка при открытии и каждые 5 минут",Location=new Point(16,40),Size=new Size(390,20),ForeColor=muted,Font=new Font("Segoe UI",9)};
        update=new Button {Text="Проверить",Location=new Point(423,15),Size=new Size(217,41),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(48,60,73),ForeColor=Color.White,Cursor=Cursors.Hand};
        update.FlatAppearance.BorderSize=0;
        updateCard.Controls.AddRange(new Control[]{updateTitle,updateDetail,update});
        update.Click+=async delegate {if(availableUpdate==null)await CheckForUpdates();else await UpdateClient();};
        var files=ButtonAt("Папка игры",32,650,119,27); files.Font=new Font("Segoe UI",9); files.Click+=delegate {OpenDirectory(Path.Combine(Program.Instance,"minecraft"));};
        var logs=ButtonAt("Журнал запуска",161,650,145,27); logs.Font=new Font("Segoe UI",9); logs.Click+=delegate {OpenDirectory(Path.Combine(Program.Engine,"logs"));};
        var keys=ButtonAt("Клавиши",316,650,102,27); keys.Font=new Font("Segoe UI",9);
        keys.Click+=delegate {
            string guide=Path.Combine(Program.Instance,"minecraft","УПРАВЛЕНИЕ.txt");
            if(File.Exists(guide)) {try {Process.Start(new ProcessStartInfo(guide){UseShellExecute=true});}catch(Exception ex){MessageBox.Show(this,ex.Message,"Памятка");}}
            else MessageBox.Show(this,"F6 — голосовой чат\nF7 — выключить / включить микрофон\nF8 — веб-камера\nV — разговор по кнопке\nB — рюкзак, M — карта, J — метки, N — новая метка\nC — приближение, K — эмоции, F10 — скины\n\nПолная памятка появится в папке игры после первого запуска.","Клавиши клиента");
        };
        LabelAt("Клиент "+Updates.CurrentVersion(),430,654,258,24,9,muted,FontStyle.Regular).TextAlign=ContentAlignment.TopRight;

        string settings=Path.Combine(Program.Root,"settings.ini");
        if(File.Exists(settings)) foreach(var line in File.ReadAllLines(settings)) {
            if(line.StartsWith("Nickname="))nickname.Text=line.Substring(9);
            int value;
            if(line.StartsWith("MemoryGB=") && int.TryParse(line.Substring(9),out value))ram.Value=Math.Max(ram.Minimum,Math.Min(ram.Maximum,value));
            if(line.StartsWith("JoinServer="))join.Checked=line.Substring(11)!="False";
        }
        ram.ValueChanged+=delegate {UpdateRam();}; UpdateRam();
        play.Click+=async delegate {await StartGame();}; AcceptButton=play;
        FormClosing+=delegate(object sender,FormClosingEventArgs e) {if(updating || starting)e.Cancel=true;};
        updateTimer.Interval=5*60*1000;
        updateTimer.Tick+=async delegate {await CheckForUpdates();};
        if(automaticChecks) Shown+=async delegate {updateTimer.Start(); await CheckForUpdates();};
        FormClosed+=delegate {updateTimer.Dispose(); tips.Dispose();};
    }
    void OpenDirectory(string path) {
        try {Directory.CreateDirectory(path); Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=true});}
        catch(Exception ex) {MessageBox.Show(this,ex.Message,"Папка");}
    }
    void UpdateRam() {
        amount.Text=ram.Value+" ГБ";
        hint.Text=total<12 ? "Всего "+total+" ГБ. Для тяжёлой сборки памяти может не хватить."
            : "Всего "+total+" ГБ  ·  Останется системе: "+(total-ram.Value)+" ГБ  ·  Рекомендуем 6–8 ГБ";
    }
    void RefreshButtons() {
        if(IsDisposed)return;
        play.Enabled=nickname.Enabled=ram.Enabled=join.Enabled=!starting && !updating;
        update.Enabled=!starting && !updating && !checking;
    }
    async Task CheckForUpdates() {
        if(checking || updating || starting || IsDisposed)return;
        checking=true; RefreshButtons();
        update.Text="Проверяем…";
        if(availableUpdate==null) {updateTitle.Text="Проверяем обновления…"; updateDetail.Text="Можно играть, пока идёт проверка";}
        try {
            var plan=await Task.Run(checkUpdate);
            if(IsDisposed)return;
            availableUpdate=plan;
            updateTitle.Text=plan==null?"Установлена актуальная версия":"Доступна версия "+plan.manifest.version;
            updateTitle.ForeColor=plan==null?Color.White:accent;
            updateDetail.Text=plan==null?"Новые версии появятся здесь автоматически":"Нажми «Обновить» — клиент перезапустится";
            update.BackColor=plan==null?Color.FromArgb(48,60,73):accent;
            update.ForeColor=plan==null?Color.White:Color.FromArgb(38,30,19);
            tips.SetToolTip(update,plan==null?"Проверить ещё раз":plan.manifest.notes);
        } catch(Exception ex) {
            if(IsDisposed)return;
            updateTitle.Text=availableUpdate==null?"Не удалось проверить обновления":"Доступна версия "+availableUpdate.manifest.version;
            updateDetail.Text=availableUpdate==null?"Проверь интернет или попробуй позже":"Повторная проверка не удалась. Можно установить найденную версию.";
            tips.SetToolTip(update,ex.Message);
        } finally {
            checking=false;
            if(!IsDisposed) {update.Text=availableUpdate==null?"Проверить ещё раз":"Обновить до "+availableUpdate.manifest.version; RefreshButtons();}
        }
    }
    async Task UpdateClient() {
        if(updating || starting || checking || IsDisposed)return;
        if(Program.EngineRunning()) {MessageBox.Show(this,"Сначала закрой Minecraft и его загрузчик.","Обновление");return;}
        var plan=availableUpdate;
        if(plan==null) {await CheckForUpdates();return;}
        updating=true; RefreshButtons(); update.Text="Устанавливаем…";
        status.Text="Скачиваем обновление. Лаунчер перезапустится автоматически.";
        try {
            var progress=new Progress<string>(text=>{if(!IsDisposed && updating)status.Text=text;});
            await Task.Run(()=>Updates.Stage(plan,text=>((IProgress<string>)progress).Report(text)));
            if(Regex.IsMatch(nickname.Text.Trim(),"^[A-Za-z0-9_]{3,16}$"))
                Program.Write(Path.Combine(Program.Root,"settings.ini"),"Nickname="+nickname.Text.Trim()+"\nMemoryGB="+ram.Value+"\nJoinServer="+join.Checked+"\n");
            Updates.StartHelper(plan);
            updating=false; Close();
        } catch(Exception ex) {
            status.Text="Обновление не установлено. Текущая версия остаётся доступна.";
            MessageBox.Show(this,ex.Message,"Обновление",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        } finally {
            updating=false;
            if(!IsDisposed) {update.Text="Обновить до "+plan.manifest.version; RefreshButtons();}
        }
    }
    async Task StartGame() {
        if(starting || updating || IsDisposed)return;
        try {
            if(Program.EngineRunning()) {MessageBox.Show(this,"Игра или её загрузчик уже запущены. Закрой их перед повторным запуском.","Сервер Андрея");return;}
            string nick=nickname.Text.Trim(); bool connect=join.Checked;
            Program.Prepare(nick,ram.Value,connect);
            starting=true; RefreshButtons(); play.Text="ПОДГОТОВКА…";
            status.Text="Готовим игру: настройки, клавиши и проверка файлов…";
            await Task.Run(ensureMods);
            using(var process=launchGame(nick,connect)) {
                if(process==null)throw new Exception("Загрузчик Minecraft не запустился.");
            }
            // The child process runs independently. Disposing its handle does not stop the game.
            starting=false; Close();
        } catch(Exception ex) {
            if(IsDisposed)return;
            starting=false; RefreshButtons(); play.Text="ИГРАТЬ";
            status.Text="Не удалось запустить игру. Можно попробовать ещё раз.";
            MessageBox.Show(this,ex.Message,"Не удалось запустить",MessageBoxButtons.OK,MessageBoxIcon.Warning);
        }
    }
}
