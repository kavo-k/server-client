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
    public const string Server = "kavo-123.millida.host";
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
            "ShowConsole=false\nShowConsoleOnError=true\nAutoCloseConsole=true\nCloseAfterLaunch=true\n"+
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
        SkinChoice.Apply(nick);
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
            if(args.Length > 0 && args[0] == "--smoke-test") { if(EngineRunning()) throw new Exception("Test client already running"); Prepare("FreaklandTest", Math.Min(8,Math.Max(4,TotalRam()-3)), false); EnsureSkinMod(); Launch("FreaklandTest", false); return 0; }
            if(args.Length > 1 && args[0] == "--render") {
                using(var f = new LauncherForm()) { f.Show(); Application.DoEvents(); using(var bmp = new Bitmap(f.Width,f.Height)) { f.DrawToBitmap(bmp, new Rectangle(Point.Empty,f.Size)); bmp.Save(args[1]); } } return 0;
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

static class SkinChoice {
    static JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength=2*1024*1024 };
    public static string PathOfChoice { get { return Path.Combine(Program.Root,"launcher-skin.json"); } }
    public static Dictionary<string,object> Read(string path) {
        if(!File.Exists(path)) return new Dictionary<string,object>();
        if(new FileInfo(path).Length>2*1024*1024) throw new Exception("Слишком большой файл настроек скина.");
        return json.Deserialize<Dictionary<string,object>>(File.ReadAllText(path)) ?? new Dictionary<string,object>();
    }
    static Dictionary<string,object> Child(Dictionary<string,object> parent,string key) {
        object value; Dictionary<string,object> result=null;
        if(parent.TryGetValue(key,out value)) result=value as Dictionary<string,object>;
        if(result==null) { result=new Dictionary<string,object>(); parent[key]=result; }
        return result;
    }
    public static string SelectedModel() { var c=Read(PathOfChoice); return c.ContainsKey("model") ? Convert.ToString(c["model"]) : "classic"; }
    public static string Description() { var c=Read(PathOfChoice); return c.ContainsKey("name") ? Convert.ToString(c["name"]) : "Скин ещё не выбран"; }
    public static string SelectedFile() {
        var c=Read(PathOfChoice); if(!c.ContainsKey("id"))return null;
        string id=Convert.ToString(c["id"]); if(!Regex.IsMatch(id,"^sha256-[a-f0-9]{64}$"))return null;
        return Path.Combine(Program.Instance,"minecraft","quickskin","uploads","skins",id+".png");
    }
    public static void Select(string file,string model) {
        if(new FileInfo(file).Length>1024*1024) throw new Exception("Выберите PNG размером до 1 МБ.");
        byte[] bytes=File.ReadAllBytes(file);
        if(bytes.Length<24 || bytes[0]!=137 || bytes[1]!=80 || bytes[2]!=78 || bytes[3]!=71 || bytes[4]!=13 || bytes[5]!=10 || bytes[6]!=26 || bytes[7]!=10)
            throw new Exception("Нужен PNG-файл с развёрткой скина Minecraft.");
        long width=((long)bytes[16]<<24)|((long)bytes[17]<<16)|((long)bytes[18]<<8)|bytes[19];
        long height=((long)bytes[20]<<24)|((long)bytes[21]<<16)|((long)bytes[22]<<8)|bytes[23];
        if(width!=64 || (height!=64 && height!=32)) throw new Exception("Нужен скин 64×64 или 64×32 пикселя. Обычная фотография не подходит.");
        using(var stream=new MemoryStream(bytes)) using(var image=Image.FromStream(stream,true,true)) {
            if(image.Width!=64 || (image.Height!=32 && image.Height!=64))throw new Exception("Некорректный PNG.");
        }
        string id; using(var hash=SHA256.Create()) id="sha256-"+BitConverter.ToString(hash.ComputeHash(bytes)).Replace("-","").ToLowerInvariant();
        string dest=Path.Combine(Program.Instance,"minecraft","quickskin","uploads","skins",id+".png");
        Directory.CreateDirectory(Path.GetDirectoryName(dest)); File.WriteAllBytes(dest,bytes);
        Program.Write(PathOfChoice,json.Serialize(new {id=id,name=Path.GetFileName(file),model=model}));
    }
    public static void ChangeModel(string model) { var c=Read(PathOfChoice); if(!c.ContainsKey("id"))return; c["model"]=model; Program.Write(PathOfChoice,json.Serialize(c)); }
    public static void Reset() { Program.Write(PathOfChoice,"{\"reset\":true,\"name\":\"Стандартный скин\"}"); }
    public static void Apply(string nickname) {
        if(!File.Exists(PathOfChoice))return;
        var c=Read(PathOfChoice); string id=c.ContainsKey("id")?Convert.ToString(c["id"]):"";
        if(id!="" && (!Regex.IsMatch(id,"^sha256-[a-f0-9]{64}$") || !File.Exists(SelectedFile())))throw new Exception("Файл выбранного скина потерян. Выберите PNG заново.");
        string cfgDir=Path.Combine(Program.Instance,"minecraft","config");
        string path=Path.Combine(cfgDir,"quickskin-client.json"); var cfg=Read(path);
        cfg["activeSkinHash"]=id; cfg["activeCpmModelHash"]="";
        cfg["enablePlayerOwnSkinSystem"]=false;
        string model=c.ContainsKey("model")?Convert.ToString(c["model"]):"classic";
        if(model!="classic" && model!="slim")model="classic";
        cfg["activeModelType"]=model;
        var accounts=Child(cfg,"accountSkins"); accounts["migrated"]=true;
        var skins=Child(accounts,"skins"); string key=Guid.ParseExact(Program.Uuid(nickname),"N").ToString("D")+":"+nickname;
        if(id=="")skins.Remove(key);else skins[key]=id;
        Program.Write(path,json.Serialize(cfg));
        if(id!="") {
            string prefs=Path.Combine(cfgDir,"skin-preferences.json"); var data=Read(prefs);
            Child(Child(data,"preferences"),id)["modelType"]=model;
            Program.Write(prefs,json.Serialize(data));
        }
    }
}

