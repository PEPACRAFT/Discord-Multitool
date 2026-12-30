using System;
using System.Text;
using Color=System.ConsoleColor;
partial class Scout {
    bool OutputShortcut(){
        return Controlled()&&!typing&&targets==null&&(op=="avatar"||op=="banner"||op=="assets"||op=="cdn");
    }
    void OpenOutputFolder(){
        try{
            string folder=System.IO.Path.Combine(appDir,"Sorties","Discord");
            System.IO.Directory.CreateDirectory(folder);
            using(var process=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(folder){UseShellExecute=true,Verb="open"})){}
        }catch(Exception){
            noticeTool=L("Impossible d’ouvrir Sorties/Discord.","Cannot open Sorties/Discord.");
        }
    }
    bool HasImage(){return preview.Count>=3&&preview[0]=="@image"&&
        (op=="avatar"||op=="banner"||op=="assets"||op=="cdn");}
    void DrawAsset(){
        Center(Color.Cyan,preview[1]);
        int w=preview[2].Length/6,h=preview.Count-2;
        double scale=Math.Min(1,Math.Min((width-1.0)/w,2.0*(height-4)/h));
        int cols=Math.Max(1,(int)(w*scale)),rows=Math.Max(1,(int)Math.Ceiling(h*scale/2));
        for(int y=0;y<rows;y++){
            var line=new StringBuilder(new string(' ',(width-cols)/2));
            string pixels=preview[2+Math.Min(h-1,(int)(2*y/scale))];
            for(int x=0;x<cols;x++){
                int pos=6*Math.Min(w-1,(int)(x/scale));
                int r=Convert.ToInt32(pixels.Substring(pos,2),16);
                int g=Convert.ToInt32(pixels.Substring(pos+2,2),16);
                int b=Convert.ToInt32(pixels.Substring(pos+4,2),16);
                if(vt)line.Append("\x1b[38;2;"+r+";"+g+";"+b+"m█");
                else line.Append(" ░▒▓█"[(r+g+b)*4/765]);
            }
            if(vt)line.Append("\x1b[0m");
            Console.SetCursorPosition(originX,originY+row++);
            Console.Write(line.Append(' ',width-cols-(width-cols)/2).ToString());
        }
        Center(Color.Yellow,L("S : enregistrer   1 : recommencer","S: save   1: start over"));
        Center(Color.Gray,noticeTool==""?"Sorties / Discord":noticeTool);
    }
}
