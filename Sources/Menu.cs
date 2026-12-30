using System.IO;
using System;
using System.Text;
using System.Runtime.InteropServices;
using Color=System.ConsoleColor;

partial class Scout {
    [DllImport("kernel32.dll")] static extern IntPtr GetStdHandle(int n);
    [DllImport("kernel32.dll")] static extern bool GetConsoleMode(IntPtr h,out uint mode);
    [DllImport("kernel32.dll")] static extern bool SetConsoleMode(IntPtr h,uint mode);
    IntPtr output;
    uint originalMode;
    bool vt,home=true;
    int choice,menuWidth,menuHeight;
    readonly System.Diagnostics.Stopwatch animation=System.Diagnostics.Stopwatch.StartNew();
    const string Brand="04/05/2010";
    static readonly string[] glyphs={
        "01110/11011/11011/11011/11011/11011/01110",
        "00110/01110/10110/00110/00110/00110/11111",
        "01110/11011/00011/00110/01100/11000/11111",
        "00001/00011/00110/00100/01100/11000/10000",
        "00011/00111/01111/11011/11111/00011/00011",
        "11111/11000/11000/11110/00011/11011/01110"
    };
    static string[] MakeLogo(){
        string[] lines=new string[10];
        foreach(char c in Brand){
            var bits=glyphs[c=='/'?3:c-'0'].Split('/');
            for(int j=0;j<7;j++)lines[j]+=bits[j].Replace('1','█').Replace('0',' ')+" ";
        }
        for(int j=7;j<10;j++)
            for(int i=0;i<lines[6].Length;i++){
                int length=(i*17+i/3+3)%5;
                lines[j]+=lines[6][i]=='█' && length>j-7 ? (length==j-6 || j==9?'░':'▒'):' ';
            }
        return lines;
    }
    static readonly string[] logo=MakeLogo();
    string numberInput="";
    // Stable catalogue numbers, in display order. Keep labels and actions together.
    static readonly int[] homeOrder={
        1,8,5,2,3,       // Settings, recent tools and usernames
        4,6,10,11,7,     // Content
        9,13,12,         // IDs, invitations and permissions
        Connections,Bots,Hooks,
        26,29,           // Local security
        22,24,WebHub,DmHub,23         // Maintenance and credits
    };
    int TotalTools(){return homeOrder.Length;}
    void SelectNumber(int value){choice=value-1;}
    void MoveRow(int direction,int n){
        int columns=Columns(),rows=(n+columns-1)/columns;
        if(rows==1){choice=(choice+direction+n)%n;return;}
        int current=choice/columns,target=(current+direction+rows)%rows;
        int from=Math.Min(columns,n-current*columns),to=Math.Min(columns,n-target*columns);
        int column=choice%columns+(to-from)/2;
        choice=target*columns+Math.Max(0,Math.Min(column,to-1));
    }
    int page, language, category;
    static readonly string[][] pages={
        new[]{"Réglages","4C","Mining","Timestamps","3C","Markdown","Wrapped","Récents","Snowflake","Embed","Couleurs","Permissions","Invitation"},
        new[]{"3C · mixte","3L · lettres"},
        new[]{"4C · mixte","4L · lettres"},
        new[]{"Français","Anglais"},
        new[]{"Dictionnaire","Adjectifs"},
        new[]{"Dictionnaire","Adjectifs"},
        new[]{"Manuel","Aléatoire"}
    };
    static readonly string[] titles={"MULTITOOL","3C","4C","MINING","MINING / FRANÇAIS","MINING / ANGLAIS","MINING"};
    string[] options {get{
        if(page!=0)return pages[page];
        var names=new System.Collections.Generic.List<string>(pages[0]);
        names.AddRange(ExtraNames());
        names.AddRange(SecurityNames());
        names.AddRange(new[]{L("Connexions","Connections"),"Bot","Webhooks","Interface","DM All"});
        return Array.ConvertAll(homeOrder,id=>names[id-1]);
    }}
    void Navigate(int target,int selected){
        SwitchScreen(true);page=target;choice=selected;
    }
    static readonly Color[] palette={Color.DarkRed,Color.Red,Color.Red,Color.DarkRed,Color.DarkRed,Color.Red};
    void EnableColors(){
        output=GetStdHandle(-11);
        vt=GetConsoleMode(output,out originalMode) && SetConsoleMode(output,originalMode|4);
    }
    void Paint(int y,int x,string text,bool gradient,double phase,Color color){
        if(x<0 || y<0 || y>=menuHeight || x>=menuWidth)return;
        if(text.Length>menuWidth-x)text=text.Substring(0,menuWidth-x);
        Console.SetCursorPosition(x,y);
        if(!gradient){TextInk(text,color,false);return;}
        if(vt){
            var b=new StringBuilder();
            for(int i=0;i<text.Length;i++){
                if(text[i]!=' ')b.Append(Ink(phase+i/25.0+y*.045));
                b.Append(text[i]);
            }
            Console.Write(b.Append("\x1b[0m").ToString());
        }else{
            for(int i=0;i<text.Length;i+=6){
                Console.ForegroundColor=theme!=0?Accent():palette[(i/6+y+(int)(phase*6))%6];
                Console.Write(text.Substring(i,Math.Min(6,text.Length-i)));
            }
        }
    }
    int Columns(){
        if(page!=0)return menuWidth>=42?2:1;
        return Math.Max(1,Math.Min(5,menuWidth/19));
    }
    string gridFrame;
    void Welcome(int w,int h,int left){
        if(menuWidth!=w-1 || menuHeight!=h){gridFrame=null;Console.Clear();menuWidth=w-1;menuHeight=h;}
        double phase=Phase();
        int span=Math.Min(page==0?108:72,menuWidth), x=(menuWidth-span)/2, cols=Columns();
        var items=options;
        int rows=(items.Length+cols-1)/cols, cell=span/cols;
        bool boxes=h>=rows*3+(page==0?12:4);
        int step=boxes?3:page==0&&h>=rows*2+15?2:1;
        int visible=page==0?Math.Min(rows,Math.Max(1,h-4)):rows;
        int first=Math.Max(0,Math.Min(rows-visible,choice/cols-visible/2));
        int free=h-step*visible-3;
        int y=page==0?Math.Max(0,(free-15)/2):Math.Max(0,(free-8)/2);
        if(page!=0){int lines=free>=7?5:1;Heading(page==6?"MODE":page>=4?L("LEXIQUE","LEXICON"):titles[page],y,lines,phase);y+=lines;}
        else if(custom!=""){int lines=free>=5?5:1;Heading(custom,y,lines,phase);y+=lines;}else if(menuWidth>=60 && free>=7){
            int count=Math.Min(Math.Max(7,free-2),10);
            for(int j=0;j<count;j++)Paint(y++,(menuWidth-60)/2,logo[j],true,phase,Color.Red);
        }else Paint(y++,Math.Max(0,(menuWidth-10)/2),Brand,true,phase,Color.Red);
        string sub="DISCORD   /   " + (page==6?titles[language]+" / "+pages[language][category]:titles[page]);
        int gap=Math.Min(2,Math.Max(0,(free-y)/2));
        sub=page==0?"DISCORD   /   MULTITOOL":Ui(sub);
        y+=gap;
        string frame=page+"|"+choice+"|"+theme+"|"+english+"|"+numberInput+"|"+sub;
        if(gridFrame==frame){Console.ResetColor();return;}
        gridFrame=frame;
        int wing=Math.Min(18,Math.Max(0,(span-sub.Length-6)/2));
        if(wing>0)sub=new string('─',wing)+"  "+sub+"  "+new string('─',wing);
        Paint(y++,Math.Max(0,(menuWidth-sub.Length)/2),sub,false,phase,Color.Blue);
        y+=gap;
        for(int i=first*cols;i<Math.Min(items.Length,(first+visible)*cols);i++){
            int lastCount=items.Length%cols;
            int xx=x+(span-cols*cell+(boxes&&cell>=21?1:0))/2+(i%cols)*cell+((lastCount>0 && i>=items.Length-lastCount)?(cols-lastCount)*cell/2:0), yy=y+(i/cols-first)*step;
            if(visible<rows && i%cols==0)Paint(yy,x,new string(' ',span),false,phase,Color.Gray);
            string label=page==0&&homeOrder[i]>pages[0].Length?items[i]:Ui(items[i]);
            Card(yy,xx,cell-(boxes&&cell>=21?1:0),i,label,boxes);
        }
        y+=visible*step;
        string info;
        if(page==0){
            if(numberInput=="")info=L("Flèches ou n°","Arrows or #")+" 1–"+TotalTools()+L(" + Entrée"," + Enter");
            else info=numberInput+"   ·   "+(int.Parse(numberInput)>TotalTools()?L("Numéro invalide · Échap : annuler","Invalid number · Esc: cancel"):L("Entrée : ouvrir   Échap : annuler","Enter: open   Esc: cancel"));
        }else info=page==6?(choice==0?"Parcourir les mots manuellement":"Défilement automatique · historique local uniquement"):
            page==1?CheckHint():page==2 && choice==0?L("Suggestions locales · Espace pour démarrer","Offline suggestions · Space to start"):page>=3?"Analyse de l’historique local  ·  hors ligne":"Exploration locale  ·  hors ligne";
        if(y+3<=h)y++;
        CenterStrip(y++,x,span,Ui(info),Color.White);
        string footer=page==0?L("[1] Réglages   ","[1] Settings   ")+QuitKey+L(" : Quitter"," : Quit"):BackHint();
        footer+=L("   F1 : Aide","   F1 : Help");
        if(page==0&&footer.Length>span)footer=L("[1] Réglages  ","[1] Settings  ")+QuitKey+L(" Quitter  F1 Aide"," Quit  F1 Help");
        if(footer.Length>span)footer=L("Échap : Retour  ","Esc: Back  ")+QuitKey+L(" : Quitter  F1 : Aide",": Quit  F1: Help");
        CenterStrip(y,x,span,footer,Color.Blue);
        Console.ResetColor();
    }
    void SwitchScreen(bool menu){
        numberInput="";tool=0;home=menu;settings=false;running=false;library=false;stamp=false;viewing=false;lastFrame=null;
        menuWidth=width=0;
    }
    void MenuKey(ConsoleKey key){
        int n=options.Length;
        if(page==0){
            if(key==ConsoleKey.Escape){
                if(numberInput=="")SelectNumber(1);
                numberInput="";return;
            }
            if(key==ConsoleKey.Backspace){
                if(numberInput.Length>0)numberInput=numberInput.Substring(0,numberInput.Length-1);
                if(numberInput!="")SelectNumber(int.Parse(numberInput));
                return;
            }
            int d=(int)key-(int)ConsoleKey.D0;
            if(d<0||d>9)d=(int)key-(int)ConsoleKey.NumPad0;
            if(d>=0&&d<=9){
                if(numberInput.Length>=TotalTools().ToString().Length)numberInput="";
                if(numberInput==""&&d==0)return;
                numberInput+=d.ToString();
                if(int.Parse(numberInput)<=TotalTools())SelectNumber(int.Parse(numberInput));
                return;
            }
            if(key==ConsoleKey.LeftArrow||key==ConsoleKey.RightArrow){
                numberInput="";
                int delta=key==ConsoleKey.LeftArrow?-1:1;
                SelectNumber((choice+delta+TotalTools())%TotalTools()+1);return;
            }
            if(key==ConsoleKey.UpArrow||key==ConsoleKey.DownArrow){
                numberInput="";MoveRow(key==ConsoleKey.UpArrow?-1:1,n);return;
            }
            if(key!=ConsoleKey.Enter || numberInput!=""&&int.Parse(numberInput)>TotalTools())return;
            numberInput="";
            int index=homeOrder[choice]-1;
            if(index+1>=Connections){OpenHub(index+1);return;}
            if(index>=pages[0].Length){OpenTool(17+index-pages[0].Length);return;}
            if(index==0){SwitchScreen(false);settings=true;settingIndex=english?1:0;return;}
            if(index==1||index==2||index==4){Navigate(index==4?1:index+1,0);return;}
            OpenTool(new[]{0,0,0,1,0,3,8,16,2,4,5,6,7}[index]);return;
        }
        if(key==ConsoleKey.LeftArrow){choice=(choice+n-1)%n;return;}
        if(key==ConsoleKey.RightArrow){choice=(choice+1)%n;return;}
        if(key==ConsoleKey.UpArrow){choice=(choice+n-(Columns()==n?1:Columns()))%n;return;}
        if(key==ConsoleKey.DownArrow){choice=(choice+(Columns()==n?1:Columns()))%n;return;}
        if(key==ConsoleKey.Escape){
            if(page==6)Navigate(language,category);else if(page>=4)Navigate(3,page-4);
            else if(page>0)Navigate(0,Array.IndexOf(homeOrder,page==1?5:page));
            return;
        }
        int digit=(int)key-(int)ConsoleKey.D1;
        if(digit<0||digit>=n)digit=(int)key-(int)ConsoleKey.NumPad1;
        if(digit>=0 && digit<n)choice=digit;
        else if(key!=ConsoleKey.Enter && key!=ConsoleKey.Spacebar)return;
        if(page==3){Navigate(4+choice,0);return;}
        if(page==4 || page==5){language=page;category=choice;Navigate(6,0);return;}
        SwitchScreen(false);
        if(page==2 && choice==0){RememberTool(11);status="[4C] Espace pour démarrer ou reprendre.";statusColor=Color.White;return;}
        RememberTool(page==1?9+choice:page==2?12:language==4?13:14);OpenLibrary(page==1?choice:page==2?3:language==4?7-category:4+category,page==6 && choice==1);
    }
}












