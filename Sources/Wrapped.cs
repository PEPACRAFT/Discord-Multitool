using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Color=System.ConsoleColor;
partial class Scout{
    class Year {
        public int count,words,attachments,links,characters;
        public int[,] heat=new int[7,24];
        public int[] hours=new int[24],months=new int[12],week=new int[7];
        public Dictionary<string,int> days=new Dictionary<string,int>(),terms=new Dictionary<string,int>(),icons=new Dictionary<string,int>(),channels=new Dictionary<string,int>();
        static void Inc(Dictionary<string,int> map,string key){int n;map.TryGetValue(key,out n);map[key]=n+1;}
        public void Add(DateTime d,string channel,string text,bool file,string[] tokens,string[] emoji){
            count++;if(file)attachments++;if(text.Contains("http://")||text.Contains("https://"))links++;
            characters+=text.Length;heat[((int)d.DayOfWeek+6)%7,d.Hour]++;hours[d.Hour]++;months[d.Month-1]++;week[((int)d.DayOfWeek+6)%7]++;
            Inc(days,d.ToString("yyyy-MM-dd"));Inc(channels,channel);words+=tokens.Length;
            foreach(string word in tokens)if(word.Length>=3&&word.Length<=35)Inc(terms,word);
            foreach(string icon in emoji)Inc(icons,icon);
        }
        public int Streak(){
            int best=0,n=0;DateTime last=DateTime.MinValue;
            foreach(string day in days.Keys.OrderBy(s=>s)){
                var d=DateTime.ParseExact(day,"yyyy-MM-dd",CultureInfo.InvariantCulture);
                n=d==last.AddDays(1)?n+1:1;best=Math.Max(best,n);last=d;
            }
            return best;
        }
    }
    class Report{
        public Dictionary<int,Year> years=new Dictionary<int,Year>();
        public int errors,skipped,files;
        public string account="";
        public Year For(int year){if(!years.ContainsKey(year))years[year]=new Year();return years[year];}
    }
    static readonly Regex tokenRx=new Regex(@"\p{L}[\p{L}\p{M}’']*",RegexOptions.Compiled);
    static readonly Regex iconRx=new Regex(@"<a?:[a-zA-Z0-9_]+:\d+>|[\u2600-\u27BF]|[\uD83C-\uD83E][\uDC00-\uDFFF]",RegexOptions.Compiled);
    volatile int progress;
    volatile bool cancelWrap;
    Task<Report> analysis;
    Report report;
    int yearIndex,slide;
    string wrapError="";
    static string ReadPart(ZipArchiveEntry f){
        if(f.Length>128L*1024*1024)throw new InvalidDataException();
        using(var reader=new StreamReader(f.Open(),Encoding.UTF8,true))return reader.ReadToEnd();
    }
    static string Get(Dictionary<string,object> d,string key){
        object o;return d.TryGetValue(key,out o)&&o!=null?o.ToString():"";
    }
    Report Analyze(string path,string selected=null){
        var stats=new Report();
        var json=new JavaScriptSerializer{MaxJsonLength=134217728,RecursionLimit=48};
        using(var zip=ZipFile.OpenRead(path)){
            var names=new Dictionary<string,string>();
            foreach(var file in zip.Entries){
                string p=file.FullName.Replace('\\','/').ToLowerInvariant();
                if(p.EndsWith("messages/index.json")&&file.Length<16000000){
                    try{names=json.Deserialize<Dictionary<string,string>>(ReadPart(file))??names;}catch(Exception){}
                }
                if(p.EndsWith("account/user.json")&&file.Length<4000000){
                    try{
                        var user=json.Deserialize<Dictionary<string,object>>(ReadPart(file));ulong id;
                        if(ulong.TryParse(Get(user,"id"),out id))stats.account=new DateTime(2015,1,1).AddMilliseconds(id>>22).ToString("dd/MM/yyyy");
                    }catch(Exception){}
                }
            }
            foreach(var file in zip.Entries){
                if(cancelWrap)throw new OperationCanceledException();
                string[] parts=file.FullName.Replace('\\','/').Split('/');
                string fn=parts.Last().ToLowerInvariant();
                if(parts.Length<2||fn!="messages.json"&&fn!="messages.csv")continue;
                string id=parts[parts.Length-2].TrimStart('c','C'),channel;
                if(selected!=null && selected!=id)continue;
                if(!names.TryGetValue(id,out channel)||String.IsNullOrEmpty(channel))channel="#"+id;
                channel=Clean(channel);
                try{
                    string data=ReadPart(file);
                    if(fn=="messages.json"){
                        var list=json.Deserialize<Dictionary<string,object>[]>(data);
                        foreach(var raw in list){
                            if(cancelWrap)throw new OperationCanceledException();
                            if(raw==null){stats.skipped++;continue;}
                            var d=new Dictionary<string,object>(raw,StringComparer.OrdinalIgnoreCase);
                            object attachments;
                            bool has=d.TryGetValue("Attachments",out attachments)&&attachments!=null&&(attachments is Array?((Array)attachments).Length>0:!String.IsNullOrWhiteSpace(attachments.ToString()));
                            string text=Get(d,"Contents");if(text=="")text=Get(d,"Content");
                            AddMessage(stats,channel,Get(d,"Timestamp"),text,has);
                        }
                    }else{
                        using(var csv=new Microsoft.VisualBasic.FileIO.TextFieldParser(new StringReader(data))){
                            csv.SetDelimiters(",");csv.HasFieldsEnclosedInQuotes=true;
                            var headers=csv.ReadFields().Select(x=>x.ToLowerInvariant()).ToArray();
                            int t=Array.IndexOf(headers,"timestamp"),c=Array.IndexOf(headers,"contents"),a=Array.IndexOf(headers,"attachments");
                            if(t<0||c<0)throw new InvalidDataException();
                            while(!csv.EndOfData){
                                if(cancelWrap)throw new OperationCanceledException();
                                var cells=csv.ReadFields();
                                if(cells.Length<=Math.Max(t,c)){stats.skipped++;continue;}
                                AddMessage(stats,channel,cells[t],cells[c],a>=0&&a<cells.Length&&cells[a]!="");
                            }
                        }
                    }
                    stats.files++;
                }catch(OperationCanceledException){throw;}catch(Exception){stats.errors++;}
                progress++;
            }
        }
        return stats;
    }
    static void AddMessage(Report r,string channel,string time,string text,bool file){
        DateTimeOffset sent;
        if(!DateTimeOffset.TryParse(time,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out sent)){r.skipped++;return;}
        DateTime local=sent.LocalDateTime;
        var icons=iconRx.Matches(text).Cast<Match>().Select(m=>m.Value.StartsWith("<")?":"+m.Value.Split(':')[1]+":":m.Value).ToArray();
        var terms=tokenRx.Matches(text.ToLowerInvariant()).Cast<Match>().Select(m=>m.Value).ToArray();
        r.For(0).Add(local,channel,text,file,terms,icons);
        r.For(local.Year).Add(local,channel,text,file,terms,icons);
    }

