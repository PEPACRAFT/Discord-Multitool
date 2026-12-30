using System;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using Color=System.ConsoleColor;

partial class Scout {
    class Place {
        public string fr,en;
        public TimeZoneInfo zone;
    }
    readonly List<Place> cities=new List<Place>();
    int city,step,fold;
    string preferred="",digits="";
    string[] fields;
    DateTime entered;
    TimeSpan[] offsets;
    TimeZoneInfo Zone {get{return cities[city].zone;}}
    string CityName(int i){return L(cities[i].fr,cities[i].en);}
    void LoadCities(){
        if(cities.Count>0)return;
        string table=@"Romance Standard Time|Bruxelles,Brussels|Paris|Madrid|Copenhague,Copenhagen
GMT Standard Time|Londres,London|Lisbonne,Lisbon|Dublin
W. Europe Standard Time|Amsterdam|Berlin|Berne,Bern|Rome|Stockholm|Vienne,Vienna|Oslo|Luxembourg
Central Europe Standard Time|Prague|Budapest|Bratislava
Central European Standard Time|Varsovie,Warsaw
GTB Standard Time|Athènes,Athens|Bucarest,Bucharest
FLE Standard Time|Helsinki|Kyiv|Riga|Tallinn
Greenwich Standard Time|Reykjavik|Dakar|Accra
Turkey Standard Time|Ankara|Istanbul
Russian Standard Time|Moscou,Moscow
Morocco Standard Time|Rabat|Casablanca
W. Central Africa Standard Time|Alger,Algiers|Tunis|Kinshasa
Egypt Standard Time|Le Caire,Cairo
South Africa Standard Time|Pretoria|Johannesburg
E. Africa Standard Time|Nairobi
Arab Standard Time|Riyad,Riyadh
Arabian Standard Time|Abou Dabi,Abu Dhabi|Dubaï,Dubai
Israel Standard Time|Jérusalem,Jerusalem
India Standard Time|New Delhi
Nepal Standard Time|Katmandou,Kathmandu
Pakistan Standard Time|Islamabad
SE Asia Standard Time|Bangkok|Hanoï,Hanoi|Jakarta
Singapore Standard Time|Singapour,Singapore|Kuala Lumpur
China Standard Time|Pékin,Beijing|Hong Kong
Taipei Standard Time|Taipei
Korea Standard Time|Séoul,Seoul
Tokyo Standard Time|Tokyo
AUS Eastern Standard Time|Canberra|Sydney
New Zealand Standard Time|Wellington|Auckland
Eastern Standard Time|Montréal,Montreal|Ottawa|New York|Washington|Toronto
Central Standard Time|Chicago
Mountain Standard Time|Denver
Pacific Standard Time|Los Angeles|Vancouver
Hawaiian Standard Time|Honolulu
Central Standard Time (Mexico)|Mexico
SA Pacific Standard Time|Bogotá|Lima
E. South America Standard Time|Brasília
Argentina Standard Time|Buenos Aires
Pacific SA Standard Time|Santiago
Mauritius Standard Time|Port-Louis
Mauritius Standard Time|Saint-Denis (Réunion)
SA Western Standard Time|Fort-de-France|Pointe-à-Pitre
UTC|UTC";
        foreach(string line in table.Replace("\r","").Split('\n')){
            string[] a=line.Split('|');
            TimeZoneInfo zone;
            try{zone=TimeZoneInfo.FindSystemTimeZoneById(a[0]);}
            catch(TimeZoneNotFoundException){continue;}
            catch(InvalidTimeZoneException){continue;}
            foreach(string item in a.Skip(1)){
                string[] b=item.Split(',');
                cities.Add(new Place{fr=b[0],en=b.Last(),zone=zone});
            }
        }
        cities.Sort((a,b)=>String.Compare(a.fr,b.fr,StringComparison.CurrentCultureIgnoreCase));
        cities.Insert(0,new Place{fr="Heure du PC",en="Computer time",zone=TimeZoneInfo.Local});
        city=Math.Max(0,cities.FindIndex(p=>p.fr==preferred));
    }

