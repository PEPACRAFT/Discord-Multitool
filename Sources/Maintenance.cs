using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Net.Http;
using System.Threading.Tasks;
using System.Reflection;
using System.Security.Cryptography;
using Color=System.ConsoleColor;
[assembly:AssemblyVersion("2.13.0.0")]
partial class Scout{
    static readonly Version currentVersion=typeof(Scout).Assembly.GetName().Version;
    static readonly string cacheDir=Path.Combine(appDir,"Sorties","Cache"),updates=Path.Combine(appDir,"Mises-a-jour");
    string[] cleanup=new string[0];
    byte[] release;
    string updateNote="";
    string[] CacheFiles(){
        foreach(string dir in new[]{Path.GetDirectoryName(cacheDir),cacheDir})
            if(!Directory.Exists(dir)||(File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return new string[0];
        return Directory.GetFiles(cacheDir,"*",SearchOption.TopDirectoryOnly).Where(file=>
            (file.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase)||file.EndsWith(".part",StringComparison.OrdinalIgnoreCase))&&
            (File.GetAttributes(file)&FileAttributes.ReparsePoint)==0).ToArray();
    }
    void SystemPage(){
        if(tool==25){
            cleanup=CacheFiles();
            preview.AddRange(cleanup.Select(f=>Path.GetFileName(f)+"   "+new FileInfo(f).Length+" B"));
        }
        if(tool==26){
            preview.Add(Brand+"   /   Discord Multitool   v"+currentVersion);
            preview.Add(L("Application indépendante, sans affiliation à Discord.","Independent application, not affiliated with Discord."));
            preview.Add("C# • .NET Framework • Python • discord.py 2.7.1");
            preview.Add("Voix / Voice : PyNaCl, davey");
            preview.Add("WordNet • Lexique 3.83 • Font Awesome");
            preview.Add(L("Sources et licences : dossier Licences","Sources and licenses: Licences folder"));
            preview.Add(L("Module bot : Sources/bot_bridge.py","Bot module: Sources/bot_bridge.py"));
        }
        if(tool==27){
            preview.Add(L("Version installée : ","Installed version: ")+currentVersion);
            preview.Add("Mises-a-jour/latest.0405");
            preview.Add(File.Exists(Path.Combine(updates,"source.txt"))?L("Source HTTPS configurée","HTTPS source configured"):L("Source locale · aucun serveur configuré","Local source · no server configured"));
            if(updateNote!="")preview.Add(updateNote);
        }
    }
    void SystemKey(int n){
        if(tool==25&&n==0&&cleanup.Length>0)ConfigureAction("clean");
        if(tool==27){
            if(n==0){op="update";release=null;pending=Task.Run(()=>CheckUpdate());}
            if(n==1&&release!=null)ConfigureAction("install");
            if(n==2){
                string flag=Path.Combine(updates,"auto.on");
                Directory.CreateDirectory(updates);
                if(File.Exists(flag))File.Delete(flag);else File.WriteAllText(flag,"enabled");
            }
        }
    }
    void DrawSystem(){
        if(tool==25){
            Center(Color.White,"Sorties / Cache   ·   *.tmp, *.part");
            Center(Color.Yellow,cleanup.Length==0?L("Cache vide","Cache empty"):L("[1] Nettoyer · ","[1] Clean · ")+cleanup.Length);
        }
        if(tool==27){
            Line(Color.Cyan,L("[1] Vérifier les mises à jour","[1] Check for updates"));
            if(release!=null)Line(Color.Yellow,L("[2] Installer la version vérifiée","[2] Install verified release"));
            Line(Color.White,L("[3] Installation auto au démarrage : ","[3] Auto-install at startup: ")+(File.Exists(Path.Combine(updates,"auto.on"))?"ON":"OFF"));
        }
        Gap();PageLines(preview);
    }
    void RunSystem(){
        preview.Clear();
        if(op=="clean"){
            var targets=CacheFiles().Intersect(cleanup).ToArray();
            foreach(var path in targets)File.Delete(path);
            preview.Add(L("Fichiers supprimés : ","Deleted files: ")+targets.Length);
            SystemPage();
        }else if(op=="install"){
            try{InstallRelease(release);preview.Add(updateNote);}
            catch(Exception e){preview.Add(Clean(e.Message));}
        }
    }
    class Package{public Version version;public byte[] exe,bot;}
    static Package VerifyPackage(byte[] bytes){
        if(bytes==null||bytes.Length<400||bytes.Length>16000000)throw new InvalidDataException();
        using(var pub=new RSACryptoServiceProvider(new CspParameters(24)))
        using(var key=new StreamReader(typeof(Scout).Assembly.GetManifestResourceStream("release.public"))){
            pub.PersistKeyInCsp=false;pub.FromXmlString(key.ReadToEnd());
            if(!pub.VerifyData(bytes.Skip(384).ToArray(),"SHA256",bytes.Take(384).ToArray()))throw new InvalidDataException("Signature");
        }
        using(var r=new BinaryReader(new MemoryStream(bytes))){
            r.BaseStream.Position=384;
            var p=new Package{version=new Version(r.ReadString())};
            int n=r.ReadInt32();
            if(n<=0||n>bytes.Length)throw new InvalidDataException();
            p.exe=r.ReadBytes(n);p.bot=r.ReadBytes(bytes.Length);
            if(p.bot.Length==0||p.exe.Length!=n)throw new InvalidDataException();
            return p;
        }
    }
    Reply CheckUpdate(){
        try{
            byte[] data;
            string source=Path.Combine(updates,"source.txt"),local=Path.Combine(updates,"latest.0405");
            if(File.Exists(source)){
                var uri=new Uri(File.ReadAllText(source).Trim());
                if(uri.Scheme!=Uri.UriSchemeHttps || uri.UserInfo!="")throw new InvalidDataException();
                using(var c=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){Timeout=TimeSpan.FromSeconds(15),MaxResponseContentBufferSize=16000000})
                    data=c.GetByteArrayAsync(uri).GetAwaiter().GetResult();
            }else{
                if(!File.Exists(local))return new Reply{ok=true,lines=new[]{L("Aucun paquet local disponible.","No local release available.")}};
                if(new FileInfo(local).Length>16000000)throw new InvalidDataException();
                data=File.ReadAllBytes(local);
            }
            var p=VerifyPackage(data);
            if(p.version<=currentVersion)return new Reply{ok=true,lines=new[]{L("Déjà à jour.","Already up to date.")}};
            release=data;
            return new Reply{ok=true,lines=new[]{L("Version signée disponible : ","Signed release available: ")+p.version}};
        }catch(Exception){return new Reply{ok=false,lines=new[]{L("Source indisponible ou signature invalide.","Source unavailable or signature invalid.")}};}
    }
    void InstallRelease(byte[] bytes){
        var p=VerifyPackage(bytes);
        if(p.version<=currentVersion)throw new InvalidDataException();
        string dir=Path.Combine(updates,Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        string file=Path.Combine(appDir,"Pseudo.exe"),bot=Path.Combine(appDir,"Sources","bot_bridge.py");
        string tmp=Path.Combine(dir,"new.tmp"),tmpBot=Path.Combine(dir,"bot.tmp"),old=Path.Combine(dir,"previous.bak"),oldBot=Path.Combine(dir,"bot.bak");
        File.WriteAllBytes(tmp,p.exe);File.WriteAllBytes(tmpBot,p.bot);
        if(AssemblyName.GetAssemblyName(tmp).Version!=p.version)throw new InvalidDataException();
        File.Move(file,old);
        try{
            File.Replace(tmpBot,bot,oldBot);
            try{File.Move(tmp,file);}catch{File.Replace(oldBot,bot,null);throw;}
        }catch{File.Move(old,file);throw;}
        release=null;updateNote=L("Installation terminée. Relance le programme.","Installed. Restart the application.");
    }
    void AutoUpdate(){
        if(!File.Exists(Path.Combine(updates,"auto.on")))return;
        try{
            var result=CheckUpdate();updateNote=result.lines[0];
            if(release!=null)InstallRelease(release);
        }catch(Exception e){updateNote=Clean(e.Message);}
    }
}


