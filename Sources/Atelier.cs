using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Color=System.ConsoleColor;

partial class Scout{
    static readonly string[] modes={"3C  Lettres et chiffres","3L  Lettres","4C  Lettres et chiffres","4L  Lettres","Anglais   /  mots et définitions","Anglais   /  adjectifs","Français  /  adjectifs","Français  /  dictionnaire"};
    static readonly string[] files={"words-en.tsv","adj-en.tsv","adj-fr.tsv","words-fr.tsv"};
    readonly Dictionary<string,string> past=new Dictionary<string,string>();
    int mode=-1,cursor;
    int freeCount,takenCount;
    string[] all;
    bool filtered;
    bool library;
    string[] entries;
    string notice="";
    int Size(){
        if(mode>=4 || (mode==0 && automatic))return entries.Length;
        return (int)Math.Pow(mode%2==0?36:26,mode<2?3:4);
    }
    string Entry(int index){
        if(mode>=4 || (mode==0 && automatic))return entries[index];
        int radix=mode%2==0?36:26;
        long value=(index*7919L+13723)%Size();
        string id="";
        for(int i=0;i<(mode<2?3:4);i++){
            id="abcdefghijklmnopqrstuvwxyz0123456789"[(int)(value%radix)]+id;
            value/=radix;
        }
        return id;
    }
    string Id(string line){return line.Split('\t')[0];}
    bool automatic,paused;
    long nextWord;
    void RandomList(){
        var read=new HashSet<string>();
        if(File.Exists(LocalHistory()))foreach(string line in File.ReadLines(LocalHistory())){
            int p=line.LastIndexOf(' ');
            if(p>=0)read.Add(line.Substring(p+1));
        }
        entries=all.Where(item=>!read.Contains(Id(item))).ToArray();
        for(int i=entries.Length-1;i>0;i--){
            int j=rng.Next(i+1);
            string temp=entries[i];entries[i]=entries[j];entries[j]=temp;
        }
        nextWord=animation.ElapsedMilliseconds+2500;
        paused=entries.Length<2;
    }
    void AdvanceWord(bool force){
        if(!library || !automatic || viewing || quit || (!force && (paused || animation.ElapsedMilliseconds<nextWord)))return;
        if(cursor+1>=Size()){paused=true;return;}
        cursor++;if(mode==0){feedback="";checkedId=null;}
        nextWord=animation.ElapsedMilliseconds+2500;
        paused=paused || cursor+1==Size();
        lastFrame=null;
        RecordLocal();
    }
    void OpenLibrary(int selected,bool auto=false){
        automatic=auto;paused=false;
        feedback="";checkedId=null;mode=selected;cursor=0;filtered=false;notice="";
        past.Clear();
        if(File.Exists(root+"disponible.txt"))foreach(var s in File.ReadLines(root+"disponible.txt"))
            if(s.Trim()!="")past[s.Trim()]="LIBRE";
        if(File.Exists(journal))foreach(var line in File.ReadLines(journal)){
            var f=line.Split('\t');
            if(f.Length>=3 && (f[1]=="LIBRE" || f[1]=="OCCUPÉ"))past[f[2]]=f[1];
        }
        if(mode>=4){
            all=entries=File.ReadAllLines(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Dictionnaires",files[mode-4]));
            freeCount=takenCount=0;
            foreach(string item in all){
                string result;
                if(past.TryGetValue(Id(item),out result)){
                    if(result=="LIBRE")freeCount++;else takenCount++;
                }
            }
        }
        library=true;
        if(mode==0){
            automatic=false;
            all=Enumerable.Range(0,Size()).Select(Entry).ToArray();
            automatic=true;
            RandomList();
            cursor=-1;paused=true;
            return;
        }
        if(automatic){RandomList();RecordLocal();return;}
        int pos;
        if(File.Exists(PositionPath()) && int.TryParse(File.ReadAllText(PositionPath()),out pos) && pos>=0 && pos<Size())cursor=pos;
        RecordLocal();
    }
    void BrowseKey(ConsoleKey key){
        lastFrame=null;notice="";
        if(key==ConsoleKey.F && mode>=4){
            filtered=!filtered;
            entries=filtered?all.Where(s=>past.ContainsKey(Id(s))).OrderBy(s=>past[Id(s)]).ToArray():all;
            cursor=0;return;
        }
        bool up=key==ConsoleKey.UpArrow, down=key==ConsoleKey.DownArrow;
        int count=Size();
        if(count==0)return;
        if(up||down)cursor=(cursor+(up?-1:1)+count)%count;
        if(key==ConsoleKey.RightArrow || key==ConsoleKey.PageDown)cursor=Math.Min(count-1,cursor+10);
        if(key==ConsoleKey.LeftArrow || key==ConsoleKey.PageUp)cursor=Math.Max(0,cursor-10);
        if(key==ConsoleKey.Home)cursor=0;
        if(key==ConsoleKey.End)cursor=count-1;
        if(key==ConsoleKey.Spacebar)cursor=rng.Next(count);
    }
    void DrawLibrary(int w,int h){
        string key="lib"+w+"x"+h+"-"+(mode<=1?Math.Max(0,Math.Ceiling((due-DateTime.UtcNow).TotalSeconds)):0);
        if(lastFrame==key)return;
        if(width!=w-1 || height!=h)Console.Clear();
        width=w-1;height=h;row=0;
        if(mode==0){
            Line(Color.Red,L("3C MIXTE    [1] : Historique","3C MIXED    [1] : History"));
            Line(Color.Gray,CheckHint());
            Line(Color.White,L("Restants : ","Remaining: ")+(Size()-cursor-1)+" / 46656");
            for(int i=Math.Max(0,cursor-Math.Max(1,Math.Min(10,h-8))+1);i<=cursor;i++){
                string result;
                bool known=past.TryGetValue(entries[i],out result);
                Line(known?(result=="LIBRE"?Color.Green:Color.Red):Color.White,
                    "#"+(i+1).ToString().PadRight(7)+entries[i]+"    "+(known?"["+result+" auparavant]":"[non vérifié]"));
            }
            Line(Color.Yellow,cursor+1>=Size()?L("Parcours terminé","Finished"):
                cursor<0?L("[Espace] Démarrer","[Space] Start"):paused?L("[Espace] Reprendre","[Space] Resume"):L("[Espace] Pause","[Space] Pause"));
            CheckLine();
            while(row<height)Line(Color.Gray,"");
            Console.ResetColor();lastFrame=key;return;
        }
        Line(Color.Red,automatic?"[1] : Historique":"[1] : Historique     [R] : Début");
        if(mode>=4){
            Line(Color.Gray,"Historique local · disponibilité actuelle inconnue");
            Line(Color.White,freeCount+" libres à l’époque   "+takenCount+" occupés   "+(all.Length-freeCount-takenCount)+" sans résultat");
        }else if(mode==1)Line(Color.Gray,CheckHint());else Line(Color.Gray,"Hors ligne  ·  Disponibilité Discord non vérifiée");
        {
            int count=Size(),rows=Math.Min(10,Math.Max(1,h-10));
            Line(Color.Yellow,modes[mode]+"    "+(count==0?0:cursor+1)+" / "+count);
            int start=automatic?Math.Max(0,cursor-rows+1):cursor/rows*rows;
            for(int i=start;i<(automatic?Math.Min(cursor+1,count):Math.Min(start+rows,count));i++){
                string[] parts=Entry(i).Split('\t');
                string result;
                bool known=past.TryGetValue(parts[0],out result);
                string label=parts[0]+(known?"  ["+result+" auparavant]":seen.Contains(parts[0])?"  [testé · résultat inconnu]":"  [non vérifié]");
                Line(known?(result=="LIBRE"?Color.Green:Color.Red):cursor==i?Color.Cyan:Color.Gray,(cursor==i?"► ":"  ")+label);
            }
            if(count==0)Line(Color.Gray,automatic?"Tous les mots de cette liste ont déjà été consultés.":"Aucun résultat enregistré. F pour revoir tous les mots.");
            else{
                var parts=Entry(cursor).Split('\t');
                string detail=parts.Length>1?(mode>=6?"Orthographe : ":"")+parts[1]:"";
                for(int p=0;p<detail.Length && p<width*2;p+=width)
                    Line(Color.White,detail.Substring(p,Math.Min(width,detail.Length-p)));
            }
            if(automatic)Line(Color.Yellow,cursor+1>=count?"Parcours terminé · Échap pour revenir":(paused?"En pause · Espace Reprendre":"Aléatoire · Espace Pause")+"    → Suivant");else Line(Color.Yellow,"↑ ↓ Choisir   ← → ±10   Espace Aléatoire"+(mode>=4?(filtered?"   F Tous les mots":"   F Résultats connus"):""));
        }
        if(mode==1)CheckLine();else Line(Color.Green,notice);
        while(row<height)Line(Color.Gray,"");
        Console.ResetColor();lastFrame=key;
    }
}






