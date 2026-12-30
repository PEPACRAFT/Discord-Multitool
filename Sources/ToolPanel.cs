using System;
using System.Linq;
using Color=System.ConsoleColor;
partial class Scout{
    void StyledMessage(string raw){
        if(row>=height)return;
        string clean=Safe(raw);
        if(!vt || clean.Length>width){Line(Color.White,Markdown(clean));return;}
        string s=System.Text.RegularExpressions.Regex.Replace(clean,@"\|\|(.+?)\|\|","████");
        string[] markers={"**","__","~~","`","*"};
        string[] codes={"1","4","9","36","3"};
        for(int i=0;i<markers.Length;i++){
            string m=System.Text.RegularExpressions.Regex.Escape(markers[i]);
            s=System.Text.RegularExpressions.Regex.Replace(s,m+"(.+?)"+m,"\x1b["+codes[i]+"m$1\x1b[0m");
        }
        if(s.StartsWith("# "))s="\x1b[1;36m"+s.Substring(2);
        Console.SetCursorPosition(originX,originY+row);
        Console.Write(new string(' ',width));
        Console.SetCursorPosition(originX,originY+row++);
        Console.Write(s+"\x1b[0m");
    }
    void Swatch(){
        if(row>=height)return;
        if(!vt){Center(Color.White,"#"+paintColor.ToString("X6"));return;}
        Console.SetCursorPosition(originX,originY+row++);
        int n=Math.Min(width,40);
        Console.Write(new string(' ',(width-n)/2)+"\x1b[48;2;"+(paintColor>>16)+";"+((paintColor>>8)&255)+";"+(paintColor&255)+"m"+new string(' ',n)+"\x1b[0m"+new string(' ',width-n-(width-n)/2));
    }
    void DrawTool(){
        if(tool==33){HubDraw();return;}
        if(tool>=17){ExtraDraw();return;}
        if(invite!=null&&invite.IsCompleted){
            try{var data=invite.GetAwaiter().GetResult();if(tool==7)preview=data.ToList();}
            catch(Exception e){if(tool==7)noticeTool=NetworkError(e);}
            invite=null;lastFrame=null;
        }
        string frame=tool+"|"+progress+"|"+(analysis!=null&&analysis.IsCompleted)+"|"+(scanning!=null&&scanning.IsCompleted);
        if(lastFrame==frame)return;
        row=0;lastFrame=frame;
        if(tool==3){DrawMarkdown();return;}
        if(typing){
            Section(caption);Gap();
            string clean=Safe(buffer.Replace("\n"," "));
            int cap=width*3-5;
            if(clean.Length>cap)clean="…"+clean.Substring(clean.Length-cap+1);
            string value="> "+clean+"_";
            for(int i=0;i<value.Length;i+=width)Line(Color.Cyan,value.Substring(i,Math.Min(width,value.Length-i)));
            Gap();Center(Color.Gray,L("Ctrl+V : coller    Suppr : effacer","Ctrl+V: paste    Del: clear"));
            if(tool==7)Center(Color.Gray,"discord.gg/…");
            if(tool==4 && field==1)Center(Color.Gray,L("Maj + Entrée : nouvelle ligne","Shift + Enter: new line"));
        }else if(tool==8)WrappedDraw();
        else if(tool==16){
            var names=Names();
            int n=used.Count;
            Center(Color.Yellow,Keys+L(" + Entrée ou numéro"," + Enter or number"));
            if(n==0)Center(Color.Gray,L("Aucun outil récent","No recent tools"));
            if(height>=17)Gap();
            for(int i=0;i<n;i++){
                int id=used[i];
                Center(sel==i?Color.Cyan:Color.Gray,(sel==i?"►  ":"   ")+"["+(i+1)+"]   "+(id>=28?SecurityNames()[id-28]:id>=17?ExtraNames()[id-17]:names[id]).PadRight(23));
                if(height>=19)Gap();
            }
        }else if(tool==6){
            Center(Color.Cyan,L("Valeur décimale    ","Bitfield    ")+mask);
            Center(Color.Yellow,L("Espace : cocher    E : saisir    R : vider    C : copier","Space: toggle    E: edit    R: clear    C: copy"));
            if((mask&8)!=0)Center(Color.Red,L("Administrateur : tous les droits","Administrator: all permissions"));
            int count=Math.Max(1,height-5),first=Math.Min(permissions.Length-count,Math.Max(0,sel-count/2));
            for(int i=first;i<first+count;i++){
                if(permissions[i]=="-")continue;
                Center(sel==i?Color.Cyan:Color.Gray,(sel==i?"► ":"  ")+(((mask>>i)&1)==1?"[x] ":"[ ] ")+(english?permissions[i]:frPermissions[i]).PadRight(30));
            }
        }else if(tool==4){
            Swatch();
            Center(Color.Yellow,L("1–5 : modifier    C : copier le JSON    R : vider","1–5: edit    C: copy JSON    R: clear"));
            var labels=EmbedLabels();
            for(int i=0;i<5;i++)Line(Color.Gray," ["+(i+1)+"] "+labels[i].PadRight(14)+Safe(embed[i]));
            Section(L("APERÇU","PREVIEW"));
            Line(Color.Cyan,Safe(embed[0]));
            StyledMessage(embed[1]);
            Line(Color.Gray,Safe(embed[4]));
            if(outputText=="")Center(Color.Yellow,L("Ajoute un titre ou une description.","Add a title or description."));
        }else{
            Center(Color.Yellow,L("E : modifier     C : copier","E: edit    C: copy"));
            Gap();
            if(tool==5){Swatch();Swatch();Gap();}
            if(tool==7&&invite!=null)Center(Color.Gray,L("Connexion à Discord…","Connecting to Discord…"));


            var lines=preview.SelectMany(s=>{string clean=Safe(s);return Enumerable.Range(0,Math.Max(1,(clean.Length+width-1)/width)).Select(i=>clean.Substring(i*width,Math.Min(width,clean.Length-i*width)));}).ToArray();
            int limit=Math.Max(1,height-row-1);
            scroll=Math.Min(scroll,Math.Max(0,lines.Length-limit));
            foreach(string line in lines.Skip(scroll).Take(limit))Line(line.StartsWith("▌")?Color.Cyan:Color.White,line);
        }
        if(noticeTool!="")Center(Color.Yellow,noticeTool);
        while(row<height)Gap();
        Console.ResetColor();
    }
}


