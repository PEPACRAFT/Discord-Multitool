using System;
using System.IO;
using System.IO.Compression;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Color=System.ConsoleColor;

partial class Scout {
    class Chat { public string id,name; }
    Task<List<Chat>> scanning;
    List<Chat> chats;
    string archivePath,query="";
    bool searching,customizing;
    int wrapMode,wrapChoice,chatIndex,topic;
    bool friendship {get{return wrapMode==2;}}
    bool[][] topics={Enumerable.Repeat(true,7).ToArray(),Enumerable.Repeat(true,7).ToArray()};
    bool[] chosen {get{return topics[friendship?1:0];}}
    string[] Labels(){
        return english?new[]{"Overview","Activity","Week","Words","Emoji",friendship?"Milestones":"Channels","Heatmap"}:
            new[]{"Bilan","Activité","Semaine","Mots","Émojis",friendship?"Temps forts":"Salons","Carte horaire"};
    }
    void ResetWrap(){
        wrapMode=wrapChoice=chatIndex=yearIndex=slide=topic=0;report=null;chats=null;
        archivePath=query=wrapError="";searching=customizing=false;
    }
    List<Chat> ReadChats(string path){
        var json=new JavaScriptSerializer{MaxJsonLength=16000000};
        var names=new Dictionary<string,string>();
        var candidates=new HashSet<string>();
        var channelInfo=new Dictionary<string,ZipArchiveEntry>();
        var result=new List<Chat>();
        using(var zip=ZipFile.OpenRead(path)){
            foreach(var entry in zip.Entries){
                if(cancelWrap)throw new OperationCanceledException();
                string pathName=entry.FullName.Replace('\\','/').ToLowerInvariant();
                string[] p=pathName.Split('/');
                if(p.Length<2)continue;
                if(pathName.EndsWith("messages/index.json") && entry.Length<16000000){
                    try{names=json.Deserialize<Dictionary<string,string>>(ReadPart(entry))??names;}catch(Exception){}
                }
                string id=p[p.Length-2].TrimStart('c');
                if(!Regex.IsMatch(id,@"^\d+$"))continue;
                if(p.Last()=="channel.json")channelInfo[id]=entry;
                if(p.Last()=="messages.json" || p.Last()=="messages.csv")candidates.Add(id);
            }
            foreach(string id in candidates){
                if(cancelWrap)throw new OperationCanceledException();
                progress++;
                string label;
                if(!names.TryGetValue(id,out label)||label==null)label="";
                bool dm=Regex.IsMatch(label,@"^(Direct Messages? with |Messages? privés? avec |DM with |MP avec )",RegexOptions.IgnoreCase);
                ZipArchiveEntry entry;
                if(channelInfo.TryGetValue(id,out entry)&&entry.Length<1000000){
                    try{
                        var data=new Dictionary<string,object>(json.Deserialize<Dictionary<string,object>>(ReadPart(entry)),StringComparer.OrdinalIgnoreCase);
                        string type=Get(data,"type").ToUpperInvariant();
                        if(type!="" )dm=type=="1"||type=="DM"||type=="PRIVATE"||type=="DIRECT_MESSAGE";
                        object users;
                        if(data.TryGetValue("recipients",out users)&&users is Array){
                            int count=((Array)users).Length;
                            if(count>2)dm=false;
                            else if(type=="" && count==2)dm=true;
                        }
                        if(data.ContainsKey("guild")&&data["guild"]!=null||Get(data,"guild_id")!="")dm=false;
                        if(label=="")label=Get(data,"name");
                    }catch(Exception){}
                }
                if(!dm)continue;
                label=Regex.Replace(Clean(label),@"^(Direct Messages? with |Messages? privés? avec |DM with |MP avec )","",RegexOptions.IgnoreCase);
                result.Add(new Chat{id=id,name=String.IsNullOrWhiteSpace(label)?"#"+id:label});
            }
        }
        return result.OrderBy(x=>x.name,StringComparer.CurrentCultureIgnoreCase).ToList();
    }
    List<Chat> Matches(){
        return chats.Where(c=>c.name.IndexOf(query,StringComparison.CurrentCultureIgnoreCase)>=0||c.id.Contains(query)).ToList();
    }
    void FilterKey(ConsoleKeyInfo k){
        lastFrame=null;chatIndex=0;
        if(k.Key==ConsoleKey.Escape){searching=false;query="";}
        else if(k.Key==ConsoleKey.Enter)searching=false;
        else if(k.Key==ConsoleKey.Backspace && query.Length>0)query=query.Substring(0,query.Length-1);
        else if(!char.IsControl(k.KeyChar)&&query.Length<50)query+=k.KeyChar;
    }
    void DrawChoices(){
        Section(L("CHOISIS TON RÉCAP","CHOOSE YOUR WRAPPED"));
        Gap();
        for(int i=0;i<2;i++){
            Center(i==wrapChoice?Color.Cyan:Color.White,(i==wrapChoice?"►  ":"   ")+"["+(i+1)+"]  "+(i==0?L("Bilan général","General Wrapped"):L("Bilan d’amitié","Friendship Wrapped")));
            Center(Color.Gray,i==0?L("Tous tes messages exportés","All your exported messages"):L("Tes messages dans une conversation privée","Your messages in one private chat"));
            Gap();
        }
        Center(Color.Yellow,L("1 ou 2 : ouvrir    F1 : aide","1 or 2: open    F1: help"));
    }
    void DrawTopics(){
        Section(L("RUBRIQUES DU BILAN","REPORT SECTIONS"));
        var labels=Labels();
        for(int i=0;i<7;i++)Center(i==topic?Color.Cyan:Color.Gray,(topic==i?"► ":"  ")+(chosen[i]?"[✓] ":"[ ] ")+labels[i].PadRight(20));
        Center(Color.Yellow,L("Espace : cocher    Entrée : valider","Space: toggle    Enter: done"));
        Center(Color.Gray,L("Garde au moins une rubrique.","Keep at least one section."));
    }
    void DrawChats(){
        var list=Matches();
        Section(L("MESSAGES PRIVÉS","DIRECT MESSAGES")+"   ·   "+list.Count);
        Center(Color.Gray,L("Seuls tes envois sont inclus.","Only your sent messages are included."));
        Line(Color.Cyan,L("Recherche : ","Search: ")+query+(searching?"▏":""));
        int n=Math.Min(10,height-6),start=Math.Max(0,Math.Min(chatIndex-n/2,list.Count-n));
        for(int i=start;i<Math.Min(start+n,list.Count);i++){
            var c=list[i];
            string suffix="   ·   "+c.id.Substring(Math.Max(0,c.id.Length-6));
            Line(i==chatIndex?Color.Cyan:Color.Gray,(i==chatIndex?"► ":"  ")+c.name.Substring(0,Math.Min(c.name.Length,width-16))+suffix);
        }
        if(list.Count==0)Center(Color.Yellow,L("Aucune correspondance.","No matches."));
        Center(Color.Yellow,searching?L("Entrée : appliquer    Échap : effacer","Enter: apply    Esc: clear"):L("F : filtrer   Entrée : ouvrir   M : rubriques","F: filter   Enter: open   M: sections"));
        if(wrapError!="")Line(Color.Red,wrapError);
    }
    void StartReport(string id){
        cancelWrap=false;progress=yearIndex=0;slide=Array.IndexOf(chosen,true);wrapError="";
        var path=archivePath;
        analysis=Task.Run(()=>Analyze(path,id));
    }
    void Milestones(Year y){
        var days=y.days.Keys.OrderBy(s=>s).ToArray();
        Center(Color.White,L("Premier envoi exporté : ","First exported message: ")+days.First());
        Center(Color.White,L("Dernier envoi exporté : ","Last exported message: ")+days.Last());
        Center(Color.Cyan,L("Messages par jour actif : ","Messages per active day: ")+((double)y.count/days.Length).ToString("F1"));
        Center(Color.White,L("Mots par message : ","Words per message: ")+((double)y.words/y.count).ToString("F1"));
        Center(Color.White,L("Envois entre minuit et 6 h : ","Sent from midnight to 6 am: ")+y.hours.Take(6).Sum());
        Center(Color.White,L("Record sur une journée : ","Most sent in a day: ")+y.days.Values.Max());
    }
}
