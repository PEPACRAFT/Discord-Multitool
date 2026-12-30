using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Color=System.ConsoleColor;

partial class Scout {
    int caret;
    bool help,reveal;
    bool MarkdownKey(ConsoleKeyInfo info){
        var k=info.Key;
        bool ctrl=(info.Modifiers&ConsoleModifiers.Control)!=0;
        if(k==ConsoleKey.F1){help=!help;return true;}
        if(help){if(k==ConsoleKey.Escape)help=false;return true;}
        if(k==ConsoleKey.F2 || (ctrl && k==ConsoleKey.Enter)){
            typing=!typing;outputText=buffer;scroll=0;return true;
        }
        if(!typing){
            if(k==ConsoleKey.C){CopyMarkdown();return true;}
            if(k==ConsoleKey.E || k==ConsoleKey.Enter){typing=true;return true;}
            if(k==ConsoleKey.F3){reveal=!reveal;return true;}
            if(k==ConsoleKey.PageDown || k==ConsoleKey.PageUp){scroll=Math.Max(0,scroll+(k==ConsoleKey.PageDown?1:-1)*Math.Max(1,height-4));return true;}
            return false;
        }
        if(k==ConsoleKey.Escape){typing=false;Navigate(0,0);return true;}
        int start=caret==0?0:buffer.LastIndexOf('\n',caret-1)+1;
        int end=buffer.IndexOf('\n',caret);if(end<0)end=buffer.Length;
        string add="";
        if(k==ConsoleKey.Home)caret=ctrl?0:start;
        else if(k==ConsoleKey.End)caret=ctrl?buffer.Length:end;
        else if(k==ConsoleKey.LeftArrow && caret>0)caret--;
        else if(k==ConsoleKey.RightArrow && caret<buffer.Length)caret++;
        else if(k==ConsoleKey.UpArrow && start>0){
            int above=start==1?0:buffer.LastIndexOf('\n',start-2)+1;
            caret=Math.Min(start-1,above+caret-start);
        }else if(k==ConsoleKey.DownArrow && end<buffer.Length){
            int next=buffer.IndexOf('\n',end+1);
            caret=Math.Min(next<0?buffer.Length:next,end+1+caret-start);
        }else if(k==ConsoleKey.Backspace && caret>0){
            int count=caret>=2 && char.IsSurrogatePair(buffer,caret-2)?2:1;
            caret-=count;buffer=buffer.Remove(caret,count);
        }else if(k==ConsoleKey.Delete && caret<buffer.Length)buffer=buffer.Remove(caret,char.IsSurrogatePair(buffer,caret)?2:1);
        else if(k==ConsoleKey.Enter)add="\n";
        else if(k==ConsoleKey.Tab)add="  ";
        else if(ctrl && k==ConsoleKey.V){
            try{add=System.Windows.Forms.Clipboard.GetText().Replace("\r\n","\n").Replace('\r','\n');}
            catch(Exception){noticeTool=L("Presse-papiers occupé","Clipboard busy");}
        }else if(ctrl && k==ConsoleKey.C){CopyMarkdown();return true;}
        else if(!char.IsControl(info.KeyChar))add=info.KeyChar.ToString();
        if(add.Length+buffer.Length>4000){noticeTool=L("Maximum : 4 000 caractères","Limit: 4,000 characters");return true;}
        buffer=buffer.Insert(caret,add);caret+=add.Length;
        if(caret>0 && caret<buffer.Length && char.IsSurrogatePair(buffer,caret-1))caret+=k==ConsoleKey.LeftArrow?-1:1;
        return true;
    }
    void CopyMarkdown(){
        if(buffer.Length==0)return;
        try{System.Windows.Forms.Clipboard.SetText(buffer.Replace("\n","\r\n"));noticeTool=L("Source copiée","Source copied");}
        catch(Exception){noticeTool=L("Presse-papiers occupé","Clipboard busy");}
    }
    const string Esc="\x1b[";
    string Ansi(string code){return vt?Esc+code+"m":"";}
    string Inline(string text,string baseStyle){
        var literals=new List<string>();
        string reset=Ansi("0")+baseStyle;
        text=text.Replace("\uE000","").Replace("\uE001","");
        text=Regex.Replace(text,@"\\([\\*_~`|>#\[\]])|`([^`]+)`|\|\|(.+?)\|\||\[([^\]]+)\]\(https?://[^\s)]+\)",m=>{
            string part=m.Groups[1].Success?m.Groups[1].Value:m.Groups[2].Success?Ansi("36")+m.Groups[2].Value+reset:
                m.Groups[3].Success?(reveal?m.Groups[3].Value:"████"):Ansi("4;36")+m.Groups[4].Value+" ↗"+reset;
            literals.Add(part);return "\uE000"+(literals.Count-1)+"\uE001";
        });
        string[] marks={"***","**","__","~~","*","_"};
        string[] codes={"1;3","1","4","9","3","3"};
        for(int i=0;i<marks.Length;i++){
            string m=Regex.Escape(marks[i]);
            string pattern=m+@"(?=\S)(.+?)(?<!\s)"+m;
            if(i==5)pattern=@"(?<!\w)"+pattern+@"(?!\w)";
            text=Regex.Replace(text,pattern,Ansi(codes[i])+"$1"+reset);
        }
        return Regex.Replace(text,"\uE000([0-9]+)\uE001",m=>literals[int.Parse(m.Groups[1].Value)]);
    }
    List<string> RichLines(string source){
        var rows=new List<string>();
        bool code=false,quote=false;
        foreach(string raw in source.Split('\n')){
            string s=Safe(raw.Replace("\t","  ")),lead="",style="";
            if(s.StartsWith("```")){
                code=!code;style=Ansi("90");s=code?"┌─ "+s.Substring(3):"└────────";
            }else if(code){style=Ansi("36");lead="│ ";}
            else{
                if(s.StartsWith(">>> ")){quote=true;s=s.Substring(4);}
                if(quote || s.StartsWith("> ")){lead="┃ ";style=Ansi("90");if(!quote)s=s.Substring(2);}
                var title=Regex.Match(s,@"^(#{1,3})\s+");
                if(title.Success){
                    int level=title.Groups[1].Length;
                    lead+=new[]{"█ ","▌ ","› "}[level-1];
                    style=Ansi(new[]{"1;96","1;97","1;94"}[level-1]);
                    s=s.Substring(title.Length);
                }else if(s.StartsWith("-# ")){s=s.Substring(3);style=Ansi("90");lead+="· ";}
                else s=Regex.Replace(s,@"^(\s*)[-*] ","$1• ");
                s=Inline(s,style);
            }
            var b=new StringBuilder(style+lead);int col=lead.Length;
            string active=style;
            for(int i=0;i<s.Length;i++){
                if(s[i]==27){
                    int stop=s.IndexOf('m',i);
                    string cmd=s.Substring(i,stop-i+1);b.Append(cmd);active=cmd==Ansi("0")?"":cmd;i=stop;continue;
                }
                int len=char.IsSurrogatePair(s,i)?2:1;
                if(col+len>width-1){rows.Add(b.ToString());b.Clear();b.Append(active);col=0;}
                b.Append(s,i,len);col+=len;i+=len-1;
            }
            rows.Add(b.ToString());
        }
        return rows;
    }
    void RichRow(string text){
        if(row>=height)return;
        Console.SetCursorPosition(originX,originY+row);Console.Write(new string(' ',width));
        Console.SetCursorPosition(originX,originY+row++);
        Console.ForegroundColor=Color.White;Console.Write(text+Ansi("0"));Console.ResetColor();
    }
    void DrawMarkdown(){
        if(help){
            Section(L("AIDE MARKDOWN   ·   F1 : fermer","MARKDOWN HELP   ·   F1: close"));
            string[] guide=english?new[]{"# Title     ## Section     ### Subtitle","-# Small text    > Quote    >>> Multi-line quote","**Bold**   *Italic*   _Italic_   ***Both***","__Underline__    ~~Strike~~    ||Spoiler||","- List    * List    1. Numbered    Tab: indent","`Inline code`    ``` on separate lines: code block","[Link](https://example.com)    \\* literal asterisk","Enter: newline    F2: preview    F3: reveal spoilers"}:
            new[]{"# Titre     ## Section     ### Sous-titre","-# Petit texte    > Citation    >>> Citation multiligne","**Gras**   *Italique*   _Italique_   ***Les deux***","__Souligné__    ~~Barré~~    ||Masqué||","- Liste    * Liste    1. Numéro    Tab : indenter","`Code en ligne`    ``` sur deux lignes : bloc de code","[Lien](https://exemple.fr)    \\* astérisque littéral","Entrée : ligne    F2 : aperçu    F3 : révéler le texte"};
            foreach(string s in guide){if(height>=18)Gap();Line(Color.White,s);}
        }else{
            var output=RichLines(buffer);
            int focus=0;
            if(typing){
                Section(L("ÉDITION","EDIT")+"   ·   "+buffer.Length+" / 4000    F1 : "+L("Aide","Help"));
                var src=new List<string>();
                string marked=buffer.Insert(caret,"▏");
                foreach(var line in marked.Split('\n')){
                    string clean=Safe(line);int len=width-4;
                    for(int i=0;i<Math.Max(1,clean.Length);i+=len){
                        string part=clean.Substring(i,Math.Min(len,clean.Length-i));
                        if(part.Contains("▏"))focus=src.Count;
                        src.Add(part);
                    }
                }
                int slots=Math.Max(3,(height-5)/2);
                int start=Math.Max(0,Math.Min(focus-slots/2,src.Count-slots));
                for(int i=start;i<start+slots;i++)Line(i==focus?Color.Cyan:Color.Gray,i<src.Count?(i==focus?"► ":"  ")+src[i]:"");
                Center(Color.Gray,L("**gras**  *italique*  __souligné__  ~~barré~~  ||masqué||","**bold**  *italic*  __underline__  ~~strike~~  ||spoiler||"));
                Section(L("APERÇU EN DIRECT","LIVE PREVIEW"));
                int avail=height-row-1;
                scroll=Math.Max(0,Math.Min(output.Count-avail,focus-avail/2));
            }else{
                Center(Color.Yellow,L("E : modifier   C : copier   F1 : aide   F3 : révéler","E: edit   C: copy   F1: help   F3: reveal"));
                scroll=Math.Min(scroll,Math.Max(0,output.Count-height+2));
            }
            foreach(string s in output.Skip(scroll).Take(Math.Max(0,height-row-1)))RichRow(s);
            if(noticeTool!="")Center(Color.Yellow,noticeTool);
        }
        while(row<height)Gap();Console.ResetColor();
    }
}

