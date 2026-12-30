using System;
using System.Text;
using Color=System.ConsoleColor;

partial class Scout {
    const string ResetInk="\x1b[0m";
    const string FocusFill="\x1b[48;2;18;40;56m";
    static readonly string[] shades={
        "83;51;67","55;65;113","81;55;110","36;81;69","68;74;84","60;65;105"
    };
    string Tone(Color color){
        switch(color){
            case Color.DarkGray:return "\x1b[38;2;"+shades[theme]+"m";
            case Color.Blue:return "\x1b[38;2;116;131;255m";
            case Color.White:return "\x1b[38;2;241;245;255m";
            case Color.Gray:return "\x1b[38;2;179;191;214m";
            case Color.Cyan:return "\x1b[38;2;96;235;255m";
            case Color.Yellow:return "\x1b[38;2;255;218;99m";
            case Color.Green:return "\x1b[38;2;98;235;166m";
            case Color.Red:return "\x1b[38;2;255;102;123m";
            default:return "";
        }
    }
    void TextInk(string text,Color color,bool focus){
        if(!vt){Console.ForegroundColor=color;Console.Write(text);return;}
        string tone=Tone(color);
        if(tone=="")Console.ForegroundColor=color;
        Console.Write((focus?FocusFill:"")+tone+text+ResetInk);
    }
    void Card(int y,int x,int cell,int index,string label,bool frame){
        bool active=index==choice;
        Color border=active?Color.Cyan:Color.DarkGray;
        int n=Math.Max(1,cell-(frame?8:7));
        if(label.Length>n)label=label.Substring(0,n-1)+"…";
        if(frame){
            Paint(y++,x,"╭"+new string('─',cell-2)+"╮",false,0,border);
            Paint(y+1,x,"╰"+new string('─',cell-2)+"╯",false,0,border);
        }
        Console.SetCursorPosition(x,y);
        TextInk(frame?"│":" ",border,false);
        TextInk(active?"►":" ",Color.Yellow,false);
        TextInk(("["+(index+1)+"]").PadRight(5),active?Color.White:theme==0?Color.Red:Accent(),false);
        TextInk(label.PadRight(n),active?Color.Cyan:Color.Gray,false);
        if(frame)TextInk("│",border,false);
    }
    void CenterStrip(int y,int x,int span,string text,Color color){
        if(text.Length>span)text=text.Substring(0,span-1)+"…";
        int pad=(span-text.Length)/2;
        Paint(y,x,(new string(' ',pad)+text).PadRight(span),false,0,color);
    }
    void LaunchMark(){
        if(speed==0||Console.IsOutputRedirected||Console.IsInputRedirected)return;
        int w=Console.WindowWidth,h=Console.WindowHeight;
        if(w<40||h<17)return;
        menuWidth=w-1;menuHeight=h;
        int top=(h-14)/2,bar=Math.Min(44,w-8);
        var clock=System.Diagnostics.Stopwatch.StartNew();
        try{
            Console.Clear();
            while(!quit&&!Console.KeyAvailable&&Console.WindowWidth==w&&Console.WindowHeight==h){
                double t=Math.Min(1,clock.Elapsed.TotalMilliseconds/880.0);
                if(custom!=""||menuWidth<60)Heading(custom==""?Brand:custom,top+2,custom==""?1:5,Phase()+t*.5);
                else for(int j=0;j<logo.Length;j++){
                    var line=new StringBuilder();
                    for(int i=0;i<60;i++){
                        double front=t*88-i-j*1.6;
                        char c=logo[j][i];
                        line.Append(c==' '||front<0?' ':front<3?'░':front<6?'▒':front<9?'▓':c);
                    }
                    Paint(top+j,(menuWidth-60)/2,line.ToString(),true,Phase()+t*.35,Color.Red);
                }
                int fill=(int)(bar*t);
                Paint(top+11,(menuWidth-bar)/2,new string('━',fill),false,0,Color.Cyan);
                Paint(top+11,(menuWidth-bar)/2+fill,new string('─',bar-fill),false,0,Color.DarkGray);
                CenterStrip(top+13,0,menuWidth,"DISCORD   /   MULTITOOL",Color.Blue);
                if(t>=1)break;
                System.Threading.Thread.Sleep(24);
            }
        }catch(ArgumentOutOfRangeException){}
        finally{menuWidth=width=0;Console.ResetColor();}
    }
}
