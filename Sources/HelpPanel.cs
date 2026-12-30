using System;
using System.Collections.Generic;
using Color=System.ConsoleColor;
partial class Scout {
    void HelpKey(ConsoleKey key){
        lastFrame=null;
        if(key==ConsoleKey.F1 || key==ConsoleKey.Escape){
            guideOpen=!guideOpen;guidePage=0;surface=null;menuWidth=width=0;return;
        }
        key=Direction(key);
        if(key==QuitShortcut){quit=true;running=false;return;}
        if(key==ConsoleKey.RightArrow || key==ConsoleKey.DownArrow || key==ConsoleKey.PageDown || key==ConsoleKey.Enter || key==ConsoleKey.Spacebar)guidePage=Math.Min(guideCount-1,guidePage+1);
        if(key==ConsoleKey.LeftArrow || key==ConsoleKey.UpArrow || key==ConsoleKey.PageUp || key==ConsoleKey.Backspace)guidePage=Math.Max(0,guidePage-1);
    }
    void DrawGuide(int w,int h){
        int span=Math.Min(82,w-1);
        int room=Math.Min(22,h-5);
        var sheets=new List<List<string>>();
        var sheet=new List<string>();sheets.Add(sheet);
        int index=0;
        foreach(string part in GuideText().Replace("||","§").Split('|')){
            var lines=new List<string>();
            string s=part.Replace("§","||");
            int max=span-6;
            while(s.Length>max){
                int split=s.LastIndexOf(' ',max);
                if(split<=0)split=max;
                lines.Add(s.Substring(0,split));s=s.Substring(split).TrimStart();
            }
            lines.Add(s);
            if(sheet.Count>0 && sheet.Count+lines.Count+1>room){sheet=new List<string>();sheets.Add(sheet);}
            if(sheet.Count>0)sheet.Add("");
            for(int i=0;i<lines.Count;i++)sheet.Add((i==0?(++index).ToString("00")+"   ":"     ")+lines[i]);
        }
        guideCount=sheets.Count;guidePage=Math.Max(0,Math.Min(guidePage,guideCount-1));
        string id="guide"+w+"/"+h+"/"+guidePage;
        if(surface==id)return;
        surface=id;Console.Clear();menuWidth=w-1;menuHeight=h;
        int x=(w-span)/2,y=Math.Max(0,(h-room-5)/2);
        string title=Controlled()?"Bot Control":tool==33?HubName():viewing?L("Historique","History"):settings?L("Réglages","Settings"):stamp?"Timestamps":home?Ui(titles[page]):tool>=28?SecurityNames()[tool-28]:tool>=17?ExtraNames()[tool-17]:tool>0?Names()[tool]:library?Ui(modes[mode]):"4C";
        Paint(y++,x,L("AIDE   /   ","HELP   /   ")+title+"    "+(guidePage+1)+" / "+guideCount,true,0,Color.Red);
        Paint(y++,x,new string('─',span),false,0,Color.Blue);
        foreach(string line in sheets[guidePage])Paint(y++,x,line,false,0,line.StartsWith(" ")?Color.Gray:Color.White);
        int foot=Math.Max(y,(h+room+5)/2-3);
        if(guideCount>1)Paint(foot,x,L("← → : pages    Entrée : suite","← → : pages    Enter: next"),false,0,Color.Yellow);
        Paint(foot+1,x,L("F1 ou Échap : fermer    ","F1 or Esc: close    ")+QuitKey+L(" : quitter"," : quit"),false,0,Color.Cyan);
        Console.ResetColor();
    }
}