    bool WrappedBack(){
        if(analysis!=null||scanning!=null){cancelWrap=true;return true;}
        if(customizing){customizing=false;return true;}
        if(report!=null){report=null;return true;}
        if(chats!=null){chats=null;query="";chatIndex=0;wrapError="";return true;}
        if(wrapMode!=0){wrapMode=0;wrapError="";return true;}
        return false;
    }
    void WrappedKey(ConsoleKey key,int move){
        if(analysis!=null||scanning!=null)return;
        if(wrapMode==0){
            if(move!=0)wrapChoice=1-wrapChoice;
            if(key==ConsoleKey.D1||key==ConsoleKey.NumPad1)wrapChoice=0;
            else if(key==ConsoleKey.D2||key==ConsoleKey.NumPad2)wrapChoice=1;
            else if(key!=ConsoleKey.Enter)return;
            wrapMode=wrapChoice+1;return;
        }
        if(key==ConsoleKey.M||customizing&&key==ConsoleKey.Enter){customizing=!customizing;return;}
        if(customizing){
            topic=(topic+move+7)%7;
            if(key==ConsoleKey.Spacebar&&(!chosen[topic]||chosen.Count(x=>x)>1))chosen[topic]=!chosen[topic];
            if(!chosen[slide])slide=Array.IndexOf(chosen,true);
            return;
        }
        if(report!=null){
            if(key==ConsoleKey.Enter)move=1;
            if(move!=0)do{slide=(slide+move+7)%7;}while(!chosen[slide]);
            if(key==ConsoleKey.Y)yearIndex=(yearIndex+1)%report.years.Count;
            if(key==ConsoleKey.Delete){report=null;chats=null;query="";chatIndex=0;archivePath="";}
            return;
        }
        if(chats!=null){
            if(key==ConsoleKey.F){searching=true;return;}
            var list=Matches();
            if(list.Count==0)return;
            if(key==ConsoleKey.PageUp)move=-10;
            if(key==ConsoleKey.PageDown)move=10;
            chatIndex=Math.Max(0,Math.Min(list.Count-1,chatIndex+move));
            if(key==ConsoleKey.Enter)StartReport(list[chatIndex].id);
            return;
        }
        if(key!=ConsoleKey.Enter)return;
        using(var picker=new System.Windows.Forms.OpenFileDialog{Filter="Discord ZIP|*.zip",RestoreDirectory=true}){
            if(picker.ShowDialog()!=System.Windows.Forms.DialogResult.OK)return;
            archivePath=picker.FileName;wrapError="";progress=0;cancelWrap=false;yearIndex=slide=0;
            if(friendship)scanning=Task.Run(()=>ReadChats(archivePath));
            else StartReport(null);
        }
    }
    void Top(Dictionary<string,int> data){
        int i=0;
        foreach(var pair in data.OrderByDescending(x=>x.Value).Take(Math.Min(7,height-6))){
            string title=pair.Key;
            int len=Math.Max(8,width-22);
            if(title.Length>len)title=title.Substring(0,len-1)+"…";
            Center(++i==1?Color.Cyan:Color.Gray,i+"   "+title.PadRight(Math.Min(34,len))+"    "+pair.Value.ToString("N0"));
        }
        if(i==0)Center(Color.Gray,"—");
    }
    void Bars(int[] bins,string[] names){
        int max=Math.Max(1,bins.Max());
        for(int i=0;i<bins.Length;i++)Center(bins[i]==max?Color.Cyan:Color.Gray,names[i]+"  "+new string('█',(int)(bins[i]*22.0/max)).PadRight(22)+" "+bins[i].ToString().PadLeft(6));
    }
    void WrappedDraw(){
        if(wrapMode==0){DrawChoices();return;}
        if(customizing){DrawTopics();return;}
        if(scanning!=null){
            if(!scanning.IsCompleted){Center(Color.Cyan,L("Recherche des conversations privées… ","Finding private chats… ")+progress);return;}
            try{
                var result=scanning.GetAwaiter().GetResult();
                if(!cancelWrap&&result.Count>0)chats=result;
                else wrapError=L("Aucune conversation privée identifiable.","No identifiable private chats.");
            }catch(OperationCanceledException){wrapError=L("Lecture annulée","Cancelled");}
            catch(Exception e){wrapError=Clean(e.Message);}
            scanning=null;
        }
        if(analysis!=null){
            if(!analysis.IsCompleted){Center(Color.Cyan,L("Lecture locale · salons traités : ","Reading locally · channels: ")+progress);return;}
            try{
                var result=analysis.GetAwaiter().GetResult();
                if(result.years.Count!=0&&!cancelWrap)report=result;
                else wrapError=L("Aucun message lisible. Fichiers ignorés : ","No readable messages. Skipped files: ")+result.errors;
            }catch(OperationCanceledException){wrapError=L("Lecture annulée","Cancelled");}
            catch(Exception e){wrapError=Clean(e.Message);}
            analysis=null;
        }
        if(report==null){
            if(chats!=null){DrawChats();return;}
            Section(friendship?L("BILAN D’AMITIÉ","FRIENDSHIP WRAPPED"):L("BILAN GÉNÉRAL","GENERAL WRAPPED"));Gap();
            Center(Color.Yellow,L("M : choisir les rubriques","M: choose sections")+"   "+chosen.Count(x=>x)+" / 7");
            if(friendship)Center(Color.White,L("Après le ZIP, choisis une conversation privée.","After opening the ZIP, select a private chat."));
            Center(Color.White,L("Dans Discord, demande ton export de données avec les messages.","Request your Discord data package including messages."));
            Center(Color.White,L("Garde le ZIP intact. Sélectionne-le avec Entrée.","Keep the ZIP intact. Press Enter to select it."));
            Gap();Center(Color.Cyan,L("Entrée : choisir mon ZIP","Enter: select my ZIP"));Gap();
            Center(Color.Gray,L("Lecture locale uniquement · aucun envoi · aucun rapport enregistré","Local only · nothing uploaded or saved"));
            Center(Color.Gray,L("Les statistiques portent sur tes propres messages exportés.","Statistics cover your own exported messages."));
            Center(Color.Red,wrapError);return;
        }
        int year=report.years.Keys.OrderBy(y=>y).ElementAt(yearIndex);
        Year r=report.years[year];
        string title=Labels()[slide].ToUpperInvariant();
        Section((year==0?L("TOUT","ALL"):year.ToString())+"   /   "+title+"    "+chosen.Take(slide+1).Count(x=>x)+" / "+chosen.Count(x=>x));
        Center(Color.Yellow,L("Y : année   M : rubriques   ↔ : pages","Y: year   M: sections   ↔: pages"));
        if(friendship)Center(Color.Cyan,L("Mes envois · ","My messages · ")+Matches()[chatIndex].name);
        if(height>12||!friendship||report.errors+report.skipped>0)Center(Color.Gray,L("Ignorés : ","Skipped: ")+report.errors+L(" fichiers · "," files · ")+report.skipped+L(" messages"," messages"));
        if(height>14)Gap();
        if(slide==0){
            Center(Color.Cyan,r.count.ToString("N0")+" MESSAGES   /   "+r.days.Count+L(" jours actifs"," active days"));
            Center(Color.White,r.words.ToString("N0")+L(" mots   ·   "," words   ·   ")+r.channels.Count+L(" conversations"," chats"));
            Center(Color.White,L("Meilleure série : ","Longest streak: ")+r.Streak()+L(" jours"," days"));
            Center(Color.White,L("Jour record : ","Busiest day: ")+r.days.OrderByDescending(x=>x.Value).First().Key);
            Center(Color.White,L("Messages avec pièces jointes : ","Messages with attachments: ")+r.attachments);
            Center(Color.White,L("Messages avec liens : ","Messages with links: ")+r.links);
            if(!friendship&&report.account!="")Center(Color.Gray,L("Compte créé le ","Account created ")+report.account);
        }else if(slide==1){
            Center(Color.White,L("Heure de pointe (PC) : ","Peak hour (PC): ")+Array.IndexOf(r.hours,r.hours.Max())+" h");
            Bars(Enumerable.Range(0,6).Select(i=>r.hours.Skip(i*4).Take(4).Sum()).ToArray(),new[]{"00–03","04–07","08–11","12–15","16–19","20–23"});
            Center(Color.Gray,L("Mois record : ","Peak month: ")+CultureInfo.GetCultureInfo(english?"en-GB":"fr-FR").DateTimeFormat.GetMonthName(Array.IndexOf(r.months,r.months.Max())+1));
        }else if(slide==2)Bars(r.week,(english?"Mon Tue Wed Thu Fri Sat Sun":"Lun Mar Mer Jeu Ven Sam Dim").Split(' '));
        else if(slide==6){
            int max=r.heat.Cast<int>().Max();
            string[] names=(english?"Mon Tue Wed Thu Fri Sat Sun":"Lun Mar Mer Jeu Ven Sam Dim").Split(' ');
            Center(Color.Gray,"    00  04  08  12  16  20  ");
            for(int d=0;d<7;d++){
                string line=names[d]+" ";
                for(int h=0;h<24;h++){
                    int value=r.heat[d,h];
                    line+="·░▒▓█"[value==0?0:Math.Max(1,(int)Math.Ceiling(4.0*value/max))];
                }
                Center(Color.Cyan,line);
            }
            Center(Color.Gray,L("Heure locale du PC · maximum : ","PC local time · maximum: ")+max);
        }
        else if(slide==5&&friendship)Milestones(r);
        else Top(slide==3?r.terms:slide==4?r.icons:r.channels);
    }
}