sealed class LauncherForm : Form {
    TextBox nickname; TrackBar ram; Label amount, hint, status; CheckBox join; Button play, update; bool updating;
    int total = Program.TotalRam(); Process launched; Label skinName; PictureBox skinPreview; ComboBox model;
    readonly Color muted=Color.FromArgb(159,175,192), accent=Color.FromArgb(126,230,165);
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    Label LabelAt(string text,int x,int y,int w,int h,float size,Color color,FontStyle style) {
        var l = new Label {Text=text,Location=new Point(x,y),Size=new Size(w,h),ForeColor=color,Font=new Font("Segoe UI",size,style)}; Controls.Add(l); return l;
    }
    Button ButtonAt(string text,int x,int y,int w,int h) {
        var b=new Button {Text=text,Location=new Point(x,y),Size=new Size(w,h),FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(35,46,59),ForeColor=Color.White,Cursor=Cursors.Hand};
        b.FlatAppearance.BorderSize=0; Controls.Add(b); return b;
    }
    public LauncherForm() {
        Text="Freakland • Сервер Андрея"; ClientSize=new Size(620,813); StartPosition=FormStartPosition.CenterScreen;
        BackColor=Color.FromArgb(17,24,33); ForeColor=Color.White; Font=new Font("Segoe UI",10);
        FormBorderStyle=FormBorderStyle.FixedSingle; MaximizeBox=false; AutoScaleMode=AutoScaleMode.Dpi;
        string icon=Path.Combine(Program.Root,"assets","cat.ico"); if(File.Exists(icon)) Icon=new Icon(icon);
        string cat=Path.Combine(Program.Root,"assets","cat.jpg");
        if(File.Exists(cat)) {
            var photo=new PictureBox {Location=new Point(486,22),Size=new Size(98,98),SizeMode=PictureBoxSizeMode.Zoom,Image=Image.FromFile(cat)};
            Controls.Add(photo); FormClosed+=delegate {photo.Image.Dispose();};
        }
        LabelAt("СЕРВЕР АНДРЕЯ",32,26,445,25,10,accent,FontStyle.Bold);
        LabelAt("Собираемся играть.",30,63,445,50,25,Color.White,FontStyle.Bold);
        LabelAt("Create 5.0.1  ·  Minecraft 1.21.1  ·  NeoForge 21.1.244",33,119,550,26,10,muted,FontStyle.Regular);
        LabelAt("ТВОЙ НИК",33,169,500,22,9,muted,FontStyle.Bold);
        nickname=new TextBox {Location=new Point(34,198),Size=new Size(550,34),Font=new Font("Segoe UI",15),BackColor=Color.FromArgb(31,42,55),ForeColor=Color.White,BorderStyle=BorderStyle.FixedSingle,MaxLength=16}; Controls.Add(nickname);
        LabelAt("ПАМЯТЬ ДЛЯ ИГРЫ",33,257,360,24,9,muted,FontStyle.Bold);
        amount=LabelAt("",465,249,118,38,20,accent,FontStyle.Bold); amount.TextAlign=ContentAlignment.MiddleRight;
        ram=new TrackBar {Location=new Point(28,291),Size=new Size(565,45),Minimum=4,Maximum=Math.Min(24,Math.Max(4,total-3)),TickFrequency=2,LargeChange=2};
        ram.Value=Math.Min(ram.Maximum,total>=16?8:total>=12?6:4); Controls.Add(ram);
        hint=LabelAt("",34,339,550,42,9,muted,FontStyle.Regular);
        LabelAt("ТВОЙ СКИН",34,386,450,23,9,muted,FontStyle.Bold);
        skinPreview=new PictureBox {Location=new Point(34,417),Size=new Size(64,64),BackColor=Color.FromArgb(31,42,55),SizeMode=PictureBoxSizeMode.StretchImage}; Controls.Add(skinPreview);
        skinName=LabelAt("",112,414,470,24,10,Color.White,FontStyle.Regular);
        var choose=ButtonAt("Выбрать PNG",112,447,143,34);
        model=new ComboBox {Location=new Point(266,451),Size=new Size(194,30),DropDownStyle=ComboBoxStyle.DropDownList,ForeColor=Color.Black,BackColor=Color.White}; model.Items.AddRange(new object[]{"Steve · обычные руки","Alex · тонкие руки"}); model.SelectedIndex=SkinChoice.SelectedModel()=="slim"?1:0; Controls.Add(model);
        model.DrawMode=DrawMode.OwnerDrawFixed; model.ItemHeight=22;
        model.DrawItem+=delegate(object sender,DrawItemEventArgs e) {
            e.DrawBackground(); int index=e.Index>=0?e.Index:model.SelectedIndex;
            if(index>=0)using(var brush=new SolidBrush((e.State&DrawItemState.Selected)!=0?SystemColors.HighlightText:Color.Black))
                e.Graphics.DrawString(Convert.ToString(model.Items[index]),model.Font,brush,e.Bounds.X+3,e.Bounds.Y+2);
            e.DrawFocusRectangle();
        };
        var reset=ButtonAt("Сбросить",470,447,114,34);
        choose.Click+=delegate { if(Program.EngineRunning()){MessageBox.Show(this,"Сначала закрой Minecraft. В игре скин можно менять через меню Quick Skin.");return;} using(var dialog=new OpenFileDialog {Filter="Скин Minecraft (*.png)|*.png",Title="Выбрать скин 64×64 или 64×32"}) {if(dialog.ShowDialog(this)==DialogResult.OK){try{SkinChoice.Select(dialog.FileName,model.SelectedIndex==1?"slim":"classic");RefreshSkin();}catch(Exception ex){MessageBox.Show(this,ex.Message,"Скин");}}} };
        reset.Click+=delegate { if(Program.EngineRunning()){MessageBox.Show(this,"Сначала закрой Minecraft.");return;} SkinChoice.Reset(); RefreshSkin(); };
        model.SelectedIndexChanged+=delegate {try {SkinChoice.ChangeModel(model.SelectedIndex==1?"slim":"classic");}catch(Exception ex){MessageBox.Show(this,ex.Message,"Скин");}};
        RefreshSkin();
        LabelAt("Друзья увидят скин после установки Quick Skin на сервер.",34,493,550,24,9,muted,FontStyle.Regular);
        join=new CheckBox {Text="Сразу подключаться к серверу друзей",Location=new Point(34,531),Size=new Size(550,26),Checked=true}; Controls.Add(join);
        play=ButtonAt("ИГРАТЬ",34,577,550,54); play.BackColor=accent; play.ForeColor=Color.FromArgb(15,38,27); play.Font=new Font("Segoe UI",14,FontStyle.Bold);
        LabelAt("После установки защиты на сервер: /register и /login в игре.",34,643,550,24,9,muted,FontStyle.Regular);
        status=LabelAt("Java 21 уже внутри · ник, память и скин сохраняются",34,672,550,24,8,muted,FontStyle.Regular);
        var files=ButtonAt("Папка игры",34,714,125,26); files.Font=new Font("Segoe UI",8); files.Click += delegate { OpenDirectory(Path.Combine(Program.Instance,"minecraft")); };
        var logs=ButtonAt("Журнал запуска",170,714,140,26); logs.Font=new Font("Segoe UI",8); logs.Click += delegate { OpenDirectory(Path.Combine(Program.Engine,"logs")); };
        LabelAt(Program.Server,330,718,254,24,9,muted,FontStyle.Regular).TextAlign=ContentAlignment.TopRight;
        update=ButtonAt("Обновить клиент",34,760,240,34); update.Click+=delegate {UpdateClient();};
        LabelAt("Версия клиента "+Updates.CurrentVersion(),290,768,294,24,9,muted,FontStyle.Regular).TextAlign=ContentAlignment.TopRight;
        FormClosing+=delegate(object sender,FormClosingEventArgs e) {if(updating)e.Cancel=true;};
        string settings=Path.Combine(Program.Root,"settings.ini");
        if(File.Exists(settings)) {
            foreach(var line in File.ReadAllLines(settings)) {
                if(line.StartsWith("Nickname=")) nickname.Text=line.Substring(9);
                int v; if(line.StartsWith("MemoryGB=") && int.TryParse(line.Substring(9),out v)) ram.Value=Math.Max(ram.Minimum,Math.Min(ram.Maximum,v));
                if(line.StartsWith("JoinServer=")) join.Checked=line.Substring(11)!="False";
            }
        }
        ram.ValueChanged+=delegate { UpdateRam(); }; UpdateRam();
        play.Click+=delegate { StartGame(); };
        AcceptButton=play;
        timer.Interval=1500; timer.Tick+=delegate {
            if(launched==null) return;
            if(!launched.HasExited || Program.EngineRunning()) return;
            play.Enabled=true; nickname.Enabled=true; ram.Enabled=true; join.Enabled=true;
            play.Text="ИГРАТЬ"; status.Text="Запуск завершён. Если игра не открылась — посмотри журнал запуска.";
            launched.Dispose(); launched=null; timer.Stop();
        };
        FormClosed+=delegate { timer.Dispose(); if(launched!=null) launched.Dispose(); if(skinPreview.Image!=null)skinPreview.Image.Dispose(); };
    }
    void RefreshSkin() {
        skinName.Text=SkinChoice.Description(); var old=skinPreview.Image; skinPreview.Image=null; if(old!=null)old.Dispose();
        string file=SkinChoice.SelectedFile(); if(file==null || !File.Exists(file))return;
        using(var img=Image.FromFile(file)) {
            var face=new Bitmap(64,64); using(var g=Graphics.FromImage(face)) {
                g.InterpolationMode=System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode=System.Drawing.Drawing2D.PixelOffsetMode.Half;
                g.DrawImage(img,new Rectangle(0,0,64,64),new Rectangle(8,8,8,8),GraphicsUnit.Pixel);
                g.DrawImage(img,new Rectangle(0,0,64,64),new Rectangle(40,8,8,8),GraphicsUnit.Pixel);
            } skinPreview.Image=face;
        }
    }
    void OpenDirectory(string path) { try { Directory.CreateDirectory(path); Process.Start(new ProcessStartInfo("explorer.exe","\""+path+"\""){UseShellExecute=true}); } catch(Exception ex){ MessageBox.Show(this,ex.Message,"Папка"); } }
    void UpdateRam() { amount.Text=ram.Value+" ГБ"; hint.Text="На компьютере: "+total+" ГБ. Windows и другим программам останется около "+(total-ram.Value)+" ГБ.\n"+(total<12?"Для этой сборки на 8 ГБ общей памяти возможны тормоза.":"Обычно начните с 6–8 ГБ; больше памяти не всегда ускоряет игру."); }
    async void UpdateClient() {
        if(updating || !play.Enabled || Program.EngineRunning()){MessageBox.Show(this,"Сначала закрой Minecraft и его загрузчик.","Обновление");return;}
        updating=true; timer.Stop();
        foreach(Control c in Controls)c.Enabled=false;
        status.Text="Проверяю новую версию на GitHub…";
        try {
            var plan=await Task.Run((Func<UpdatePlan>)Updates.Check);
            if(plan==null){status.Text="Установлена последняя опубликованная версия.";return;}
            if(MessageBox.Show(this,"Новая версия: "+plan.manifest.version+"\n\n"+plan.manifest.notes+"\n\nСкачать и установить? Лаунчер перезапустится.","Обновить клиент",MessageBoxButtons.YesNo,MessageBoxIcon.Information)!=DialogResult.Yes){status.Text="Обновление отложено.";return;}
            var progress=new Progress<string>(text=>{if(!IsDisposed)status.Text=text;});
            await Task.Run(()=>Updates.Stage(plan,text=>((IProgress<string>)progress).Report(text)));
            if(Regex.IsMatch(nickname.Text.Trim(),"^[A-Za-z0-9_]{3,16}$"))Program.Write(Path.Combine(Program.Root,"settings.ini"),"Nickname="+nickname.Text.Trim()+"\nMemoryGB="+ram.Value+"\nJoinServer="+join.Checked+"\n");
            Updates.StartHelper(plan); updating=false; Close();
        } catch(Exception ex){status.Text="Обновление не завершено. Можно повторить.";MessageBox.Show(this,ex.Message,"Обновление",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
        finally {updating=false;if(!IsDisposed)foreach(Control c in Controls)c.Enabled=true;}
    }
    async void StartGame() {
        try {
            if(updating)return;
            if(Program.EngineRunning()) { MessageBox.Show(this,"Игра или её загрузчик уже запущены. Закройте их перед повторным запуском.","Freakland"); return; }
            Program.Prepare(nickname.Text.Trim(),ram.Value,join.Checked);
            play.Enabled=false; nickname.Enabled=false; ram.Enabled=false; join.Enabled=false;
            play.Text="ПОДГОТОВКА…"; status.Text="Проверяю мод скинов. При первом запуске он скачается с Modrinth (6 МБ).";
            await Task.Run((Action)Program.EnsureSkinMod);
            if(IsDisposed)return;
            launched=Program.Launch(nickname.Text.Trim(),join.Checked);
            play.Enabled=false; nickname.Enabled=false; ram.Enabled=false; join.Enabled=false;
            play.Text="ИГРА ЗАПУСКАЕТСЯ…"; status.Text="Загрузка модов может занять несколько минут. Дождись окна Minecraft."; timer.Start();
        } catch(Exception ex) { if(IsDisposed)return; play.Enabled=true; nickname.Enabled=true; ram.Enabled=true; join.Enabled=true; play.Text="ИГРАТЬ"; status.Text="Не удалось завершить запуск. Можно попробовать ещё раз."; MessageBox.Show(this,ex.Message,"Не удалось запустить",MessageBoxButtons.OK,MessageBoxIcon.Warning); }
    }
}
