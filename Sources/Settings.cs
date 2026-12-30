using System;
using System.IO;
using System.Text;
using Color=System.ConsoleColor;

partial class Scout {
    bool english,settings;
    int controls,settingIndex;
    string config=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Configuration","settings.ini");
    string Keys {get{return controls==1?"ZQSD":controls==2?"WASD":english?"Arrows":"Flèches";}}
    ConsoleKey QuitShortcut {get{return controls==1?ConsoleKey.X:ConsoleKey.Q;}}
    string QuitKey {get{return QuitShortcut.ToString();}}
    string L(string fr,string en){return english?en:fr;}
    void LoadSettings(){
        if(!File.Exists(config))return;
        foreach(string s in File.ReadLines(config)){
            ReadStyle(s);if(s.StartsWith("city="))preferred=s.Substring(5);
            if(s.StartsWith("language="))english=s=="language=en";
            if(s.StartsWith("keyboard="))controls=s=="keyboard=ZQSD"?1:s=="keyboard=WASD"?2:0;
        }
    }
    void SaveSettings(){
        Directory.CreateDirectory(Path.GetDirectoryName(config));
        File.WriteAllLines(config,new[]{"theme="+theme,"speed="+speed,"logo="+custom,"sound="+(sound?1:0),"recent="+String.Join(",",used),"city="+preferred,"language="+(english?"en":"fr"),"keyboard="+new[]{"arrows","ZQSD","WASD"}[controls]});
    }
    ConsoleKey Direction(ConsoleKey k){
        if(controls==0)return k;
        if(k==(controls==1?ConsoleKey.Z:ConsoleKey.W))return ConsoleKey.UpArrow;
        if(k==(controls==1?ConsoleKey.Q:ConsoleKey.A))return ConsoleKey.LeftArrow;
        if(k==ConsoleKey.S)return ConsoleKey.DownArrow;
        if(k==ConsoleKey.D)return ConsoleKey.RightArrow;
        return k;
    }
    void SettingsKey(ConsoleKey k){
        lastFrame=null;
        if(k==ConsoleKey.Escape){settings=false;Navigate(0,0);return;}
        if(k==ConsoleKey.UpArrow || k==ConsoleKey.LeftArrow){settingIndex=(settingIndex+8)%9;return;}
        if(k==ConsoleKey.DownArrow || k==ConsoleKey.RightArrow){settingIndex=(settingIndex+1)%9;return;}
        int n=(int)k-(int)ConsoleKey.D1;
        if(k==ConsoleKey.D0||k==ConsoleKey.NumPad0){used.Clear();SaveSettings();return;} if(n<0||n>8)n=(int)k-(int)ConsoleKey.NumPad1;
        if(n>=0 && n<=8)settingIndex=n;
        else if(k!=ConsoleKey.Enter && k!=ConsoleKey.Spacebar)return;
        if(settingIndex<2)english=settingIndex==1;
        else if(settingIndex<5)controls=settingIndex-2;
        else if(settingIndex==5)theme=(theme+1)%6;
        else if(settingIndex==6)speed=(speed+1)%5;
        else if(settingIndex==7){editLogo=true;draft=custom;return;}
        else sound=!sound;
        surface=null;
        SaveSettings();
    }
}

