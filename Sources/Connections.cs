using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Color=System.ConsoleColor;

partial class Scout {
    const int Connections=30, Bots=31, Hooks=32, WebHub=33, DmHub=34;
    int hub, hubReturn;
    string profileName="", activeAlias="", selectedHook="";
    bool hookList, managingHooks;
    string vaultPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"04052010","Connections");
    class Profile {
        public string file,name;
        public bool hook;
        public byte[] cipher;
        public string Read(){
            byte[] raw=ProtectedData.Unprotect(cipher,null,DataProtectionScope.CurrentUser);
            try{return Encoding.UTF8.GetString(raw).Split('\n')[2];}
            finally{Array.Clear(raw,0,raw.Length);}
        }
    }
    List<Profile> profiles=new List<Profile>();
    Profile picked;
    enum HubState {Directory,Pick,Name,Secret,Rename,Remove,Actions,Switch}
    HubState panel;
    string HubName(){return hub==DmHub?"DM All":hub==WebHub?"Interface": hub==Connections?L("Connexions","Connections"):hub==Bots?"Bot Control":"Webhooks";}
    void LoadProfiles(){
        profiles.Clear();
        if(!Directory.Exists(vaultPath))return;
        try{
            foreach(string path in Directory.GetFiles(vaultPath,"*.dpapi")){
                try{
                    byte[] data=File.ReadAllBytes(path);
                    byte[] raw=ProtectedData.Unprotect(data,null,DataProtectionScope.CurrentUser);
                    try{
                        string[] fields=Encoding.UTF8.GetString(raw).Split('\n');
                        if(fields.Length!=3)throw new FormatException();
                        profiles.Add(new Profile{file=path,name=Safe(fields[1]),hook=fields[0]=="W",cipher=data});
                    }finally{Array.Clear(raw,0,raw.Length);}
                }catch{noticeTool=L("Un profil est illisible.","Cannot read a profile.");}
            }
            profiles=profiles.OrderBy(p=>p.name).ToList();
        }catch{noticeTool=L("Dossier inaccessible.","Folder unavailable.");}
    }
    void SaveProfile(string name,bool hook,string secret,Profile old){
        if(hook){
            if(!Regex.IsMatch(secret,@"\Ahttps://discord\.com/api/webhooks/[0-9]{15,22}/[A-Za-z0-9_-]{40,200}\z"))throw new FormatException();
        }else if(!Regex.IsMatch(secret,@"\A[A-Za-z0-9_-]{10,100}\.[A-Za-z0-9_-]+\.[A-Za-z0-9_-]{15,200}\z"))throw new FormatException();
        Directory.CreateDirectory(vaultPath);
        string file=old==null?Path.Combine(vaultPath,Guid.NewGuid()+".dpapi"):old.file;
        byte[] raw=Encoding.UTF8.GetBytes((hook?"W":"B")+"\n"+name+"\n"+secret);
        string tmp=file+".tmp";
        try{
            File.WriteAllBytes(tmp,ProtectedData.Protect(raw,null,DataProtectionScope.CurrentUser));
            if(old==null)File.Move(tmp,file);else File.Replace(tmp,file,null);
        }finally{Array.Clear(raw,0,raw.Length);if(File.Exists(tmp))File.Delete(tmp);}
    }
    void HubPanel(HubState next){
        if((hub==WebHub||hub==DmHub)&&next==HubState.Actions){
            var startMode=hub==DmHub?new[]{"announcements"}:new string[0];
            webJob="web_start";pending=System.Threading.Tasks.Task.Run(()=>CallBot("web_start",startMode));
        }
        botGroup=-1;panel=next;sel=0;typing=false;buffer=noticeTool="";lastFrame=null;
        if(next==HubState.Directory||next==HubState.Pick)LoadProfiles();
    }
    void OpenHub(int id){
        hub=id;managingHooks=false;hookList=id==Hooks;
        SwitchScreen(false);tool=33;HubPanel(id==Connections?HubState.Directory:id==Bots&&sessionName!=""?HubState.Actions:HubState.Pick);
    }
    IEnumerable<Profile> VisibleProfiles(){return profiles.Where(p=>panel==HubState.Directory||p.hook==hookList);}
    int[] BotTools(){return managingHooks?new[]{17,18,30}:new[]{18,19,20,21,22,23,24,28,31};}
    string[] HubRows(){
        if(panel==HubState.Actions&&hub==Bots)return BotChoices();
        if(panel==HubState.Actions)return BotTools().Select(id=>id==18?L("Envoyer un message","Send message"):id>=28?SecurityNames()[id-28]:ExtraNames()[id-17]).ToArray();
        var rows=new List<string>();
        if(panel==HubState.Directory)rows.AddRange(new[]{L("+ Ajouter un bot","+ Add bot"),L("+ Ajouter un webhook","+ Add webhook")});
        else{
            if(hookList)rows.Add(L("Gérer via un bot →","Manage with a bot →"));
            else rows.Add(sessionName==""?L("Connexion temporaire","Temporary login"):activeAlias+" · "+sessionName);
            rows.Add(hookList?L("+ Ajouter un webhook","+ Add webhook"):L("+ Ajouter un bot","+ Add bot"));
        }
        rows.AddRange(VisibleProfiles().Select(p=>(p.hook?"Webhook":"Bot")+"   /   "+p.name));
        return rows.ToArray();
    }
    string webJob="",localPage="";
    void LaunchWeb(){
        try{
            if(!localPage.StartsWith("http://127.0.0.1:"))throw new FormatException();
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(localPage){UseShellExecute=true});
        }catch{noticeTool=L("Ouverture impossible. Entrée pour réessayer.","Could not open browser. Enter to retry.");}
    }
    void HubDraw(){
        if(lastFrame!=null && (pending==null||!pending.IsCompleted))return;
        if(pending!=null&&pending.IsCompleted){
            var result=pending.GetAwaiter().GetResult();pending=null;
            if(webJob!=""){
                bool start=webJob=="web_start";webJob="";lastFrame=null;
                if(start&&result.ok){localPage=result.lines[0];LaunchWeb();}
                else{
                    localPage="";HubPanel(HubState.Pick);
                    if(!result.ok)noticeTool=Safe(result.lines[0]);
                }
            }else{
            sessionName=result.ok?Safe(result.lines[0]):"";
            activeAlias=result.ok?profileName:"";
            HubPanel(result.ok?HubState.Actions:HubState.Pick);
            if(!result.ok)noticeTool=Safe(result.lines[0]);
            }
        }
        row=0;lastFrame="hub";
        if(pending!=null)Center(Color.Cyan,L("Connexion en cours…","Connecting…"));
        else if((hub==WebHub||hub==DmHub)&&panel==HubState.Actions){
            Section(hub==DmHub?"DISCORD   /   DM ALL":"DISCORD   /   INTERFACE");Gap();
            Center(Color.Green,sessionName);Gap();
            Center(Color.White,L("Garde cette console ouverte pendant la session.","Keep this console open during the session."));
            Center(Color.Cyan,L("Entrée : rouvrir dans le navigateur","Enter: reopen in browser"));
            Center(Color.Yellow,L("Échap : fermer l’accès local","Esc: close local access"));
        }
        else if(typing){
            Section(caption);Gap();
            Center(Color.White,panel==HubState.Secret?(buffer==""?"_":"••••••••"):Safe(buffer)+"_");
            Gap();Center(Color.Gray,panel==HubState.Secret?L("Ctrl+V · saisie masquée","Ctrl+V · hidden input"):L("Nom local · 32 caractères max.","Local name · up to 32 characters"));
        }else if(panel==HubState.Remove||panel==HubState.Switch){
            Section(picked.name);Gap();
            Center(Color.Yellow,panel==HubState.Remove?L("Y : supprimer le profil local","Y: delete local profile"):L("Y : remplacer le bot actif","Y: replace active bot"));
            if(panel==HubState.Switch)Center(Color.Gray,L("Le vocal et les activités du bot remplacé s’arrêtent.","Switching stops voice and activities."));
        }else{
            if(hub==Bots&&panel==HubState.Actions){DrawControl();while(row<height)Gap();return;}
            Section(panel==HubState.Actions?activeAlias+" · "+sessionName:panel==HubState.Directory?L("PROFILS LOCAUX","LOCAL PROFILES"):hookList?L("CHOISIR UN WEBHOOK","SELECT WEBHOOK"):L("CHOISIR UN BOT","SELECT BOT"));
            Center(Color.Gray,L("↑ ↓   Entrée : sélectionner","↑ ↓   Enter: select"));
            if(panel==HubState.Directory)Center(Color.Yellow,L("R : renommer   Suppr : retirer","R: rename   Del: remove"));
            if(panel==HubState.Actions)Center(Color.Yellow,L("B : déconnecter le bot","B: disconnect bot"));
            Gap();
            var items=HubRows();int limit=Math.Max(1,height-row-2);
            int start=Math.Max(0,Math.Min(items.Length-limit,sel-limit/2));
            for(int i=start;i<Math.Min(items.Length,start+limit);i++)
                Line(i==sel?Color.Cyan:Color.Gray,new string(' ',Math.Max(0,(width-48)/2))+(i==sel?"► ":"  ")+(i+1)+"  "+items[i]);
            if(items.Length>limit)Center(Color.Blue,(sel+1)+" / "+items.Length);
        }
        if(noticeTool!="")Line(Color.Yellow,noticeTool);
        while(row<height)Gap();
    }
    void LoginProfile(){
        profileName=picked.name;
        string token=picked.Read();
        pending=System.Threading.Tasks.Task.Run(()=>CallBot("login",new[]{token}));
    }
    void HubInput(ConsoleKeyInfo info){
        var k=info.Key;
        if(k==ConsoleKey.Backspace&&buffer.Length>0)buffer=buffer.Substring(0,buffer.Length-1);
        else if(k==ConsoleKey.Delete)buffer="";
        else if(k==ConsoleKey.V&&(info.Modifiers&ConsoleModifiers.Control)!=0)buffer+=System.Windows.Forms.Clipboard.GetText().Trim();
        else if(k==ConsoleKey.Enter){
            string value=buffer.Trim();
            if(panel!=HubState.Secret){
                if(value.Length<1||value.Length>32||Safe(value)!=value||value.Contains("://")||profiles.Any(p=>p!=picked&&p.hook==hookList&&string.Equals(p.name,value,StringComparison.OrdinalIgnoreCase))){
                    noticeTool=L("Nom invalide ou déjà utilisé.","Invalid or duplicate name.");return;
                }
                profileName=value;
                if(panel!=HubState.Rename){
                    panel=HubState.Secret;Edit(hookList?L("URL du webhook Discord","Discord webhook URL"):L("Jeton de bot officiel uniquement","Official bot token only"));return;
                }
                SaveProfile(profileName,hookList,picked.Read(),picked);
            }else{
                buffer="";
                if(profileName==null){pending=System.Threading.Tasks.Task.Run(()=>CallBot("login",new[]{value}));profileName="";typing=false;return;}
                SaveProfile(profileName,hookList,value,null);
            }
            HubPanel(hub==Connections?HubState.Directory:HubState.Pick);
            sel=2+VisibleProfiles().ToList().FindIndex(p=>p.name==profileName&&p.hook==hookList);
            if(sel<2)sel=0;
            noticeTool=L("Profil enregistré.","Profile saved.");
        }else if(!char.IsControl(info.KeyChar))buffer+=info.KeyChar;
        if(buffer.Length>512)buffer="";
    }
    void HubKey(ConsoleKeyInfo info){
        if(pending!=null)return;
        var k=info.Key;noticeTool="";
        try{
            if((hub==WebHub||hub==DmHub)&&panel==HubState.Actions){
                if(k==ConsoleKey.Enter)LaunchWeb();
                if(k==QuitShortcut)quit=true;
                if(k==ConsoleKey.Escape){
                    webJob="web_stop";pending=System.Threading.Tasks.Task.Run(()=>CallBot("web_stop",new string[0]));
                }
                return;
            }
            if(k==ConsoleKey.Escape){
                if(panel==HubState.Actions&&hub==Bots&&botGroup>=0){sel=botGroup;botGroup=-1;return;}
                if(panel==HubState.Directory||panel==HubState.Pick&&!managingHooks){Navigate(0,Array.IndexOf(homeOrder,hub));return;}
                if(panel==HubState.Pick){managingHooks=false;hookList=true;}
                HubPanel(hub==Connections?HubState.Directory:HubState.Pick);return;
            }
            if(typing){HubInput(info);return;}
            k=Direction(k);
            if(k==QuitShortcut){quit=true;return;}
            if(panel==HubState.Switch||panel==HubState.Remove){
                if(k==ConsoleKey.Y){
                    if(panel==HubState.Switch)LoginProfile();
                    else{File.Delete(picked.file);HubPanel(HubState.Directory);}
                }
                return;
            }
            if(panel==HubState.Actions&&hub==Bots){ControlKey(k);return;}
            int count=HubRows().Length;
            if(k==ConsoleKey.UpArrow||k==ConsoleKey.DownArrow){sel=(sel+count+(k==ConsoleKey.UpArrow?-1:1))%count;return;}
            if(k==ConsoleKey.Home){sel=0;return;}
            if(k==ConsoleKey.End){sel=count-1;return;}
            if(panel==HubState.Actions&&k==ConsoleKey.B){OpenHubAction(19);ConfigureAction("logout");return;}
            if(panel==HubState.Directory&&sel>=2&&(k==ConsoleKey.R||k==ConsoleKey.Delete)){
                picked=profiles[sel-2];hookList=picked.hook;
                if(k==ConsoleKey.Delete)panel=HubState.Remove;
                else{panel=HubState.Rename;Edit(L("Nouveau nom","New name"),picked.name);}
                return;
            }
            if(panel==HubState.Actions){
                int digit=(int)k-(int)ConsoleKey.D1;
                if(digit<0||digit>8)digit=(int)k-(int)ConsoleKey.NumPad1;
                if(digit>=0&&digit<count){sel=digit;k=ConsoleKey.Enter;}
            }
            if(k!=ConsoleKey.Enter)return;
            if(panel==HubState.Actions){OpenHubAction(BotTools()[sel]);return;}
            if(panel==HubState.Pick&&sel==0){
                if(hookList){managingHooks=true;hookList=false;HubPanel(HubState.Pick);}
                else if(sessionName!="")HubPanel(HubState.Actions);
                else{profileName=null;panel=HubState.Secret;Edit(L("Jeton du bot · vide pour DISCORD_BOT_TOKEN","Bot token · blank for DISCORD_BOT_TOKEN"));}
                return;
            }
            if(sel<2){
                if(panel==HubState.Directory)hookList=sel==1;
                picked=null;panel=HubState.Name;Edit(L("Nom du profil","Profile name"));return;
            }
            picked=VisibleProfiles().ElementAt(sel-2);
            if(panel==HubState.Directory){hookList=picked.hook;panel=HubState.Rename;Edit(L("Nouveau nom","New name"),picked.name);}
            else if(hookList){selectedHook=picked.name+" · ID "+picked.Read().Split('/')[5];OpenHubAction(18);}
            else if(sessionName!="")panel=HubState.Switch;
            else LoginProfile();
        }catch(FormatException){noticeTool=L("Format du jeton ou du lien invalide.","Invalid token or URL format.");}
        catch{noticeTool=L("Impossible de lire ou enregistrer ce profil.","Cannot read or save profile.");}
    }
    void OpenHubAction(int id){
        OpenTool(id);hubReturn=hub;
        if(id==18)ConfigureAction(hub==Bots?"bot_send":hookList?"hook_send":"send");
    }
}




