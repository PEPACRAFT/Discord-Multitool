using System;
using System.IO;
using System.Net.Http;
using System.Net;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Web.Script.Serialization;
using System.Threading;
using System.Threading.Tasks;
using Color=System.ConsoleColor;

partial class Scout {
    static readonly string root=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Historique")+Path.DirectorySeparatorChar;
    readonly string history=root+"testes.txt", state=root+"reprise.txt";
    readonly HashSet<string> seen=new HashSet<string>();
    readonly Random rng=new Random();
    DateTime due=DateTime.MinValue;
    double pace=5;
    bool running;
    volatile bool quit;
    string candidate;
    Task<HttpResponseMessage> request;
    readonly string journal=root+"journal.tsv";
    readonly Queue<string> recent=new Queue<string>();
    readonly Dictionary<string,string> details=new Dictionary<string,string>();
    string status="", quota="non communiqué", lastFrame;
    Color statusColor=Color.White;
    DateTime resetAt;
    int limits;
    void Remember(string id){
        if(id.Length!=4 || !seen.Add(id))return;
        if(recent.Count==10)details.Remove(recent.Dequeue());
        recent.Enqueue(id);
    }
    double duration;
    readonly HashSet<string> suggested=new HashSet<string>();
    void Load(){
        if(File.Exists(root+"suggestions-4c.txt"))foreach(var id in File.ReadLines(root+"suggestions-4c.txt"))suggested.Add(id);

        if(File.Exists(history)) foreach(var item in File.ReadLines(history)) {
            Remember(item.Trim().ToLowerInvariant());

        }
        if(File.Exists(journal))foreach(var line in File.ReadLines(journal)){
            var fields=line.Split('\t');
            if(fields.Length==4 && fields[0].Length>=19 && (fields[1]=="LIBRE" || fields[1]=="OCCUPÉ")){
                if(!seen.Contains(fields[2]))Remember(fields[2]);
                if(recent.Contains(fields[2]))details[fields[2]]=fields[0].Substring(11,8)+"  ["+fields[1]+"]";
            }
        }
        if(File.Exists(state)){
            var a=File.ReadAllLines(state);
            long ticks;
            double saved;
            if(a.Length>=2 && long.TryParse(a[0],out ticks) && ticks>=0 && ticks<=DateTime.MaxValue.Ticks &&
                double.TryParse(a[1],NumberStyles.Float,CultureInfo.InvariantCulture,out saved) && saved>0 && saved<=86400){
                due=new DateTime(ticks,DateTimeKind.Utc);pace=saved;
            }else status="Reprise illisible · historique conservé.";
            if(a.Length>2 && a[2].Length==4 && !seen.Contains(a[2])) candidate=a[2];
        }
    }
    string Next(){
        const string chars="abcdefghijklmnopqrstuvwxyz0123456789";
        int total=36*36*36*36, start=rng.Next(total);
        for(int i=0;i<total+100;i++){
            int n=i<100 ? rng.Next(total) : (start+i-100)%total;
            string v="";
            for(int j=0;j<4;j++){v+=chars[n%36];n/=36;}
            if(i<100 && (v.Count(char.IsDigit)!=2 || v.Distinct().Count()!=4)) continue;
            if(!seen.Contains(v)&&!suggested.Contains(v)) return v;
        }
        return null;
    }
    void WaitFor(double seconds){
        duration=seconds; due=DateTime.UtcNow.AddSeconds(seconds);
        File.WriteAllLines(state,new[]{due.Ticks.ToString(),pace.ToString(CultureInfo.InvariantCulture),candidate??""});
    }
    static double Header(HttpResponseMessage r,string key,double fallback){
        IEnumerable<string> values;double d;
        return r.Headers.TryGetValues(key,out values) && double.TryParse(values.FirstOrDefault(),NumberStyles.Float,CultureInfo.InvariantCulture,out d) && d>=0 ? d:fallback;
    }
    static string Clean(string value){
        return new string((value??"").Where(c=>!char.IsControl(c)).Take(300).ToArray());
    }
    static string NetworkError(Exception ex){
        if(ex is OperationCanceledException)return "Délai de réponse dépassé (20 s).";
        var parts=new List<string>();
        for(var e=ex;e!=null;e=e.InnerException){
            var web=e as WebException;
            var socket=e as System.Net.Sockets.SocketException;
            if(socket!=null)parts.Add(socket.SocketErrorCode+" / Windows "+socket.NativeErrorCode);
            else if(web!=null)parts.Add(web.Status.ToString());
            else if(e.InnerException!=null)continue;
            if(e.InnerException==null)parts.Add((web==null && socket==null?e.GetType().Name+" : ":"")+Clean(e.Message));
        }
        return string.Join(" — ",parts);
    }
    static string HttpError(HttpResponseMessage r,string body){
        string result="HTTP "+(int)r.StatusCode+" "+Clean(r.ReasonPhrase);
        try{
            var data=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(body);
            if(data!=null && data.ContainsKey("message"))result+=" — "+Clean(data["message"] as string);
            if(data!=null && data.ContainsKey("code"))result+=" (code "+Clean(Convert.ToString(data["code"]))+")";
        }catch(ArgumentException){}catch(InvalidOperationException){}
        return result;
    }
    void ProcessResponse(HttpResponseMessage r,string body){
        var json=new JavaScriptSerializer();
        double remaining=Header(r,"X-RateLimit-Remaining",-1), reset=Header(r,"X-RateLimit-Reset-After",-1);
        double total=Header(r,"X-RateLimit-Limit",-1);
        quota=remaining<0?"non communiqué":remaining+(total>=0?" / "+total:"")+" restantes (dernière réponse)";
        resetAt=reset>=0?DateTime.UtcNow.AddSeconds(reset):DateTime.MinValue;
        if((int)r.StatusCode==429){
            limits++;
            double delay=Header(r,"Retry-After",0);
            if(r.Headers.RetryAfter!=null && r.Headers.RetryAfter.Date.HasValue)
                delay=Math.Max(delay,(r.Headers.RetryAfter.Date.Value-DateTimeOffset.UtcNow).TotalSeconds);
            try{
                var obj=json.Deserialize<Dictionary<string,object>>(body);
                delay=Math.Max(delay,Convert.ToDouble(obj["retry_after"],CultureInfo.InvariantCulture));
            }catch(Exception){ /* Le serveur peut renvoyer du HTML. */ }
            pace=Math.Min(300,pace*2);
            WaitFor(delay>0?delay+1:Math.Max(60,pace));
            quota="0 restante (HTTP 429)"; resetAt=due; Log(Color.Yellow,"LIMITE","HTTP 429 — Trop de requêtes. Reprise à "+due.ToLocalTime().ToString("HH:mm:ss")+".");
            
            return;
        }
        if((int)r.StatusCode>=500){WaitFor(60);Log(Color.Yellow,"ATTENTE",HttpError(r,body)+" — Nouvel essai dans 60 s.");return;}
        if(r.StatusCode!=HttpStatusCode.OK){running=false;Log(Color.Yellow,"ERREUR",HttpError(r,body)+" — recherche arrêtée.");return;}
        var data=json.Deserialize<Dictionary<string,object>>(body);
        if(data==null || !data.ContainsKey("taken") || !(data["taken"] is bool)) throw new FormatException();
        double wait=pace;
        if(remaining>=0 && reset>=0) wait=Math.Max(2,reset/(remaining+1)+0.5);
        else if(remaining==0) wait=Math.Max(60,pace);
        bool taken=(bool)data["taken"];
        if(!taken) File.AppendAllText(root+"disponible.txt",(File.Exists(root+"disponible.txt")?Environment.NewLine:"")+candidate);
        File.AppendAllText(history,candidate+Environment.NewLine);
        Remember(candidate); 
        Log(taken?Color.Red:Color.Green,taken?"OCCUPÉ":"LIBRE",candidate+"  ·  essai #"+seen.Count);
        candidate=null;WaitFor(wait);
        if(!taken){
            running=false;
            Log(Color.White,"INFO","Enregistré dans disponible.txt. Espace pour continuer.");
        }
    }
    void Log(Color color,string tag,string message){
        var now=DateTime.Now;
        if(tag=="LIBRE" || tag=="OCCUPÉ")
            details[candidate]=now.ToString("HH:mm:ss")+"  ["+tag+"]";
        statusColor=(tag=="OCCUPÉ" || tag=="LIBRE")?Color.White:color;
        status=(tag=="OCCUPÉ" || tag=="LIBRE")?"Historique enregistré dans journal.tsv":"["+tag+"] "+Clean(message);
        if(!File.Exists(journal))File.AppendAllText(journal,"Date locale\tÉvénement\tPseudo\tDétail"+Environment.NewLine,System.Text.Encoding.UTF8);
        File.AppendAllText(journal,now.ToString("yyyy-MM-dd HH:mm:ss")+"\t"+tag+"\t"+candidate+"\t"+Clean(message)+Environment.NewLine,System.Text.Encoding.UTF8);
        lastFrame=null;
    }
    string QuotaText(){
        if(resetAt==DateTime.MinValue)return quota;
        if(resetAt<=DateTime.UtcNow)return "à confirmer au prochain essai";
        return quota+"  ·  renouvellement vers "+resetAt.ToLocalTime().ToString("HH:mm:ss");
    }
    int row,width,height;
    void Line(Color color,string text){
        if(row>=height)return;
        Console.SetCursorPosition(originX,originY+row++);
        if(!settings && !stamp && tool==0)text=Ui(text);
        bool focus=(settings||tool==33||tool==16)&&text.TrimStart().StartsWith("►");
        TextInk(text.Length>width?text.Substring(0,width-1)+"…":text.PadRight(width),focus?Color.Cyan:color,focus);
    }
    void DrawContent(int w,int h){
        if(w<3 || h<2)return;
        int left=Math.Max(0,(int)Math.Ceiling((due-DateTime.UtcNow).TotalSeconds));
        if(viewing || stamp){Panel(w,h);return;} if(home){Welcome(w,h,left);return;} if(library){DrawLibrary(w,h);return;}
        string q=QuotaText();
        string key=String.Join("|",w,h,left,running,quit,q,request!=null);
        if(key==lastFrame)return;
        if(width!=w-1 || height!=h)Console.Clear();
        width=w-1;height=h;row=0;
        Line(Color.Yellow,"[1] : Historique    [R] : Relancer    [Espace] : "+(running?"Pause":"Démarrer"));
        Line(Color.White,L("Anciens tests : ","Previous checks: ")+seen.Count+L("   Suggestions : ","   Suggestions: ")+suggested.Count);
        Line(Color.Cyan,L("Mode local · aucune vérification Discord","Offline · no Discord checks"));
        int slots=Math.Min(10,Math.Max(0,h-6));
        bool testing=request!=null && slots>0;
        int n=Math.Min(recent.Count,Math.Max(0,slots-(testing?1:0)));
        int number=seen.Count-n;
        foreach(string id in recent.Skip(recent.Count-n)){
            string label;
            if(!details.TryGetValue(id,out label))label="--:--:--  [TESTÉ]";
            var color=label.EndsWith("[LIBRE]")?Color.Green:label.EndsWith("[OCCUPÉ]")?Color.Red:Color.Gray;
            Line(color,label.PadRight(20)+id+"   ·   #"+(++number));
        }
        if(testing)Line(Color.White,"          [TEST]    "+candidate);
        while(row<3+slots)Line(Color.Gray,"");
        string info=testing?"En attente de Discord…":status;
        if(quit)info="Fermeture après la réponse…";
        Line(statusColor,info);
        if(h>=6)Line(statusColor,info.Length>width?info.Substring(width-1):"");
        string time=TimeSpan.FromSeconds(left).ToString("c");
        int size=Math.Min(32,width-29);
        if(left>0 && size>0){
            int fill=(int)(size*(1-left/Math.Max(duration,left)));
            Line(Color.Blue,"Prochain essai  ["+new string('█',fill)+new string('░',size-fill)+"]  "+time);
        }else Line(Color.Yellow,left>0?time:running?"Recherche en cours…":"En pause  ·  Espace pour démarrer");
        Console.ResetColor();
        lastFrame=key;
    }
    void Loop(){
        Directory.CreateDirectory(root);
        LoadSettings();AutoUpdate();
        Load();
        Console.Title="04/05/2010  /  Discord";
        Console.CursorVisible=false;
        Log(Color.White,"INFO",seen.Count+" pseudo(s) déjà testé(s). Historique chargé.");
        duration=(due-DateTime.UtcNow).TotalSeconds;
        duration=0;
        Console.CancelKeyPress+=(s,e)=>{e.Cancel=true;quit=true;};
        candidate=null;due=DateTime.UtcNow;LaunchMark();
        using(var client=new HttpClient{Timeout=TimeSpan.FromSeconds(20)}){

            while(!quit || request!=null){
                while(Console.KeyAvailable){
                    var key=Console.ReadKey(true);
                    if(quit)continue;
                    try{HandleKey(key);}
                    catch(IOException e){SwitchScreen(false);status=Clean(e.Message);statusColor=Color.Red;}
                }
                try{
                    if(!guideOpen)AdvanceWord(false);
                    if(request!=null && request.IsCompleted){
                        var done=request; request=null;
                        if(manualId!=null)FinishManual(done);else using(var response=done.GetAwaiter().GetResult())
                            ProcessResponse(response,response.Content.ReadAsStringAsync().GetAwaiter().GetResult());
                        
                    }
                    if(!guideOpen && !quit && running && request==null && DateTime.UtcNow>=due){
                        if(String.IsNullOrEmpty(candidate))candidate=Next();
                        if(candidate==null){running=false;Log(Color.White,"FIN","Toutes les suggestions ont été parcourues.");}
                        else{
                            string id=candidate;
                            candidate=null;
                            File.AppendAllText(root+"suggestions-4c.txt",id+Environment.NewLine);
                            suggested.Add(id);
                            duration=2.5;due=DateTime.UtcNow.AddSeconds(duration);
                            Log(Color.Cyan,"LOCAL",id+" · "+L("non vérifié","unchecked"));
                        }
                    }
                }catch(Exception ex){
                    if(ex is HttpRequestException || ex is OperationCanceledException){
                        Log(Color.Yellow,"RÉSEAU",NetworkError(ex)+" — nouvel essai dans 30 s."); WaitFor(30);
                    }else{running=false;Log(Color.Yellow,"ERREUR",ex.Message);}
                }
                try{Draw();}catch(ArgumentOutOfRangeException){lastFrame=null;}
                Thread.Sleep(80);
            }
        }
    }
    [STAThread] static void Main(){
        ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
        Console.OutputEncoding=new System.Text.UTF8Encoding(false);
        bool first;
        using(var mutex=new Mutex(true,"PseudoScoutLocalV1",out first)){
            try{
                if(!first){Console.WriteLine("Ferme la fenêtre Pseudo déjà ouverte, puis relance ce fichier.");Console.ReadKey(true);return;}
                var app=new Scout();
                app.EnableColors();
                try{app.Loop();}finally{app.StopBridge();if(app.vt)SetConsoleMode(app.output,app.originalMode);}
            }catch(Exception ex){Console.ResetColor();Console.WriteLine(ex.Message);if(!Console.IsInputRedirected)Console.ReadKey(true);}
            finally{Console.ResetColor();if(!Console.IsOutputRedirected){Console.CursorVisible=true;Console.WriteLine();}}
        }
    }
}

















