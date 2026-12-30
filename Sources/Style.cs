using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using Color=System.ConsoleColor;
partial class Scout {
    int theme,speed=2;
    bool sound,editLogo;
    string custom="",draft="";
    readonly List<int> used=new List<int>();
    string[] Themes(){return new[]{L("Rouge","Red"),"Discord",L("Violet","Purple"),"Matrix","Mono","RGB"};}
    double Phase(){return animation.Elapsed.TotalSeconds*new[]{0.0,0.06,0.16,0.4,0.8}[speed];}
    Color Accent(){return new[]{Color.Red,Color.Blue,Color.Magenta,Color.Green,Color.White,Color.Cyan}[theme];}
    string Ink(double t){
        double a=t*2*Math.PI,g=(1+Math.Cos(a))/2;
        int[][] colors={new[]{142,8,20,255,96,100},new[]{65,72,200,138,169,255},new[]{110,45,190,242,164,255},new[]{0,110,36,95,255,135},new[]{112,112,112,255,255,255}};
        int r,b,v;
        if(theme==5){r=(int)(156+99*Math.Cos(a));v=(int)(156+99*Math.Cos(a-2.094));b=(int)(156+99*Math.Cos(a+2.094));}
        else{var c=colors[theme];r=(int)(c[0]+g*(c[3]-c[0]));v=(int)(c[1]+g*(c[4]-c[1]));b=(int)(c[2]+g*(c[5]-c[2]));}
        return "\x1b[38;2;"+r+";"+v+";"+b+"m";
    }
    void RememberTool(int code){
        used.Remove(code);used.Insert(0,code);if(used.Count>8)used.RemoveAt(8);SaveSettings();
    }
    void ReadStyle(string s){
        int n;
        if(s.StartsWith("theme=")&&int.TryParse(s.Substring(6),out n)&&n>=0&&n<=5)theme=n;
        if(s.StartsWith("speed=")&&int.TryParse(s.Substring(6),out n)&&n>=0&&n<=4)speed=n;
        if(s.StartsWith("logo="))custom=new string(s.Substring(5).Where(c=>alphabet.Contains(c)).Take(14).ToArray()).Trim();
        if(s=="sound=1")sound=true;
        if(s.StartsWith("recent="))foreach(string id in s.Substring(7).Split(','))if(int.TryParse(id,out n)&&(n>=1&&n<=14||n>=17&&n<=32)&&!used.Contains(n)&&used.Count<8)used.Add(n);
    }
    void LogoInput(ConsoleKeyInfo k){
        lastFrame=null;
        if(k.Key==ConsoleKey.Enter){custom=draft.Trim();editLogo=false;SaveSettings();surface=null;}
        else if(k.Key==ConsoleKey.Escape)editLogo=false;
        else if(k.Key==ConsoleKey.Backspace && draft.Length>0)draft=draft.Substring(0,draft.Length-1);
        else if(k.Key==ConsoleKey.Delete)draft="";
        else if(draft.Length<14 && alphabet.Contains(char.ToUpperInvariant(k.KeyChar)))draft+=char.ToUpperInvariant(k.KeyChar);
    }
    void StylePanel(){
        row=0;
        if(editLogo){
            Section(L("LOGO ASCII","ASCII LOGO"));Gap();
            Center(Color.White,L("14 caractères max. Lettres A–Z, chiffres, espaces.","Up to 14 letters A–Z, digits and spaces."));
            Gap();Center(Color.Cyan,"> "+draft+"_");Gap();
            Center(Color.Yellow,L("Entrée : enregistrer   Suppr : logo par défaut","Enter: save   Del: restore default logo"));
        }else{
            string[] labels={"Français","English",L("Flèches","Arrows"),"AZERTY · ZQSD","QWERTY · WASD",L("Thème","Theme"),L("Animation","Animation"),"Logo ASCII",L("Sons","Sounds")};
            string[] value={"","","","","",Themes()[theme],new[]{"Off","×0.4","×1","×2.5","×5"}[speed],custom==""?Brand:custom,sound?"ON":"OFF"};
            for(int i=0;i<9;i++){
                if(i==0||i==2||i==5){
                    if(i>0&&height>=17)Gap();
                    if(height>=14)Section(i==0?L("LANGUE","LANGUAGE"):i==2?L("NAVIGATION","CONTROLS"):L("APPARENCE & SON","LOOK & SOUND"));
                }
                bool active=i<2?i==(english?1:0):i<5&&i==controls+2;
                Center(active?Color.Green:settingIndex==i?Color.Cyan:Color.White,(i==settingIndex?"► ":"  ")+"["+(i+1)+"]  "+labels[i].PadRight(17)+(active?"✓":value[i]).PadRight(14));
            }
            if(height>=18)Gap();
            Center(Color.Yellow,L("1–9 : modifier   0 : vider les récents","1–9: change   0: clear recent tools"));
            if(height>=16)Center(Color.Gray,L("Enregistrement automatique","Auto-save enabled"));
        }
        while(row<height)Gap();Console.ResetColor();
    }
}
