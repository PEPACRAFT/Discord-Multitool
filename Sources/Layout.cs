using System;
using System.Collections.Generic;
using Color=System.ConsoleColor;

partial class Scout {
    // Five rows per glyph, three pixels per row.
    const string alphabet="ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789 ";
    static readonly string[] glyph={"25755","65656","34443","65556","74647","74644","34553","55755","72227","11152","55655","44447","57755","57775","25552","65644","25573","65655","34216","72222","55557","55552","55775","55255","55222","71247","75557","26227","71247","71317","55711","74617","74757","71111","75757","75717","00000"};
    int originX,originY;
    string surface;
    void Heading(string name,int top,int rows,double phase){
        if(rows==1 || name.Length*4>menuWidth){
            Paint(top+rows/2,Math.Max(0,(menuWidth-name.Length)/2),name,true,phase,Color.Red);return;
        }
        int scale=name.Length*7<=menuWidth?2:1;
        for(int j=0;j<5;j++){
            string line="";
            foreach(char c in name){
                int index=alphabet.IndexOf(c);
                int bits=index<0?0:glyph[index][j]-'0';
                for(int bit=4;bit>0;bit>>=1)line+=new string((bits&bit)!=0?'█':' ',scale);
                line+=" ";
            }
            Paint(top+j,(menuWidth-line.Length)/2,line,true,phase,Color.Red);
        }
    }
    string BackHint(){
        return L("Échap : Retour","Esc : Back")+"     "+QuitKey+L(" : Quitter"," : Quit");
    }
    void Center(Color color,string s){
        Line(color,new string(' ',Math.Max(0,(width-s.Length)/2))+s);
    }
    void Gap(){Line(Color.Gray,"");}
    void Section(string title){
        int n=Math.Max(0,(width-title.Length-4)/2);
        Line(Color.Blue,new string('─',n)+"  "+title+"  "+new string('─',n));
    }
    void Draw(){
        Render(Console.WindowWidth,Console.WindowHeight);
    }
    void Render(int w,int h){
        if(w<5||h<3)return;
        if(w<40 || h<17){if(surface!="small"){Console.Clear();surface="small";menuWidth=width=0;}Console.SetCursorPosition(0,0);Console.Write(L("Agrandis la fenêtre : 40 × 17","Resize window to 40 × 17").PadRight(40).Substring(0,Math.Min(39,w-1)));return;}
        if(guideOpen){DrawGuide(w,h);return;}
        if(home){
            surface=null;Welcome(w,h,0);return;
        }
        string name=tool>0?ToolTitle():settings?L("REGLAGES","SETTINGS"):viewing?L("HISTORIQUE","HISTORY"):stamp?"TIMESTAMPS":
            library?(mode>=4?"MINING":modes[mode].Substring(0,2)):"4C";
        int banner=h>=23?5:1;
        int target=tool>0?20:settings?19:stamp?14:viewing?22:17;
        int body=Math.Max(1,Math.Min(target,h-banner-4));
        int margin=Math.Max(0,(h-banner-body-4)/2);
        int size=Math.Min(w-1,settings?64:stamp?76:86);
        originX=(w-size)/2;originY=margin+banner+2;
        menuWidth=w-1;menuHeight=h;
        string id=OutputShortcut()+"|"+Typing()+"|"+theme+"|"+name+"|"+english+"|"+controls+"|"+w+"|"+h+"|"+(library?mode:-1);
        if(id!=surface || width==0){
            surface=id;Console.Clear();lastFrame=null;
            width=size;height=body;row=0;
            Paint(originY-1,originX,"╭"+new string('─',size-2)+"╮",false,0,Color.DarkGray);
            if(originY+body+1<h)Paint(originY+body+1,originX,"╰"+new string('─',size-2)+"╯",false,0,Color.DarkGray);
            string hint=tool==3 && typing?L("Entrée : ligne   F2 : aperçu   Échap : retour","Enter: newline   F2: preview   Esc: back"):Typing()?L("Entrée : valider     Échap : annuler","Enter: confirm     Esc: cancel"):BackHint();
            hint+="    "+L("F1 : Aide","F1 : Help");
            if(hint.Length>=w)hint=Typing()?L("Échap : Retour   F1 : Aide","Esc: Back   F1: Help"):L("Échap : Retour  ","Esc: Back  ")+QuitKey+L(" : Quitter  F1 : Aide",": Quit  F1: Help");
            if(OutputShortcut()){
                hint+=L("    [O] Ouvrir le dossier","    [O] Open folder");
                if(hint.Length>=w)hint=L("Échap Retour  ","Esc Back  ")+QuitKey+L(" Quitter  F1 Aide  [O] Dossier"," Quit  F1 Help  [O] Folder");
                if(hint.Length>=w)hint=L("Échap  ","Esc  ")+QuitKey+L("  F1 Aide  [O] Dossier","  F1 Help  [O] Folder");
            }
            Paint(originY+body,Math.Max(0,(w-hint.Length)/2),hint,false,0,Color.Blue);
        }
        Heading(name,margin,banner,Phase());
        Console.ResetColor();
        if(tool>0)DrawTool();else if(settings){if(lastFrame==null){StylePanel();lastFrame="style";}}else DrawContent(size+1,body);
    }
}