    void StartStamp(){
        LoadCities();stamp=true;step=-1;unix=null;dateError=digits=copyStatus="";fields=null;style=0;
    }
    DateTime WallNow(){return TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,Zone);}
    void SetUnix(TimeSpan offset){
        unix=(entered.Ticks-offset.Ticks-621355968000000000L)/10000000;
        step=7;copyStatus="";
    }
    void DateKey(ConsoleKeyInfo k){
        lastFrame=null;dateError=copyStatus="";
        var key=k.Key;
        if(key==ConsoleKey.Escape){
            digits="";
            if(step==-1)SwitchScreen(true);
            else if(step>=6){step=5;unix=null;}
            else step--;
            return;
        }
        int move=key==ConsoleKey.UpArrow || key==ConsoleKey.LeftArrow?-1:key==ConsoleKey.DownArrow || key==ConsoleKey.RightArrow?1:0;
        if(step==-1){
            if(key==ConsoleKey.PageUp)move=-6;
            if(key==ConsoleKey.PageDown)move=6;
            city=(city+move+cities.Count)%cities.Count;
            if(key==ConsoleKey.B || key==ConsoleKey.P)city=Math.Max(0,cities.FindIndex(p=>p.fr==(key==ConsoleKey.B?"Bruxelles":"Paris")));
            if(key==ConsoleKey.Home)city=0;
            if(key==ConsoleKey.End)city=cities.Count-1;
            if(key==ConsoleKey.Enter){
                preferred=cities[city].fr;SaveSettings();
                if(fields==null)fields=WallNow().ToString("dd MM yyyy",CultureInfo.InvariantCulture).Split(' ').Concat(new[]{"00","00","00"}).ToArray();
                step=0;
            }
            return;
        }
        if(key==ConsoleKey.V){step=-1;unix=null;digits="";return;}
        if(step==7){
            style=(style+move+7)%7;
            if(key==ConsoleKey.N){StartStamp();return;}
            if(key==ConsoleKey.C || key==ConsoleKey.Enter){
                try{System.Windows.Forms.Clipboard.SetText(Tag(style));copyStatus=L("Copié : ","Copied: ")+Tag(style);}
                catch(System.Runtime.InteropServices.ExternalException){copyStatus=L("Presse-papiers occupé.","Clipboard busy.");}
            }
            return;
        }
        if(step==6){
            if(move!=0)fold=1-fold;
            if(key==ConsoleKey.Enter)SetUnix(offsets[fold]);
            return;
        }
        int len=step==2?4:2;
        int min=step<2?1:step==2?1000:0,max=new[]{31,12,9998,23,59,59}[step];
        if(key==ConsoleKey.Backspace){
            if(digits.Length>0)digits=digits.Substring(0,digits.Length-1);
            else step--;
            return;
        }
        if(key==ConsoleKey.Delete){digits="";return;}
        if(move!=0){
            int v=int.Parse(fields[step])+move;
            digits=(v<min?max:v>max?min:v).ToString("D"+len);
            fields[step]=digits;return;
        }
        if(k.Key>=ConsoleKey.D0 && k.Key<=ConsoleKey.D9 && !Char.IsDigit(k.KeyChar)){if(digits.Length>=len)digits="";digits+=((int)k.Key-(int)ConsoleKey.D0).ToString();return;}
        if(k.KeyChar>='0' && k.KeyChar<='9'){
            if(digits.Length>=len)digits="";
            digits+=k.KeyChar;return;
        }
        if(key!=ConsoleKey.Enter)return;
        int number=int.Parse(digits==""?fields[step]:digits);
        if(number<min || number>max || (step==2 && number<1000)){
            dateError=L("Valeur attendue : ","Expected: ")+(step==2?1000:min)+" – "+max;digits="";return;
        }
        fields[step]=number.ToString("D"+len);digits="";
        if(step==2 && int.Parse(fields[0])>DateTime.DaysInMonth(number,int.Parse(fields[1]))){
            dateError=L("Ce jour n’existe pas pour ce mois. Corrige le jour.","Invalid day for this month. Change the day.");step=0;return;
        }
        if(++step<6)return;
        int[] vls=fields.Select(s=>int.Parse(s)).ToArray();
        entered=new DateTime(vls[2],vls[1],vls[0],vls[3],vls[4],vls[5],DateTimeKind.Unspecified);
        if(Zone.IsInvalidTime(entered)){dateError=L("Heure inexistante au changement d’heure. Modifie l’heure.","Skipped during daylight saving. Change the hour.");step=3;return;}
        if(Zone.IsAmbiguousTime(entered)){offsets=Zone.GetAmbiguousTimeOffsets(entered).OrderByDescending(o=>o).ToArray();fold=0;return;}
        SetUnix(Zone.GetUtcOffset(entered));
    }
}



