using System;
using System.IO;
using System.Globalization;
using System.Linq;
using Color=System.ConsoleColor;
partial class Scout{
    bool viewing,stamp;
    string[] records;
    int offset;
    string dateError="";
    long? unix;
    int style;
    string copyStatus="";
    string Tag(int i){return "<t:"+unix+":"+"fFdDtTR"[i]+">";}
    string LocalHistory(){return root+"consultations-"+new[]{"3c","3l","4c","4l","mots-en","adj-en","adj-fr","mots-fr"}[mode]+".txt";}
    string PositionPath(){return LocalHistory()+".pos";}
    void RecordLocal(){
        if(mode<0 || Size()==0)return;
        File.AppendAllText(LocalHistory(),DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss")+"   "+Entry(cursor).Split('\t')[0]+Environment.NewLine);
        if(!automatic && !filtered)File.WriteAllText(PositionPath(),cursor.ToString());
    }
    void History(){
        running=false;
        string path=library?LocalHistory():history;
        records=File.Exists(path)?File.ReadAllLines(path):new string[0];
        if(!library&&File.Exists(root+"suggestions-4c.txt"))records=records.Concat(File.ReadLines(root+"suggestions-4c.txt").Select(v=>v+"  [local]")).ToArray();
        if(library && mode<=1)for(int i=0;i<records.Length;i++){
            string result;
            if(past.TryGetValue(records[i].Split(' ').Last(),out result))records[i]+="  ["+result+"]";
        }
        viewing=true;offset=0;lastFrame=null;
    }
    void HistoryKey(ConsoleKey k){
        lastFrame=null;
        if(k==ConsoleKey.Escape || k==ConsoleKey.Backspace){viewing=false;records=null;return;}
        int page=Math.Max(1,height-4);
        if(k==ConsoleKey.UpArrow)offset++;
        if(k==ConsoleKey.DownArrow)offset--;
        if(k==ConsoleKey.PageUp || k==ConsoleKey.LeftArrow)offset+=page;
        if(k==ConsoleKey.PageDown || k==ConsoleKey.RightArrow)offset-=page;
        if(k==ConsoleKey.Home)offset=records.Length;
        if(k==ConsoleKey.End)offset=0;
        offset=Math.Max(0,Math.Min(offset,records.Length-page));
    }
    string Relative(TimeSpan delta){
        double seconds=Math.Abs(delta.TotalSeconds);
        if(seconds<1)return L("maintenant","now");
        double length=1;
        string unit="seconde";
        if(seconds>=31556952){length=31556952;unit="an";}
        else if(seconds>=2629746){length=2629746;unit="mois";}
        else if(seconds>=604800){length=604800;unit="semaine";}
        else if(seconds>=86400){length=86400;unit="jour";}
        else if(seconds>=3600){length=3600;unit="heure";}
        else if(seconds>=60){length=60;unit="minute";}
        int n=(int)Math.Round(seconds/length,MidpointRounding.AwayFromZero);
        if(english){
            string word=unit=="an"?"year":unit=="mois"?"month":unit=="semaine"?"week":unit=="jour"?"day":unit=="heure"?"hour":unit=="seconde"?"second":"minute";
            string phrase=n+" "+word+(n==1?"":"s");
            return delta.Ticks<0?phrase+" ago":"in "+phrase;
        }
        return (delta.Ticks<0?"il y a ":"dans ")+n+" "+unit+(n>1 && unit!="mois"?"s":"");
    }
    string[] Previews(DateTime nowUtc){
        var utc=new DateTime(621355968000000000L+unix.Value*10000000L,DateTimeKind.Utc);
        var local=TimeZoneInfo.ConvertTimeFromUtc(utc,Zone);
        if(english){
            var en=CultureInfo.GetCultureInfo("en-GB");
            return new[]{local.ToString("d MMMM yyyy 'at' HH:mm",en),local.ToString("dddd, d MMMM yyyy 'at' HH:mm",en),local.ToString("dd/MM/yyyy",en),local.ToString("d MMMM yyyy",en),local.ToString("HH:mm",en),local.ToString("HH:mm:ss",en),Relative(utc-nowUtc)};
        }
        var fr=CultureInfo.GetCultureInfo("fr-FR");
        return new[]{
            local.ToString("d MMMM yyyy 'à' HH:mm",fr),
            local.ToString("dddd d MMMM yyyy 'à' HH:mm",fr),
            local.ToString("dd/MM/yyyy",fr),local.ToString("d MMMM yyyy",fr),
            local.ToString("HH:mm",fr),local.ToString("HH:mm:ss",fr),
            Relative(utc-nowUtc)
        };
    }
    void Panel(int w,int h){
        var previews=stamp && unix.HasValue?Previews(DateTime.UtcNow):null;
        string key="panel"+w+"x"+h+(previews==null?(stamp?DateTime.UtcNow.Minute.ToString():""):previews[6]);
        if(lastFrame==key)return;
        if(width!=w-1 || height!=h)Console.Clear();
        width=w-1;height=h;row=0;
        if(viewing)Section(Ui(options[choice]));
        if(viewing){
            int page=Math.Max(1,h-4);
            offset=Math.Min(offset,Math.Max(0,records.Length-page));
            int end=records.Length-offset,start=Math.Max(0,end-page);
            Line(Color.Yellow,(library?"Consultations locales":"Historique 4C · testes.txt")+"   "+(end==0?0:start+1)+"–"+end+" / "+records.Length);
            Line(Color.Gray,"← → : Pages    ↑ ↓ : Ligne    Début / Fin    Recherche en pause");
            if(end==0)Line(Color.White,"Aucune entrée enregistrée.");
            for(int i=start;i<end;i++)Line(Color.White,(i+1).ToString().PadLeft(6)+"   "+records[i]);
        }else{
            StampPanel();
        }
        while(row<height)Gap();
        Console.ResetColor();lastFrame=key;
    }
    void HandleKey(ConsoleKeyInfo k){
        if(guideOpen || k.Key==ConsoleKey.F1){HelpKey(k.Key);return;}
        if(sound&&!Typing() && (k.Key==ConsoleKey.Enter||k.Key==ConsoleKey.Escape||k.Key>=ConsoleKey.D1&&k.Key<=ConsoleKey.D9))System.Media.SystemSounds.Asterisk.Play();
        if(editLogo){LogoInput(k);return;}
        if(tool>0){ToolKey(k);return;}
        var key=Direction(k.Key);
        if(settings && key!=QuitShortcut){SettingsKey(key);return;}
        if(key==QuitShortcut){quit=true;running=false;return;}
        if(manualId!=null)return;
        if(viewing){HistoryKey(key);return;}
        if(stamp){DateKey(key==k.Key?k:new ConsoleKeyInfo((char)0,key,false,false,false));return;}
        if(home){MenuKey(key);return;}
        if(key==ConsoleKey.Escape){SwitchScreen(true);return;}
        if(key==ConsoleKey.D1 || key==ConsoleKey.NumPad1 || key==ConsoleKey.H){History();return;}
        if(library){
            if(mode<=1 && key==ConsoleKey.Enter){CheckSelected();return;}
            if(mode==0){
                if(key==ConsoleKey.Spacebar && cursor+1<Size()){
                    paused=!paused;
                    if(!paused)AdvanceWord(true);
                    lastFrame=null;
                }
                return;
            }
            if(automatic){
                if(key==ConsoleKey.Spacebar && cursor+1<Size()){paused=!paused;nextWord=animation.ElapsedMilliseconds+2500;lastFrame=null;}
                if(key==ConsoleKey.RightArrow)AdvanceWord(true);
                return;
            }
            int old=cursor;
            if(key==ConsoleKey.R){cursor=0;notice="Retour au début.";lastFrame=null;}
            else BrowseKey(key);
            if(old!=cursor && mode==1){feedback="";checkedId=null;}
            if(old!=cursor || key==ConsoleKey.F)RecordLocal();
            return;
        }
        if(key==ConsoleKey.Spacebar || key==ConsoleKey.R){
            if(key==ConsoleKey.R){limits=0;running=true;}else running=!running;
            Log(running?Color.White:Color.Yellow,running?"INFO":"PAUSE",running?"Recherche en cours.":"Espace pour reprendre.");
        }
    }
}











