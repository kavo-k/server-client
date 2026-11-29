using System;
using System.IO;
using System.Net;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

public sealed class UpdateFile { public string path; public string url; public string sha256; public long size; }
public sealed class UpdateDelete { public string path; public string sha256; }
public sealed class UpdateManifest { public int format; public string version; public string notes; public UpdateFile[] files; public UpdateDelete[] delete; }
public sealed class UpdateEnvelope { public string payload; public string signature; }
public sealed class UpdateBackup { public string path; public bool existed; }
public sealed class UpdatePlan { public UpdateManifest manifest; public string envelope; public string stage; }

public static class Updates {
    public const string BuiltVersion="3.3.0";
    public const string Channel="https://raw.githubusercontent.com/kavo-k/server-client/main/latest.json";
    const string PublicKey="<RSAKeyValue><Modulus>s+x4TEM0IMJhhtTRViXY0P4SULdX4K4cxxfDJ3JeCLBXQEn2siuJEEVsOffnUzOybYfnlEy3OkxVsjCu79MkYsudURbKpl0DUUdJV2T8NcxsTNQqR/kvtuJ2FfIJ8q1B+nrw2+ptRFiM8awAUmsnS2uVT+z8UK1dpmWdt2KEZaRJgT3GKgkQXovd+bokixpgVFTp2HbFyKJetTiwFazM6/kIBkaliujmAXEa4o6hEeUZDqrTKjCmc/gZ4aWyZdrwD8xqv7WxvhHtuYD37PqRoIvtotJmwVtU2UL76ZULoxsZOKZrhICOTD5p9b4Y9qRl3mt5FnA47ILu9EQzP69texbEQRJeTcDt2CY1O4iCurVEFrYcwWytf1a2rWWD3jTF/TlPVkRSyblKubJcwJg1kMgukwAM1k8VZFvWDXDzJy1n8DVaRvZpOM/OfwSfL8vaJcixm8BY1KgRiWDN4evzePIxLiHkgwdqjsBvgrp8x9Ooqat445NseXuGrZrGz9hp</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
    static readonly JavaScriptSerializer Json=new JavaScriptSerializer {MaxJsonLength=4*1024*1024};
    static readonly string Game="engine/instances/Freakland/minecraft/";
    public static string Hash(string path) { using(var s=File.OpenRead(path)) using(var h=SHA256.Create()) return BitConverter.ToString(h.ComputeHash(s)).Replace("-","").ToLowerInvariant(); }
    public static string SafePath(string root,string relative) {
        if(string.IsNullOrEmpty(relative) || relative.Length>210 || relative.Contains("\\") || relative.Contains(":") || relative.StartsWith("/") || relative.Any(c=>char.IsControl(c))) throw new Exception("Недопустимый путь обновления.");
        foreach(string part in relative.Split('/')) if(part=="" || part=="." || part==".." || part.EndsWith(".") || part.EndsWith(" ") || part.IndexOfAny(Path.GetInvalidFileNameChars())>=0 || Regex.IsMatch(part,@"^(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|$)",RegexOptions.IgnoreCase)) throw new Exception("Недопустимое имя файла обновления.");
        string result=Path.GetFullPath(Path.Combine(root,relative.Replace('/',Path.DirectorySeparatorChar)));
        string boundary=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar)+Path.DirectorySeparatorChar;
        if(!result.StartsWith(boundary,StringComparison.OrdinalIgnoreCase)) throw new Exception("Путь вне папки клиента.");
        for(string p=result;p!=null;p=Path.GetDirectoryName(p)) {
            if((File.Exists(p)||Directory.Exists(p)) && (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0) throw new Exception("Обновление через ссылки на папки запрещено.");
        }
        return result;
    }
    public static bool Managed(string path) {
        if(path=="Freakland.exe" || path=="ПРОЧИТАЙ.txt" || path=="engine/instances/Freakland/mmc-pack.json") return true;
        if(path=="assets/cat.ico" || path=="assets/cat.jpg" || path=="source/Launcher.cs" || path=="source/Updates.cs" || path=="source/build.cmd") return true;
        if(path.StartsWith(Game+"mods/",StringComparison.Ordinal) && path.EndsWith(".jar",StringComparison.OrdinalIgnoreCase) && path.Substring((Game+"mods/").Length).IndexOf('/')<0) return true;
        if(path.StartsWith(Game+"kubejs/",StringComparison.Ordinal)) return true;
        // Config files require explicit opt-in here; personal skin/account settings are never managed.
        return false;
    }
    public static UpdateManifest Verify(string envelope) {
        var e=Json.Deserialize<UpdateEnvelope>(envelope);
        if(e==null || e.payload==null || e.signature==null) throw new Exception("Повреждён список обновления.");
        byte[] data=Convert.FromBase64String(e.payload);
        using(var rsa=new RSACryptoServiceProvider()) {rsa.PersistKeyInCsp=false; rsa.FromXmlString(PublicKey); if(!rsa.VerifyData(data,CryptoConfig.MapNameToOID("SHA256"),Convert.FromBase64String(e.signature))) throw new Exception("Подпись обновления не прошла проверку.");}
        var m=Json.Deserialize<UpdateManifest>(Encoding.UTF8.GetString(data));
        Version v;
        if(m==null || m.format!=1 || !Version.TryParse(m.version,out v) || m.files==null || m.files.Length>2000 || m.delete==null || m.delete.Length>2000) throw new Exception("Неизвестный формат обновления.");
        var paths=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long total=0;
        foreach(var f in m.files) {
            if(f==null || !Managed(f.path) || !paths.Add(f.path) || !Regex.IsMatch(f.sha256??"","^[a-f0-9]{64}$") || f.size<1 || f.size>100*1024*1024) throw new Exception("Некорректный файл обновления.");
            SafePath(Program.Root,f.path); AllowedUrl(f.url); total+=f.size;
        }
        if(total>2L*1024*1024*1024) throw new Exception("Слишком большое обновление.");
        foreach(var d in m.delete) {
            if(d==null || !Managed(d.path) || !d.path.StartsWith(Game+"mods/",StringComparison.Ordinal) || !paths.Add(d.path) || !Regex.IsMatch(d.sha256??"","^[a-f0-9]{64}$")) throw new Exception("Недопустимое удаление в обновлении.");
            SafePath(Program.Root,d.path);
        }
        return m;
    }
    static Uri AllowedUrl(string url) {
        Uri u;
        if(!Uri.TryCreate(url,UriKind.Absolute,out u) || u.Scheme!="https" || !u.IsDefaultPort || u.UserInfo!="" || u.Fragment!="") throw new Exception("Обновление требует HTTPS.");
        if(!(u.Host=="raw.githubusercontent.com" && u.AbsolutePath.StartsWith("/kavo-k/server-client/",StringComparison.Ordinal)) && !(u.Host=="cdn.modrinth.com" && u.AbsolutePath.StartsWith("/data/",StringComparison.Ordinal))) throw new Exception("Неизвестный источник обновления.");
        return u;
    }
    static void Download(string url,string target,long limit,Action<long> progress) {
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        var req=(HttpWebRequest)WebRequest.Create(AllowedUrl(url)); req.UserAgent="AndreyServer/"+BuiltVersion; req.Timeout=30000; req.ReadWriteTimeout=30000; req.AllowAutoRedirect=false; req.CachePolicy=new System.Net.Cache.RequestCachePolicy(System.Net.Cache.RequestCacheLevel.NoCacheNoStore);
        using(var response=(HttpWebResponse)req.GetResponse()) {
            if(response.StatusCode!=HttpStatusCode.OK || response.ContentLength>limit) throw new Exception("Не удалось получить файл обновления.");
            using(var input=response.GetResponseStream()) using(var output=File.Create(target)) {
                byte[] buffer=new byte[65536]; int n; long read=0;
                while((n=input.Read(buffer,0,buffer.Length))>0) { read+=n; if(read>limit)throw new Exception("Размер скачанного файла больше ожидаемого."); output.Write(buffer,0,n); if(progress!=null)progress(read); }
            }
        }
    }
    public static string CurrentVersion() {
        string path=Path.Combine(Program.Root,"update-state.json");
        if(File.Exists(path)) {var m=Verify(File.ReadAllText(path)); if(new Version(m.version)>new Version(BuiltVersion))return m.version;}
        return BuiltVersion;
    }
    public static UpdatePlan Check() {
        string temp=Path.GetTempFileName();
        try { Download(Channel+"?check="+DateTime.UtcNow.Ticks,temp,4*1024*1024,null); string text=File.ReadAllText(temp); var m=Verify(text); return new Version(m.version)>new Version(CurrentVersion())?new UpdatePlan{manifest=m,envelope=text}:null; }
        catch(WebException ex) { throw new Exception("Не удалось проверить обновления на GitHub. Проверь интернет и повтори. Текущая версия остаётся доступна.\n"+ex.Message,ex); }
        finally { File.Delete(temp); }
    }
    public static void Stage(UpdatePlan plan,Action<string> progress) {
        if(Program.EngineRunning()) throw new Exception("Сначала закрой Minecraft и его загрузчик.");
        plan.manifest=Verify(plan.envelope);
        string stage=SafePath(Program.Root,".updates/"+Guid.NewGuid().ToString("N")); Directory.CreateDirectory(stage); plan.stage=stage;
        File.WriteAllText(Path.Combine(stage,"manifest.json"),plan.envelope,Program.Utf8);
        int count=0;
        foreach(var f in plan.manifest.files) {
            count++;
            string target=SafePath(Program.Root,f.path);
            if(File.Exists(target) && new FileInfo(target).Length==f.size && Hash(target)==f.sha256)continue;
            string dest=SafePath(stage,"files/"+f.path); Directory.CreateDirectory(Path.GetDirectoryName(dest));
            int index=count;
            Download(f.url,dest,f.size,bytes=>progress("Файл "+index+"/"+plan.manifest.files.Length+" · "+(bytes/1048576.0).ToString("0.0")+" МБ"));
            if(new FileInfo(dest).Length!=f.size || Hash(dest)!=f.sha256)throw new Exception("Файл не прошёл проверку: "+f.path);
        }
        foreach(var d in plan.manifest.delete) {string p=SafePath(Program.Root,d.path);if(File.Exists(p)&&Hash(p)!=d.sha256)throw new Exception("Старый мод изменён вручную: "+d.path+". Обновление остановлено, файлы сохранены.");}
    }
    public static void StartHelper(UpdatePlan plan) {
        if(Program.EngineRunning())throw new Exception("Сначала закрой Minecraft.");
        string helper=Path.Combine(plan.stage,"UpdateRunner.exe"); File.Copy(Application.ExecutablePath,helper,true);
        Process.Start(new ProcessStartInfo(helper,"--apply-update \""+Program.Root+"\" "+Process.GetCurrentProcess().Id) {UseShellExecute=false,WorkingDirectory=plan.stage,CreateNoWindow=true});
    }
    static void Replace(string source,string target) {Directory.CreateDirectory(Path.GetDirectoryName(target));string tmp=target+".update-tmp";File.Copy(source,tmp,true);if(File.Exists(target))File.Replace(tmp,target,null);else File.Move(tmp,target);}
    public static void Restore(string stage) {
        var entries=Json.Deserialize<UpdateBackup[]>(File.ReadAllText(Path.Combine(stage,"transaction.json")));
        foreach(var b in entries.Reverse()) {
            if(b.path!="update-state.json" && !Managed(b.path))throw new Exception("Неверная резервная копия.");
            string target=SafePath(Program.Root,b.path);
            if(b.existed)Replace(SafePath(stage,"backup/"+b.path),target);else if(File.Exists(target))File.Delete(target);
        }
        File.WriteAllText(Path.Combine(stage,"restored"),"ok");
    }
    public static void Recover() {
        string updates=SafePath(Program.Root,".updates"); if(!Directory.Exists(updates))return;
        foreach(string stage in Directory.GetDirectories(updates)) {
            if(File.Exists(Path.Combine(stage,"transaction.json")) && !File.Exists(Path.Combine(stage,"complete")) && !File.Exists(Path.Combine(stage,"restored"))) {
                SafePath(Program.Root,".updates/"+Path.GetFileName(stage));
                if(Program.EngineRunning())throw new Exception("Закрой Minecraft для восстановления незавершённого обновления.");
                Restore(stage);
            }
        }
    }
    public static void Apply(string stage) {
        var m=Verify(File.ReadAllText(Path.Combine(stage,"manifest.json")));
        var changes=new List<string>();
        foreach(var f in m.files) {
            string target=SafePath(Program.Root,f.path),source=SafePath(stage,"files/"+f.path);
            if(File.Exists(target)&&new FileInfo(target).Length==f.size&&Hash(target)==f.sha256)continue;
            if(!File.Exists(source)||new FileInfo(source).Length!=f.size||Hash(source)!=f.sha256)throw new Exception("Не прошла проверка перед установкой: "+f.path);
            changes.Add(f.path);
        }
        var deletes=new List<string>();
        foreach(var d in m.delete) {string p=SafePath(Program.Root,d.path);if(File.Exists(p)){if(Hash(p)!=d.sha256)throw new Exception("Мод изменился после скачивания: "+d.path);deletes.Add(d.path);}}
        var backup=new List<UpdateBackup>();
        foreach(string path in changes.Concat(deletes).Concat(new[]{"update-state.json"})) {
            string target=SafePath(Program.Root,path); bool exists=File.Exists(target); backup.Add(new UpdateBackup{path=path,existed=exists});
            if(exists){string dest=SafePath(stage,"backup/"+path);Directory.CreateDirectory(Path.GetDirectoryName(dest));File.Copy(target,dest,true);}
        }
        Program.Write(Path.Combine(stage,"transaction.json"),Json.Serialize(backup));
        try {
            foreach(string path in changes)Replace(SafePath(stage,"files/"+path),SafePath(Program.Root,path));
            foreach(string path in deletes)File.Delete(SafePath(Program.Root,path));
            Replace(Path.Combine(stage,"manifest.json"),Path.Combine(Program.Root,"update-state.json"));
            Program.Write(Path.Combine(stage,"complete"),"ok");
        } catch {Restore(stage);throw;}
    }
    public static int RunHelper(string root,int parent) {
        string stage=AppDomain.CurrentDomain.BaseDirectory.TrimEnd(Path.DirectorySeparatorChar);
        Program.Root=Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
        if(!Regex.IsMatch(Path.GetFileName(stage),"^[a-f0-9]{32}$") || !string.Equals(Path.GetDirectoryName(stage),Path.Combine(Program.Root,".updates"),StringComparison.OrdinalIgnoreCase))throw new Exception("Неверная папка установщика.");
        SafePath(Program.Root,".updates/"+Path.GetFileName(stage));
        try {using(var p=Process.GetProcessById(parent)) {if(!p.WaitForExit(60000))throw new Exception("Лаунчер не закрылся. Повтори обновление.");}}catch(ArgumentException){}
        bool created;
        using(var mutex=new Mutex(true,"Local\\FreaklandMini_"+Program.Uuid(Program.Root),out created)) {
            if(!created)throw new Exception("Лаунчер открыт. Закрой его и повтори обновление.");
            if(Program.EngineRunning())throw new Exception("Игра запущена. Обновление не установлено.");
            try {Apply(stage);}catch(Exception ex){MessageBox.Show("Не удалось установить обновление.\n"+ex.Message,"Сервер Андрея");return 1;}
        }
        Process.Start(new ProcessStartInfo(Path.Combine(Program.Root,"Freakland.exe")){UseShellExecute=false,WorkingDirectory=Program.Root});return 0;
    }
}
